using FlyZone.Core;
using FlyZone.Core.Text;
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
    public sealed class DronePilot : MonoBehaviour, IPilotSticks, IFlightAreaWarning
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
        public bool NearEdge { get; private set; }
        public bool NearCeiling { get; private set; }

        /// <summary>The altitude-hold assist: W/S (or the stick around its middle) climb and descend, neutral holds.</summary>
        public bool AltitudeHoldOn { get; private set; }
        private bool holdByDefault = DroneConfig.DefaultAltHoldOn;

        /// <summary>The height the assist holds, or null (also while acro mode pauses it).</summary>
        public float? HeldAltitude => AssistActive ? altitudeHold.TargetAltitude : null;

        /// <summary>Angle (self-level) or acro (rate) mode; M switches.</summary>
        public FlightMode Mode { get; private set; } = FlightMode.Angle;

        /// <summary>The assist flies the throttle only in angle mode; acro leaves the throttle to the pilot.</summary>
        private bool AssistActive => AltitudeHoldOn && Mode == FlightMode.Angle;

        private float lastRoll, lastPitch, lastYaw;
        private bool lastArmed;
        private Menus.GamePress assistKey, modeKey;

        // The sticks as the pilot holds them, armed or not: a disarmed drone still shows a throttle left up.
        float IPilotSticks.Throttle => input != null ? input.Throttle : 0f;
        float IPilotSticks.MotorThrottle => lastThrottle;
        float IPilotSticks.ArmThrottleThreshold => input != null ? input.ArmThrottleThreshold : InputCalibration.DefaultArmThrottleThreshold;
        float IPilotSticks.Roll => input != null ? input.Roll : 0f;
        float IPilotSticks.Pitch => input != null ? input.Pitch : 0f;
        float IPilotSticks.Yaw => input != null ? input.Yaw : 0f;
        bool IPilotSticks.Armed => lastArmed;
        bool IPilotSticks.AssistFliesThrottle => lastArmed && AssistActive;

        float IPilotSticks.HoverThrottle
        {
            get
            {
                if (quad == null || quad.Config == null) return float.NaN;
                float hover = DroneConfigMath.HoverThrottle(quad.Config.TotalMass, quad.Config.MotorMaxThrust);
                return hover > 0f ? hover : float.NaN;
            }
        }

        private void Awake() => Init();

        internal void Init()
        {
            input = GetComponent<FlightInput>();
            controller = GetComponent<FlightController>();
            quad = GetComponent<QuadBody>();
            body = GetComponent<Rigidbody>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            holdByDefault = quad != null && quad.Config != null ? quad.Config.AltHoldOnByDefault : DroneConfig.DefaultAltHoldOn;
            GameSettings.AltitudeHoldDefault = holdByDefault;
            AltitudeHoldOn = GameSettings.AltitudeHold(holdByDefault);
            // Subscribed here (not OnEnable), so EditMode tests see it too; a destroyed pilot ignores the event.
            GameSettings.Changed -= OnSettingsChanged;
            GameSettings.Changed += OnSettingsChanged;
        }

        private void OnDestroy() => GameSettings.Changed -= OnSettingsChanged;

        /// <summary>The settings menu changed something: follow the assist choice and leave acro if it is no longer allowed.</summary>
        internal void OnSettingsChanged()
        {
            if (this == null) return;
            // Without a choice (after "Defaults") the drone's own default counts, as the menu's switch shows.
            bool wanted = GameSettings.AltitudeHold(holdByDefault);
            if (wanted != AltitudeHoldOn) SwitchAltitudeHold(wanted);
            if (Mode == FlightMode.Acro && !AcroAllowed) ToggleFlightMode();
        }

        private bool AcroAllowed => GameSettings.AcroAllowed && (quad == null || quad.Config == null || quad.Config.AllowAcroMode);

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.gKey.wasPressedThisFrame) assistKey.Record();
            if (keyboard != null && keyboard.mKey.wasPressedThisFrame) modeKey.Record();
        }

        private void LateUpdate()
        {
            if (assistKey.Consume()) ToggleAltitudeHold();
            if (modeKey.Consume()) ToggleFlightMode();
        }

        /// <summary>
        /// Switches angle ↔ acro (M), unless the config locks acro out. Entering acro while the assist flies the
        /// throttle hands the keyboard the throttle in use, as switching the assist off does.
        /// </summary>
        public void ToggleFlightMode()
        {
            if (Mode == FlightMode.Angle && !AcroAllowed) return;
            if (Mode == FlightMode.Angle && AssistActive && input != null && input.Armed) input.SetKeyboardThrottle(lastThrottle);
            Mode = Mode == FlightMode.Angle ? FlightMode.Acro : FlightMode.Angle;
            altitudeHold.Reset();
        }

        /// <summary>Switches the assist (G). Switching off hands the keyboard the throttle in use, so nothing jumps.</summary>
        public void ToggleAltitudeHold()
        {
            SwitchAltitudeHold(!AltitudeHoldOn);
            GameSettings.SetAltitudeHold(AltitudeHoldOn); // G is remembered, like the menu's switch
        }

        private void SwitchAltitudeHold(bool on)
        {
            AltitudeHoldOn = on;
            if (!AltitudeHoldOn && Mode == FlightMode.Angle && input != null && input.Armed) input.SetKeyboardThrottle(lastThrottle);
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
            if (quad != null && quad.Config != null)
            {
                var area = new FlightArea(body.position, quad.Config);
                if (area.NeedsReset)
                {
                    ResetToSpawn();
                    return;
                }

                NearEdge = area.NearEdge;
                NearCeiling = area.NearCeiling;
                if (input.Armed && Mode == FlightMode.Angle && (NearEdge || NearCeiling))
                    body.linearVelocity = area.Assist(body.linearVelocity, Time.fixedDeltaTime);
            }

            // Re-arming after a crash does nothing until the drone is reset (R).
            if (quad != null && quad.HasCrashed && input.Armed) OnCrashed();

            PilotCommand command = PilotMapping.Map(input.Throttle, input.Roll, input.Pitch, input.Yaw, input.Armed);
            float throttle = command.Throttle;
            if (command.Armed && AssistActive && quad != null && quad.Config != null)
            {
                float climb = AltitudeHoldInput.Climb(input.UsingKeyboardThrottle, input.ThrottleKeys, input.Throttle,
                    quad.Config.AltHoldStickDeadband);
                throttle = altitudeHold.Step(climb, body.position.y, body.linearVelocity.y,
                    Vector3.Dot(transform.up, Vector3.up), Time.fixedDeltaTime, quad.Config, quad.AltitudeAgl, quad.OnGround);
            }
            else
            {
                altitudeHold.Reset();
            }

            lastThrottle = command.Armed ? throttle : 0f;
            lastRoll = command.Armed ? -command.Roll : 0f; // the pilot's stick, before the controller's sign flip
            lastPitch = command.Armed ? command.Pitch : 0f;
            lastYaw = command.Armed ? command.Yaw : 0f;
            lastArmed = command.Armed;
            controller.Throttle = throttle;
            controller.Roll = command.Roll;
            controller.Pitch = command.Pitch;
            controller.Yaw = command.Yaw;
            controller.Armed = command.Armed;
            controller.Mode = Mode;
        }

        /// <summary>Disarm and put the drone back where it started, at rest.</summary>
        public void ResetToSpawn()
        {
            if (input != null) input.Disarm();
            controller.Armed = false;
            lastThrottle = lastRoll = lastPitch = lastYaw = 0f;
            lastArmed = false;
            NearEdge = NearCeiling = false;
            Mode = FlightMode.Angle; // back on the pad, the drone levels itself again
            controller.Mode = Mode;
            altitudeHold.Reset();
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
