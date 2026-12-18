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

        [SerializeField] MissionDefinition definition;
        [SerializeField, Tooltip("The flyable drone's component that implements IDroneTelemetry.")]
        MonoBehaviour drone;

        [Header("Scripted mock drone")]
        [SerializeField, Tooltip("Watch the scripted mock drone fly the mission instead of flying it yourself.")]
        bool useMockDrone;
        [SerializeField] MockDrone mockDrone;
        [SerializeField, Tooltip("Hidden while the mock drone flies.")]
        GameObject flyableDrone;

        IDroneTelemetry telemetry;
        MissionRunner runner;
        GateTrigger[] gates = Array.Empty<GateTrigger>();
        Vector3 lastPosition;
        bool resync = true;
        InputAction restartAction;

        public MissionRunner Runner => runner;
        public MissionDefinition Definition => definition;
        public bool UsingMockDrone => useMockDrone;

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

            runner = new MissionRunner(definition, telemetry);
            runner.ObjectiveCompleted += i => Debug.Log($"[FlyZone] Objective {i + 1}/{runner.ObjectiveCount} done at {runner.ElapsedSeconds:0.0}s.");
            runner.MissionCompleted += r => Debug.Log($"[FlyZone] Mission complete in {r.ElapsedSeconds:0.0}s, score {r.Score.Total}.");
            runner.MissionFailed += reason => Debug.Log($"[FlyZone] Mission failed: {reason}.");

            restartAction = new InputAction("Restart Mission", InputActionType.Button);
            foreach (string path in RestartBindings) restartAction.AddBinding(path);
            restartAction.performed += _ => Restart();
        }

        void OnEnable() => restartAction?.Enable();
        void OnDisable() => restartAction?.Disable();

        void OnDestroy()
        {
            restartAction?.Dispose();
            runner?.Dispose();
        }

        /// <summary>Start the mission over (the drone's own reset puts it back on the pad).</summary>
        public void Restart()
        {
            if (runner == null) return;
            runner.Restart();
            if (useMockDrone && mockDrone != null) mockDrone.Restart();
            resync = true;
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
            UpdateMarkers();
        }

        void UpdateMarkers()
        {
            int next = !runner.Finished && runner.Current is ObjectiveDefinition o && o.Kind == ObjectiveKind.PassGate ? o.GateIndex : -1;
            foreach (GateTrigger gate in gates)
                if (gate != null) gate.SetNext(gate.Index == next);
        }
    }
}
