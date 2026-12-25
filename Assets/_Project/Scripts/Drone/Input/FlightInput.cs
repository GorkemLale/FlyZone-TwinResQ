using System;
using FlyZone.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FlyZone.Drone.Input
{
    /// <summary>
    /// Thin MonoBehaviour that reads the <c>Flight</c> action map from an <see cref="InputActionAsset"/>,
    /// applies <see cref="InputCalibration"/> and <see cref="InputShaping"/>, enforces the
    /// <see cref="ArmGuard"/>, and exposes shaped axes and discrete button events for the flight model.
    /// It is also the drone's <see cref="IDroneArming"/> switch for the pre-flight check.
    /// </summary>
    public sealed class FlightInput : MonoBehaviour, IDroneArming
    {
        public const string ActionMapName = "Flight";
        public const string ThrottleActionName = "Throttle";
        public const string YawActionName = "Yaw";
        public const string PitchActionName = "Pitch";
        public const string RollActionName = "Roll";
        public const string ArmActionName = "Arm";
        public const string CameraToggleActionName = "CameraToggle";
        public const string ResetActionName = "Reset";
        public const string KeyThrottleActionName = "KeyThrottle";
        public const string KeyYawActionName = "KeyYaw";
        public const string KeyPitchActionName = "KeyPitch";
        public const string KeyRollActionName = "KeyRoll";

        private static readonly AxisCalibration FallbackThrottle = AxisCalibration.DefaultThrottle();
        private static readonly AxisCalibration FallbackCentered = AxisCalibration.DefaultCentered();
        private static readonly KeyboardTuning FallbackKeyboard = KeyboardTuning.Default();

        [SerializeField, Tooltip("InputActionAsset containing the Flight action map (e.g. Assets/_Project/Settings/Input/FlyZone.inputactions).")]
        private InputActionAsset inputActions;

        [SerializeField, Tooltip("Per-axis calibration, deadzone, expo, inversion and arm throttle guard threshold.")]
        private InputCalibration calibration;

        private readonly ArmGuard _armGuard = new ArmGuard();
        private readonly KeyboardFlightKeys _keys = new KeyboardFlightKeys();
        private readonly Menus.HeldButtons _menuKeys = new Menus.HeldButtons();
        private Menus.GamePress _arm, _cameraToggle, _reset;

        private InputActionMap _flightMap;
        private InputAction _throttleAction;
        private InputAction _yawAction;
        private InputAction _pitchAction;
        private InputAction _rollAction;
        private InputAction _armAction;
        private InputAction _cameraToggleAction;
        private InputAction _resetAction;
        private InputAction _keyThrottleAction;
        private InputAction _keyYawAction;
        private InputAction _keyPitchAction;
        private InputAction _keyRollAction;

        /// <summary>Shaped throttle command in [0, 1].</summary>
        public float Throttle { get; private set; }

        /// <summary>Shaped yaw command in [-1, 1].</summary>
        public float Yaw { get; private set; }

        /// <summary>Shaped pitch command in [-1, 1].</summary>
        public float Pitch { get; private set; }

        /// <summary>Shaped roll command in [-1, 1].</summary>
        public float Roll { get; private set; }

        /// <summary>W/S held right now: 1 up, -1 down, 0 neither (the altitude-hold assist's climb command).</summary>
        public float ThrottleKeys => _keys.ThrottleKeys;

        /// <summary>Hands the keyboard a throttle value, so switching the altitude-hold assist off does not jump.</summary>
        public void SetKeyboardThrottle(float throttle)
        {
            _keys.SetThrottle(throttle);
            if (_keys.UsesKeyboardThrottle) Throttle = _keys.Throttle;
        }

        /// <summary>True when the throttle comes from the keyboard (W/S) rather than a gamepad or transmitter.</summary>
        public bool UsingKeyboardThrottle => _keys.UsesKeyboardThrottle;

        /// <summary>Arming threshold in effect: throttle must be below it to arm.</summary>
        public float ArmThrottleThreshold => calibration != null
            ? calibration.ArmThrottleThreshold
            : InputCalibration.DefaultArmThrottleThreshold;

        /// <summary>Whether the aircraft is currently armed.</summary>
        public bool Armed => _armGuard.IsArmed;

        /// <summary>While true the arm key does nothing (the pre-flight check is not finished).</summary>
        public bool ArmingLocked
        {
            get => _armingLocked;
            set
            {
                _armingLocked = value;
                UpdateLock();
            }
        }

        /// <summary>While true the arm key also does nothing (the game is paused in the settings menu).</summary>
        public bool ArmingPaused
        {
            get => _armingPaused;
            set
            {
                _armingPaused = value;
                UpdateLock();
            }
        }

        /// <summary>While true the motors are off and the arm key does nothing (the mission is won).</summary>
        public bool Grounded
        {
            get => _grounded;
            set
            {
                if (_grounded == value) return;
                _grounded = value;
                UpdateLock();
                if (value) Disarm();
            }
        }

        private bool _armingLocked;
        private bool _armingPaused;
        private bool _grounded;

        // Three owners, one lock: each lets go only of its own part.
        private void UpdateLock() => _armGuard.Locked = _armingLocked || _armingPaused || _grounded;

        /// <summary>Raised whenever <see cref="Armed"/> changes.</summary>
        public event Action<bool> ArmedChanged;

        /// <summary>Raised when the camera toggle action is performed.</summary>
        public event Action CameraToggle;

        /// <summary>Raised when the reset action is performed.</summary>
        public event Action Reset;

        private void OnEnable()
        {
            if (calibration == null)
            {
                Debug.LogWarning("[FlyZone] FlightInput has no InputCalibration assigned; using built-in defaults.", this);
            }

            if (inputActions == null)
            {
                Debug.LogWarning("[FlyZone] FlightInput has no InputActionAsset assigned.", this);
                return;
            }

            _flightMap = inputActions.FindActionMap(ActionMapName, throwIfNotFound: false);
            if (_flightMap == null)
            {
                Debug.LogWarning($"[FlyZone] InputActionAsset '{inputActions.name}' does not contain a '{ActionMapName}' action map.", this);
                return;
            }

            _throttleAction = _flightMap.FindAction(ThrottleActionName, throwIfNotFound: false);
            _yawAction = _flightMap.FindAction(YawActionName, throwIfNotFound: false);
            _pitchAction = _flightMap.FindAction(PitchActionName, throwIfNotFound: false);
            _rollAction = _flightMap.FindAction(RollActionName, throwIfNotFound: false);
            _armAction = _flightMap.FindAction(ArmActionName, throwIfNotFound: false);
            _cameraToggleAction = _flightMap.FindAction(CameraToggleActionName, throwIfNotFound: false);
            _resetAction = _flightMap.FindAction(ResetActionName, throwIfNotFound: false);
            _keyThrottleAction = _flightMap.FindAction(KeyThrottleActionName, throwIfNotFound: false);
            _keyYawAction = _flightMap.FindAction(KeyYawActionName, throwIfNotFound: false);
            _keyPitchAction = _flightMap.FindAction(KeyPitchActionName, throwIfNotFound: false);
            _keyRollAction = _flightMap.FindAction(KeyRollActionName, throwIfNotFound: false);
            _keys.Clear();

            if (_armAction != null)
            {
                _armAction.performed += OnArmPerformed;
            }

            if (_cameraToggleAction != null)
            {
                _cameraToggleAction.performed += OnCameraTogglePerformed;
            }

            if (_resetAction != null)
            {
                _resetAction.performed += OnResetPerformed;
            }

            ApplyControllerOverrides(_flightMap);
            ControllerSettings.Changed += OnControllerSettingsChanged;
            _flightMap.Enable();
            ReadAxes();
        }

        private void OnDisable()
        {
            ControllerSettings.Changed -= OnControllerSettingsChanged;

            if (_armAction != null)
            {
                _armAction.performed -= OnArmPerformed;
            }

            if (_cameraToggleAction != null)
            {
                _cameraToggleAction.performed -= OnCameraTogglePerformed;
            }

            if (_resetAction != null)
            {
                _resetAction.performed -= OnResetPerformed;
            }

            _flightMap?.Disable();
            _flightMap = null;
            _throttleAction = null;
            _yawAction = null;
            _pitchAction = null;
            _rollAction = null;
            _armAction = null;
            _cameraToggleAction = null;
            _resetAction = null;
            _keyThrottleAction = null;
            _keyYawAction = null;
            _keyPitchAction = null;
            _keyRollAction = null;
            _keys.Clear();

            Throttle = 0f;
            Yaw = 0f;
            Pitch = 0f;
            Roll = 0f;
            Disarm();
        }

        private void LateUpdate()
        {
            if (_flightMap == null || !_flightMap.enabled)
            {
                return;
            }

            if (_arm.Consume())
            {
                AxisCalibration throttleCal = CalibrationFor(ControllerControl.Throttle);
                float rawThrottle = _throttleAction != null ? _throttleAction.ReadValue<float>() : 0f;
                TryToggleArm(InputShaping.ShapeThrottle(rawThrottle, in throttleCal));
            }
            if (_cameraToggle.Consume()) CameraToggle?.Invoke();
            if (_reset.Consume())
            {
                _keys.ResetThrottle();
                Reset?.Invoke();
            }
            ReadAxes();
        }

        /// <summary>
        /// Immediately disarms the aircraft regardless of throttle.
        /// </summary>
        public void Disarm()
        {
            // A keyboard has no stick position to disagree with, so disarming also cuts its throttle;
            // otherwise the arming guard would silently refuse the next Space press.
            _keys.ResetThrottle();
            if (_keys.UsesKeyboardThrottle)
            {
                Throttle = 0f;
            }

            if (_armGuard.Disarm())
            {
                ArmedChanged?.Invoke(false);
            }
        }

        internal void ApplyRawAxes(float rawThrottle, float rawYaw, float rawPitch, float rawRoll)
        {
            AxisCalibration throttleCal = CalibrationFor(ControllerControl.Throttle);
            AxisCalibration yawCal = CalibrationFor(ControllerControl.Yaw);
            AxisCalibration pitchCal = CalibrationFor(ControllerControl.Pitch);
            AxisCalibration rollCal = CalibrationFor(ControllerControl.Roll);

            Throttle = InputShaping.ShapeThrottle(rawThrottle, in throttleCal);
            Yaw = InputShaping.ShapeAxis(rawYaw, in yawCal);
            Pitch = InputShaping.ShapeAxis(rawPitch, in pitchCal);
            Roll = InputShaping.ShapeAxis(rawRoll, in rollCal);
        }

        /// <summary>
        /// Folds keyboard keys into the shaped pad axes set by <see cref="ApplyRawAxes"/>.
        /// <paramref name="padThrottlePresent"/> is false when no gamepad or transmitter throttle is connected.
        /// </summary>
        internal void ApplyKeyboard(float rawPadThrottle, bool padThrottlePresent,
            float throttleKeys, float yawKeys, float pitchKeys, float rollKeys, float dt)
        {
            KeyboardTuning tuning = calibration != null ? calibration.Keyboard : FallbackKeyboard;
            tuning.axisScale = GameSettings.Sensitivity; // the player's keyboard sensitivity (settings menu)
            _keys.ObservePadThrottle(rawPadThrottle, padThrottlePresent);
            _keys.Step(throttleKeys, yawKeys, pitchKeys, rollKeys, dt, in tuning);
            // With the motors off, W must not wind up a throttle nobody sees: the arm guard would then refuse Space.
            if (!Armed) _keys.ResetThrottle();

            if (_keys.UsesKeyboardThrottle)
            {
                Throttle = _keys.Throttle;
            }

            Yaw = KeyboardFlightKeys.Merge(Yaw, _keys.Yaw);
            Pitch = KeyboardFlightKeys.Merge(Pitch, _keys.Pitch);
            Roll = KeyboardFlightKeys.Merge(Roll, _keys.Roll);
        }

        /// <summary>Arms against the current throttle source (the pre-flight check's ARM button). True when armed afterwards.</summary>
        public bool TryArm()
        {
            if (Armed)
            {
                return true;
            }

            AxisCalibration throttleCal = CalibrationFor(ControllerControl.Throttle);
            float rawThrottle = _throttleAction != null ? _throttleAction.ReadValue<float>() : 0f;
            return TryToggleArm(InputShaping.ShapeThrottle(rawThrottle, in throttleCal)) && Armed;
        }

        /// <summary>Toggles arming against the current throttle source; returns true if the state changed.</summary>
        internal bool TryToggleArm(float padThrottle)
        {
            Throttle = _keys.UsesKeyboardThrottle ? _keys.Throttle : padThrottle;
            if (!_armGuard.TryToggle(Throttle, ArmThrottleThreshold))
            {
                return false;
            }

            if (!Armed && _keys.UsesKeyboardThrottle)
            {
                _keys.ResetThrottle();
                Throttle = 0f;
            }

            ArmedChanged?.Invoke(Armed);
            return true;
        }

        private void ReadAxes()
        {
            float throttleKeys = ReadKey(_keyThrottleAction);
            float yawKeys = ReadKey(_keyYawAction);
            float pitchKeys = ReadKey(_keyPitchAction);
            float rollKeys = ReadKey(_keyRollAction);
            if (!Menus.GameHasInput)
            {
                // Physics can resume before the next input sample. Release transient commands, keeping the throttle.
                _keys.ReleaseAxes();
                Yaw = Pitch = Roll = 0f;
                return;
            }

            float rawThrottle = _throttleAction != null ? _throttleAction.ReadValue<float>() : 0f;
            float rawYaw = _yawAction != null ? _yawAction.ReadValue<float>() : 0f;
            float rawPitch = _pitchAction != null ? _pitchAction.ReadValue<float>() : 0f;
            float rawRoll = _rollAction != null ? _rollAction.ReadValue<float>() : 0f;
            ApplyRawAxes(rawThrottle, rawYaw, rawPitch, rawRoll);

            bool padPresent = _throttleAction != null && _throttleAction.controls.Count > 0;
            ApplyKeyboard(rawThrottle, padPresent, throttleKeys, yawKeys, pitchKeys, rollKeys, Time.deltaTime);
        }

        private float ReadKey(InputAction action)
        {
            if (action == null) return 0f;
            bool blocked = false;
            foreach (var control in action.controls)
                if (control is ButtonControl button)
                    blocked |= _menuKeys.Blocked(button, button.isPressed, button.wasPressedThisFrame);
            return blocked ? 0f : action.ReadValue<float>();
        }

        private void OnArmPerformed(InputAction.CallbackContext context) => _arm.Record();
        private void OnCameraTogglePerformed(InputAction.CallbackContext context) => _cameraToggle.Record();
        private void OnResetPerformed(InputAction.CallbackContext context) => _reset.Record();

        private void OnControllerSettingsChanged()
        {
            ApplyControllerOverrides(_flightMap);
        }

        private AxisCalibration CalibrationFor(ControllerControl axis)
        {
            bool hasCal = calibration != null;
            AxisCalibration cal = axis switch
            {
                ControllerControl.Throttle => hasCal ? calibration.Throttle : FallbackThrottle,
                ControllerControl.Yaw => hasCal ? calibration.Yaw : FallbackCentered,
                ControllerControl.Pitch => hasCal ? calibration.Pitch : FallbackCentered,
                _ => hasCal ? calibration.Roll : FallbackCentered,
            };

            if (ControllerSettings.Inverted(axis))
            {
                cal.invert = !cal.invert;
            }

            return cal;
        }

        /// <summary>
        /// Applies saved joystick and gamepad overrides from <see cref="ControllerSettings"/> to the <c>Flight</c>
        /// action map without touching keyboard bindings.
        /// </summary>
        internal static void ApplyControllerOverrides(InputActionMap flightMap)
        {
            if (flightMap == null)
            {
                return;
            }

            foreach (ControllerControl control in ControllerSettings.All)
            {
                InputAction action = flightMap.FindAction(ControllerSettings.ActionName(control), throwIfNotFound: false);
                if (action == null)
                {
                    continue;
                }

                foreach (ControllerScheme scheme in ControllerSettings.Schemes)
                {
                    string group = ControllerSettings.SchemeName(scheme);
                    string path = ControllerSettings.BindingOverride(control, scheme);
                    if (string.IsNullOrEmpty(path))
                    {
                        action.RemoveBindingOverride(InputBinding.MaskByGroup(group));
                    }
                    else
                    {
                        action.ApplyBindingOverride(new InputBinding { groups = group, overridePath = path });
                    }
                }
            }
        }
    }
}
