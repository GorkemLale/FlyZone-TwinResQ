using System;
using UnityEngine;

namespace FlyZone.Drone.Input
{
    /// <summary>
    /// Per-axis calibration endpoints and response shaping parameters for a gamepad or RC stick axis.
    /// </summary>
    [Serializable]
    public struct AxisCalibration
    {
        public const float DefaultMin = -1f;
        public const float DefaultCenter = 0f;
        public const float DefaultMax = 1f;
        public const float DefaultCenteredDeadzone = 0.05f; // TODO(human): tune
        public const float DefaultThrottleDeadzone = 0f;
        public const float DefaultExpo = 0f; // TODO(human): tune
        public const float MaxDeadzone = 0.95f;

        [Tooltip("Raw input reading corresponding to the minimum stick deflection (-1 after normalization).")]
        public float min;

        [Tooltip("Raw input reading corresponding to the neutral stick position (0 after normalization).")]
        public float center;

        [Tooltip("Raw input reading corresponding to the maximum stick deflection (+1 after normalization).")]
        public float max;

        [Range(0f, MaxDeadzone)]
        [Tooltip("Deadzone fraction around zero. Values inside the deadzone output 0; remaining travel is rescaled continuously to 1.")]
        public float deadzone;

        [Range(0f, 1f)]
        [Tooltip("Cubic exponential curve factor (0 = linear, 1 = full x^3 softness around zero).")]
        public float expo;

        [Tooltip("Invert the axis direction after endpoint normalization.")]
        public bool invert;

        public AxisCalibration(
            float min,
            float center,
            float max,
            float deadzone = 0f,
            float expo = 0f,
            bool invert = false)
        {
            this.min = min;
            this.center = center;
            this.max = max;
            this.deadzone = deadzone;
            this.expo = expo;
            this.invert = invert;
        }

        /// <summary>
        /// Returns default calibration for a spring-centered control axis (yaw, pitch, roll).
        /// </summary>
        public static AxisCalibration DefaultCentered()
        {
            return new AxisCalibration(
                DefaultMin,
                DefaultCenter,
                DefaultMax,
                DefaultCenteredDeadzone,
                DefaultExpo,
                false);
        }

        /// <summary>
        /// Returns default calibration for a throttle axis spanning [-1, 1] before remapping to [0, 1].
        /// </summary>
        public static AxisCalibration DefaultThrottle()
        {
            return new AxisCalibration(
                DefaultMin,
                DefaultCenter,
                DefaultMax,
                DefaultThrottleDeadzone,
                DefaultExpo,
                false);
        }

        /// <summary>
        /// Clamps all fields to finite, ordered and valid ranges.
        /// </summary>
        public void ClampValues()
        {
            if (!float.IsFinite(min))
            {
                min = DefaultMin;
            }

            if (!float.IsFinite(center))
            {
                center = DefaultCenter;
            }

            if (!float.IsFinite(max))
            {
                max = DefaultMax;
            }

            if (max < min)
            {
                max = min;
            }

            center = Mathf.Clamp(center, min, max);
            deadzone = !float.IsFinite(deadzone) ? 0f : Mathf.Clamp(deadzone, 0f, MaxDeadzone);
            expo = !float.IsFinite(expo) ? 0f : Mathf.Clamp(expo, 0f, 1f);
        }
    }
}
