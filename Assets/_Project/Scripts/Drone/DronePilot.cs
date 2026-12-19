using FlyZone.Drone.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.Drone
{
    /// <summary>
    /// Glue between the pilot's input and the flight controller. Runs before
    /// <see cref="FlightController"/> each physics step, handles Reset (back to spawn, disarmed) and disarms on a crash.
    /// </summary>
    [RequireComponent(typeof(FlightInput), typeof(FlightController), typeof(Rigidbody))]
    [DefaultExecutionOrder(-2)]
    public sealed class DronePilot : MonoBehaviour
    {
        private FlightInput input;
        private FlightController controller;
        private QuadBody quad;
        private Rigidbody body;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;

        /// <summary>When false, input is ignored and the controller's setpoints are left to another driver (tests, demos).</summary>
        public bool PilotEnabled { get; set; } = true;

        private readonly AltitudeHold altitudeHold = new AltitudeHold();
        private float lastThrottle;

        /// <summary>The altitude-hold assist: W/S (or the stick around its middle) climb and descend, neutral holds.</summary>
        public bool AltitudeHoldOn { get; private set; }

        /// <summary>The height the assist holds, or null.</summary>
        public float? HeldAltitude => AltitudeHoldOn ? altitudeHold.TargetAltitude : null;

        private void Awake() => Init();

        internal void Init()
        {
            input = GetComponent<FlightInput>();
            controller = GetComponent<FlightController>();
            quad = GetComponent<QuadBody>();
            body = GetComponent<Rigidbody>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            AltitudeHoldOn = quad != null && quad.Config != null ? quad.Config.AltHoldOnByDefault : DroneConfig.DefaultAltHoldOn;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.gKey.wasPressedThisFrame) ToggleAltitudeHold();
        }

        /// <summary>Switches the assist (G). Switching off hands the keyboard the throttle in use, so nothing jumps.</summary>
        public void ToggleAltitudeHold()
        {
            AltitudeHoldOn = !AltitudeHoldOn;
            if (!AltitudeHoldOn && input != null && input.Armed) input.SetKeyboardThrottle(lastThrottle);
            altitudeHold.Reset();
        }

        private void OnEnable()
        {
            if (input != null) input.Reset += ResetToSpawn;
            if (quad != null) quad.Crashed += OnCrashed;
        }

        private void OnDisable()
        {
            if (input != null) input.Reset -= ResetToSpawn;
            if (quad != null) quad.Crashed -= OnCrashed;
        }

        /// <summary>A crash stops the motors, as a flight controller's crash detection would.</summary>
        internal void OnCrashed()
        {
            if (input != null) input.Disarm();
            controller.Armed = false;
        }

        private void FixedUpdate()
        {
            if (!PilotEnabled) return;
            // Re-arming after a crash does nothing until the drone is reset (R).
            if (quad != null && quad.HasCrashed && input.Armed) OnCrashed();

            PilotCommand command = PilotMapping.Map(input.Throttle, input.Roll, input.Pitch, input.Yaw, input.Armed);
            float throttle = command.Throttle;
            if (command.Armed && AltitudeHoldOn && quad != null && quad.Config != null)
            {
                float climb = AltitudeHoldInput.Climb(input.UsingKeyboardThrottle, input.ThrottleKeys, input.Throttle,
                    quad.Config.AltHoldStickDeadband);
                throttle = altitudeHold.Step(climb, quad.AltitudeAgl, body.linearVelocity.y,
                    Vector3.Dot(transform.up, Vector3.up), Time.fixedDeltaTime, quad.Config);
            }
            else
            {
                altitudeHold.Reset();
            }

            lastThrottle = command.Armed ? throttle : 0f;
            controller.Throttle = throttle;
            controller.Roll = command.Roll;
            controller.Pitch = command.Pitch;
            controller.Yaw = command.Yaw;
            controller.Armed = command.Armed;
        }

        /// <summary>Disarm and put the drone back where it started, at rest.</summary>
        public void ResetToSpawn()
        {
            if (input != null) input.Disarm();
            controller.Armed = false;
            if (quad != null) quad.ResetDetection();
            body.position = spawnPosition;
            body.rotation = spawnRotation;
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }
    }
}
