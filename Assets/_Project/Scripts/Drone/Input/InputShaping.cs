using System;

namespace FlyZone.Drone.Input
{
    /// <summary>
    /// Pure input shaping functions for gamepad and RC transmitter axes:
    /// endpoint normalization, inversion, continuous rescaled deadzone,
    /// Betaflight-style cubic expo, and throttle remapping.
    /// </summary>
    public static class InputShaping
    {
        /// <summary>
        /// Piecewise-linearly normalizes <paramref name="raw"/> using calibrated
        /// <paramref name="min"/>, <paramref name="center"/> and <paramref name="max"/>
        /// endpoints into [-1, 1]. Returns 0 if any input is non-finite or the active
        /// half-span is zero or inverted.
        /// </summary>
        public static float Normalize(float raw, float min, float center, float max)
        {
            if (!float.IsFinite(raw) || !float.IsFinite(min) || !float.IsFinite(center) || !float.IsFinite(max))
            {
                return 0f;
            }

            if (raw >= center)
            {
                float span = max - center;
                if (span <= 0f)
                {
                    return 0f;
                }

                return Clamp01((raw - center) / span);
            }

            float lowerSpan = center - min;
            if (lowerSpan <= 0f)
            {
                return 0f;
            }

            return -Clamp01((center - raw) / lowerSpan);
        }

        /// <summary>
        /// Negates <paramref name="value"/> when <paramref name="invert"/> is true.
        /// Returns 0 for non-finite inputs.
        /// </summary>
        public static float ApplyInvert(float value, bool invert)
        {
            if (!float.IsFinite(value) || value == 0f)
            {
                return 0f;
            }

            return invert ? -value : value;
        }

        /// <summary>
        /// Applies a symmetric deadzone around zero on [-1, 1] and rescales the remaining
        /// range continuously so output is 0 at |x| &lt;= deadzone and +/-1 at |x| = 1.
        /// </summary>
        public static float ApplyDeadzone(float value, float deadzone)
        {
            if (!float.IsFinite(value))
            {
                return 0f;
            }

            float clamped = Clamp(value, -1f, 1f);
            float dz = !float.IsFinite(deadzone)
                ? 0f
                : Clamp(deadzone, 0f, AxisCalibration.MaxDeadzone);

            float magnitude = Math.Abs(clamped);
            if (magnitude <= dz)
            {
                return 0f;
            }

            float rescaled = (magnitude - dz) / (1f - dz);
            return clamped < 0f ? -rescaled : rescaled;
        }

        /// <summary>
        /// Applies a Betaflight-style cubic expo curve:
        /// <c>out = x * (1 - e) + x^3 * e</c>, where <c>x</c> is clamped to [-1, 1]
        /// and <c>e</c> is clamped to [0, 1]. Preserves endpoints (-1, 0, +1),
        /// odd symmetry and strict monotonicity.
        /// </summary>
        public static float ApplyExpo(float value, float expo)
        {
            if (!float.IsFinite(value))
            {
                return 0f;
            }

            float x = Clamp(value, -1f, 1f);
            float e = Clamp01(expo);
            return (x * (1f - e)) + (x * x * x * e);
        }

        /// <summary>
        /// Remaps a bipolar throttle reading in [-1, 1] linearly to [0, 1]
        /// (-1 maps to 0 idle, 0 maps to 0.5, +1 maps to 1 full throttle).
        /// Returns 0 (safe idle) for non-finite inputs.
        /// </summary>
        public static float RemapThrottle(float value)
        {
            if (!float.IsFinite(value))
            {
                return 0f;
            }

            float clamped = Clamp(value, -1f, 1f);
            return (clamped + 1f) * 0.5f;
        }

        /// <summary>
        /// Runs the full shaping pipeline for a centered axis (yaw, pitch, roll):
        /// normalize -&gt; invert -&gt; deadzone -&gt; expo. Output is in [-1, 1].
        /// </summary>
        public static float ShapeAxis(float raw, in AxisCalibration calibration)
        {
            float normalized = Normalize(raw, calibration.min, calibration.center, calibration.max);
            float oriented = ApplyInvert(normalized, calibration.invert);
            float deadzoned = ApplyDeadzone(oriented, calibration.deadzone);
            return ApplyExpo(deadzoned, calibration.expo);
        }

        /// <summary>
        /// Runs the full shaping pipeline for a throttle axis:
        /// normalize -&gt; invert -&gt; remap [-1, 1] to [0, 1] -&gt; bottom deadzone -&gt; expo.
        /// Returns 0 (safe idle) for non-finite inputs.
        /// </summary>
        public static float ShapeThrottle(float raw, in AxisCalibration calibration)
        {
            if (!float.IsFinite(raw))
            {
                return 0f;
            }

            float normalized = Normalize(raw, calibration.min, calibration.center, calibration.max);
            float oriented = ApplyInvert(normalized, calibration.invert);
            float remapped = RemapThrottle(oriented);
            float deadzoned = ApplyDeadzone(remapped, calibration.deadzone);
            return Clamp01(ApplyExpo(deadzoned, calibration.expo));
        }

        private static float Clamp01(float value)
        {
            return !float.IsFinite(value) ? 0f : Clamp(value, 0f, 1f);
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min)
            {
                return min;
            }

            if (value > max)
            {
                return max;
            }

            return value;
        }
    }
}
