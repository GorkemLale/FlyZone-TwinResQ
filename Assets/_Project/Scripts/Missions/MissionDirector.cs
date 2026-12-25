using System;
using FlyZone.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.Missions
{
    /// <summary>
    /// Thin scene wrapper around <see cref="MissionRunner"/>: it feeds the drone's path to the gates, ticks the
    /// runner each physics step, lights the next gate, and restarts the mission with the drone's reset key.
    /// The gates live in the TrainingField scene, so they are found at run time.
    /// </summary>
    public sealed class MissionDirector : MonoBehaviour
    {
        // Same bindings as the drone's Reset action, so one press resets both the drone and the mission.
        internal static readonly string[] RestartBindings = { "<Keyboard>/r", "<Gamepad>/select", "<Joystick>/button3" };

        // A step longer than this (metres per physics step) is a teleport, such as a reset, not flight.
        const float TeleportDistance = 5f;

        [SerializeField, Tooltip("The training flight.")] MissionDefinition definition;
        [SerializeField, Tooltip("Flown instead when the learner chose search and rescue in the Hangar.")] MissionDefinition searchDefinition;
        [SerializeField, Tooltip("People, places and camera of the search mission; off in the others.")] SearchArea search;
        [SerializeField, Tooltip("The flyable drone's component that implements IDroneTelemetry.")]
        MonoBehaviour drone;

        [Header("Scripted mock drone")]
        [SerializeField, Tooltip("Watch the scripted mock drone fly the mission instead of flying it yourself.")]
        bool useMockDrone;
        [SerializeField] MockDrone mockDrone;
        [SerializeField, Tooltip("Hidden while the mock drone flies.")]
        GameObject flyableDrone;

        IDroneTelemetry telemetry;
        IDroneArming arming; // beside the telemetry; the mock drone has none
        MissionRunner runner;
        GateTrigger[] gates = Array.Empty<GateTrigger>();
        Vector3 lastPosition;
        bool resync = true;
        InputAction restartAction;
        Menus.GamePress restart;

        public MissionRunner Runner => runner;
        public MissionDefinition Definition => definition;
        public bool UsingMockDrone => useMockDrone;
        /// <summary>The search part of this mission, or null in a mission without one.</summary>
        public SearchArea Search => definition != null && definition.PeopleCount > 0 ? search : null;

        public void ConfigureSearch(MissionDefinition mission, SearchArea area) => (searchDefinition, search) = (mission, area);

        public void Configure(MissionDefinition mission, MonoBehaviour flyable, MockDrone mock, bool useMock = false)
        {
            definition = mission;
            drone = flyable;
            flyableDrone = flyable != null ? flyable.gameObject : null;
            mockDrone = mock;
            useMockDrone = useMock;
        }

        void Awake()
        {
            // The scripted mock drone only knows the gate course.
            if (GameSettings.Mission == MissionChoice.SearchRescue && !useMockDrone && searchDefinition != null && search != null) definition = searchDefinition;

            if (useMockDrone && mockDrone != null)
            {
                if (flyableDrone != null) flyableDrone.SetActive(false);
                mockDrone.gameObject.SetActive(true);
                telemetry = mockDrone;
            }
            else
            {
                if (mockDrone != null) mockDrone.gameObject.SetActive(false);
                telemetry = drone as IDroneTelemetry;
            }

            if (definition == null || telemetry == null)
            {
                Debug.LogError("[FlyZone] MissionDirector needs a MissionDefinition and a drone that implements IDroneTelemetry.", this);
                enabled = false;
                return;
            }

            ((Component)telemetry).TryGetComponent(out arming);
            if (search != null) search.gameObject.SetActive(Search != null);
            runner = new MissionRunner(definition, telemetry);
            runner.ObjectiveCompleted += i => Debug.Log($"[FlyZone] Objective {i + 1}/{runner.ObjectiveCount} done at {runner.ElapsedSeconds:0.0}s.");
            runner.MissionCompleted += r => Debug.Log($"[FlyZone] Mission complete in {r.ElapsedSeconds:0.0}s, score {r.Score.Total}.");
            runner.MissionFailed += reason => Debug.Log($"[FlyZone] Mission failed: {reason}.");

            restartAction = new InputAction("Restart Mission", InputActionType.Button);
            foreach (string path in RestartBindings) restartAction.AddBinding(path);
            restartAction.performed += _ => restart.Record();
        }

        // Not in Awake: the drone puts on the learner's build there (and moves to stand on its feet).
        void Start()
        {
            if (Search != null) Search.Begin(((Component)telemetry).transform);
        }

        void OnEnable() => restartAction?.Enable();
        void OnDisable() => restartAction?.Disable();

        void LateUpdate()
        {
            if (restart.Consume()) Restart();
        }

        void OnDestroy()
        {
            restartAction?.Dispose();
            runner?.Dispose();
        }

        /// <summary>The mission started over (R): the drone is back on the pad with its motors off.</summary>
        public event Action Restarted;

        /// <summary>Start the mission over (the drone's own reset puts it back on the pad).</summary>
        public void Restart()
        {
            if (runner == null) return;
            runner.Restart();
            if (arming != null) arming.Grounded = false;
            if (Search != null) Search.Scatter(new System.Random());
            if (useMockDrone && mockDrone != null) mockDrone.Restart();
            resync = true;
            Restarted?.Invoke();
        }

        void FixedUpdate()
        {
            if (runner == null) return;
            if (gates.Length < definition.GateCount) gates = FindObjectsByType<GateTrigger>(FindObjectsSortMode.None);

            Vector3 position = telemetry.Position;
            if (!resync && (position - lastPosition).magnitude < TeleportDistance)
            {
                foreach (GateTrigger gate in gates)
                {
                    if (gate == null) continue;
                    GateDirection direction = gate.Check(lastPosition, position);
                    if (direction != GateDirection.None) runner.GatePassed(gate.Index, direction);
                }
            }
            lastPosition = position;
            resync = false;

            runner.Tick(Time.fixedDeltaTime);
            if (Search != null) Search.Step(runner, position, Time.fixedDeltaTime);
            if (arming != null && runner.KeepsDroneDown) arming.Grounded = true;
            UpdateMarkers();
        }

        /// <summary>Where the pilot has to go now: the next gate or the pad. Null when the step has no place, and before take-off.</summary>
        public Vector3? Target
        {
            get
            {
                if (runner == null || runner.State != MissionState.Running || !(runner.Current is ObjectiveDefinition step)) return null;
                if (step.Kind == ObjectiveKind.Land) return definition.LandingZoneCenter;
                return NextGate != null ? NextGate.Middle : (Vector3?)null;
            }
        }

        /// <summary>From the drone to <see cref="Target"/>, in metres.</summary>
        public float TargetDistance => Target is Vector3 target ? Vector3.Distance(target, telemetry.Position) : 0f;

        /// <summary>True while the drone is on the far side of the next gate: it has to go round first.</summary>
        public bool PastNextGate => NextGate != null && NextGate.IsPast(telemetry.Position);

        GateTrigger NextGate => runner != null && !runner.Finished && runner.Current is ObjectiveDefinition step && step.Kind == ObjectiveKind.PassGate
            ? Array.Find(gates, g => g != null && g.Index == step.GateIndex) : null;

        void UpdateMarkers()
        {
            int next = !runner.Finished && runner.Current is ObjectiveDefinition o && o.Kind == ObjectiveKind.PassGate ? o.GateIndex : -1;
            foreach (GateTrigger gate in gates)
                if (gate != null) gate.SetNext(gate.Index == next);
        }
    }
}
