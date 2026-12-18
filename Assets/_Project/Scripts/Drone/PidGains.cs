using System;
using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Proportional-integral-derivative gains and integral clamp for a single control axis.
    /// </summary>
    [Serializable]
    public struct PidGains
    {
        [Min(0f)]
        [Tooltip("Proportional gain (attitude: 1/s; rate: s/deg).")]
        public float kp;

        [Min(0f)]
        [Tooltip("Integral gain (attitude: 1/s^2; rate: 1/deg).")]
        public float ki;

        [Min(0f)]
        [Tooltip("Derivative gain (attitude: dimensionless; rate: s^2/deg).")]
        public float kd;

        [Min(0f)]
        [Tooltip("Maximum absolute integral term magnitude (attitude: deg/s; rate: normalized [0, 1]).")]
        public float maxIntegral;

        public PidGains(float kp, float ki, float kd, float maxIntegral = 0f)
        {
            this.kp = kp;
            this.ki = ki;
            this.kd = kd;
            this.maxIntegral = maxIntegral;
        }

        /// <summary>
        /// Clamps all gains and the integral limit so none are negative, NaN or infinite.
        /// </summary>
        public void ClampNonNegative()
        {
            kp = ClampMinZero(kp);
            ki = ClampMinZero(ki);
            kd = ClampMinZero(kd);
            maxIntegral = ClampMinZero(maxIntegral);
        }

        private static float ClampMinZero(float value)
        {
            return !float.IsFinite(value) || value < 0f ? 0f : value;
        }
    }
}
