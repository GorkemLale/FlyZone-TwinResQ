using System;
using UnityEngine;

namespace FlyZone.Drone.Input
{
    /// <summary>Tunables for keyboard flight. Lives in <see cref="InputCalibration"/>.</summary>
    [Serializable]
    public struct KeyboardTuning
    {
        public const float DefaultThrottleRate = 0.5f; // TODO(human): tune
        public const float DefaultAxisSlewRate = 4f; // TODO(human): tune
        public const float DefaultAxisScale = 0.6f; // TODO(human): tune

        [Tooltip("Throttle change per second while W or S is held (0..1 per second).")]
        public float throttleRate;

        [Tooltip("How fast yaw/pitch/roll ramp towards the key target (deflection per second), so a tap does not slam the attitude.")]
        public float axisSlewRate;

        [Range(0f, 1f)]
        [Tooltip("Stick deflection a held key produces for yaw, pitch and roll.")]
        public float axisScale;

        public static KeyboardTuning Default()
        {
            return new KeyboardTuning
            {
                throttleRate = DefaultThrottleRate,
                axisSlewRate = DefaultAxisSlewRate,
                axisScale = DefaultAxisScale,
            };
        }

        public void ClampValues()
        {
            throttleRate = float.IsFinite(throttleRate) ? Mathf.Clamp(throttleRate, 0.05f, 5f) : DefaultThrottleRate;
            axisSlewRate = float.IsFinite(axisSlewRate) ? Mathf.Clamp(axisSlewRate, 0.5f, 100f) : DefaultAxisSlewRate;
            axisScale = float.IsFinite(axisScale) ? Mathf.Clamp01(axisScale) : DefaultAxisScale;
        }
    }

    /// <summary>
    /// Keyboard flight state, plain C#. Keys are digital, so the throttle integrates while W/S is held and
    /// holds its value on release (like a stick that stays where you leave it), and yaw/pitch/roll ramp
    /// towards the key target instead of jumping. When no gamepad or transmitter throttle is present, or
    /// the keyboard throttle was used last, the keyboard owns the throttle.
    /// </summary>
    public sealed class KeyboardFlightKeys
    {
        /// <summary>Raw pad throttle change that hands the throttle back to the gamepad/transmitter.</summary>
        public const float PadTakeoverDelta = 0.05f;

        private bool _padPresent;
        private bool _hasLastPad;
        private float _lastPad;

        /// <summary>Keyboard throttle in [0, 1].</summary>
        public float Throttle { get; private set; }

        /// <summary>True after W/S was pressed, until the pad throttle moves.</summary>
        public bool ThrottleActive { get; private set; }

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float Roll { get; private set; }

        /// <summary>Whether <see cref="Throttle"/> should drive the aircraft instead of the pad throttle.</summary>
        public bool UsesKeyboardThrottle => ThrottleActive || !_padPresent;

        /// <summary>
        /// Records the raw pad throttle. Moving it by more than <see cref="PadTakeoverDelta"/> gives it the throttle back.
        /// </summary>
        public void ObservePadThrottle(float raw, bool present)
        {
            _padPresent = present;
            if (!present || !float.IsFinite(raw))
            {
                _hasLastPad = false;
                return;
            }

            if (_hasLastPad && Mathf.Abs(raw - _lastPad) > PadTakeoverDelta)
            {
                ThrottleActive = false;
            }

            // While the keyboard has the throttle, the stick is measured from where it was left: a slow move adds up.
            if (!ThrottleActive || !_hasLastPad) _lastPad = raw;
            _hasLastPad = true;
        }

        /// <summary>Advances the keyboard state by <paramref name="dt"/> seconds. Inputs are key axes in [-1, 1].</summary>
        public void Step(float throttleKeys, float yawKeys, float pitchKeys, float rollKeys, float dt, in KeyboardTuning tuning)
        {
            if (!float.IsFinite(dt) || dt <= 0f)
            {
                return;
            }

            float throttleInput = Clean(throttleKeys);
            ThrottleKeys = throttleInput;
            if (Mathf.Abs(throttleInput) > 0.01f)
            {
                ThrottleActive = true;
                Throttle = Mathf.Clamp01(Throttle + throttleInput * tuning.throttleRate * dt);
            }

            float maxStep = tuning.axisSlewRate * dt;
            Yaw = Mathf.MoveTowards(Yaw, Clean(yawKeys) * tuning.axisScale, maxStep);
            Pitch = Mathf.MoveTowards(Pitch, Clean(pitchKeys) * tuning.axisScale, maxStep);
            Roll = Mathf.MoveTowards(Roll, Clean(rollKeys) * tuning.axisScale, maxStep);
        }

        /// <summary>W/S as last stepped, in [-1, 1].</summary>
        public float ThrottleKeys { get; private set; }

        /// <summary>Sets the keyboard throttle, so it takes over smoothly from the altitude-hold assist.</summary>
        public void SetThrottle(float throttle)
        {
            Throttle = float.IsFinite(throttle) ? Mathf.Clamp01(throttle) : 0f;
        }

        /// <summary>Cuts the keyboard throttle to zero (on disarm and reset).</summary>
        public void ResetThrottle()
        {
            Throttle = 0f;
        }

        internal void ReleaseAxes()
        {
            ThrottleKeys = 0f;
            Yaw = 0f;
            Pitch = 0f;
            Roll = 0f;
        }

        /// <summary>Clears all keyboard state.</summary>
        public void Clear()
        {
            ReleaseAxes();
            Throttle = 0f;
            ThrottleActive = false;
            _hasLastPad = false;
        }

        /// <summary>Keyboard and pad combined: the larger deflection wins, so both can be used at once.</summary>
        public static float Merge(float pad, float keys)
        {
            return Mathf.Abs(keys) > Mathf.Abs(pad) ? keys : pad;
        }

        private static float Clean(float value)
        {
            return float.IsFinite(value) ? Mathf.Clamp(value, -1f, 1f) : 0f;
        }
    }
}
