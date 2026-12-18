using UnityEngine;

namespace FlyZone.Drone.Input
{
    /// <summary>
    /// Stores per-axis calibration, deadzone, expo, inversion and the arming throttle guard
    /// threshold for gamepad and USB RC transmitter flight input.
    /// </summary>
    [CreateAssetMenu(fileName = "NewInputCalibration", menuName = "FlyZone/Input Calibration", order = 1)]
    public class InputCalibration : ScriptableObject
    {
        public const float DefaultArmThrottleThreshold = 0.05f; // TODO(human): tune

        [Header("Axes")]
        [Tooltip("Calibration and shaping for throttle (mapped from [-1, 1] to [0, 1]).")]
        [SerializeField] private AxisCalibration throttle = AxisCalibration.DefaultThrottle();

        [Tooltip("Calibration and shaping for yaw (left stick X in mode 2).")]
        [SerializeField] private AxisCalibration yaw = AxisCalibration.DefaultCentered();

        [Tooltip("Calibration and shaping for pitch (right stick Y in mode 2).")]
        [SerializeField] private AxisCalibration pitch = AxisCalibration.DefaultCentered();

        [Tooltip("Calibration and shaping for roll (right stick X in mode 2).")]
        [SerializeField] private AxisCalibration roll = AxisCalibration.DefaultCentered();

        [Header("Safety")]
        [Range(0f, 1f)]
        [Tooltip("Maximum shaped throttle [0, 1] allowed when arming. Arming is blocked at or above this value.")]
        [SerializeField] private float armThrottleThreshold = DefaultArmThrottleThreshold;

        [Header("Keyboard")]
        [Tooltip("Throttle ramp, axis ramp and deflection for keyboard flight.")]
        [SerializeField] private KeyboardTuning keyboard = KeyboardTuning.Default();

        /// <summary>Throttle axis calibration (output mapped to [0, 1]).</summary>
        public AxisCalibration Throttle { get => throttle; internal set => throttle = value; }

        /// <summary>Yaw axis calibration (output in [-1, 1]).</summary>
        public AxisCalibration Yaw { get => yaw; internal set => yaw = value; }

        /// <summary>Pitch axis calibration (output in [-1, 1]).</summary>
        public AxisCalibration Pitch { get => pitch; internal set => pitch = value; }

        /// <summary>Roll axis calibration (output in [-1, 1]).</summary>
        public AxisCalibration Roll { get => roll; internal set => roll = value; }

        /// <summary>Shaped throttle must be strictly below this threshold to arm.</summary>
        public float ArmThrottleThreshold { get => armThrottleThreshold; internal set => armThrottleThreshold = value; }

        /// <summary>Keyboard flight tunables.</summary>
        public KeyboardTuning Keyboard { get => keyboard; internal set => keyboard = value; }

        /// <summary>
        /// Resets all calibration values to their defaults.
        /// </summary>
        public void ApplyDefaults()
        {
            throttle = AxisCalibration.DefaultThrottle();
            yaw = AxisCalibration.DefaultCentered();
            pitch = AxisCalibration.DefaultCentered();
            roll = AxisCalibration.DefaultCentered();
            armThrottleThreshold = DefaultArmThrottleThreshold;
            keyboard = KeyboardTuning.Default();
            ClampValues();
        }

        /// <summary>
        /// Clamps all axis settings and safety thresholds to valid finite ranges.
        /// </summary>
        internal void ClampValues()
        {
            throttle.ClampValues();
            yaw.ClampValues();
            pitch.ClampValues();
            roll.ClampValues();
            keyboard.ClampValues();
            armThrottleThreshold = !float.IsFinite(armThrottleThreshold)
                ? DefaultArmThrottleThreshold
                : Mathf.Clamp01(armThrottleThreshold);
        }

        private void Reset()
        {
            ApplyDefaults();
        }

        private void OnValidate()
        {
            ClampValues();
        }
    }
}
