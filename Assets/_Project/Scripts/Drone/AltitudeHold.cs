using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Altitude-hold assist, plain C#. A climb command in [-1, 1] becomes a climb-rate target; at zero the height
    /// at that moment (plus a short lead for the speed still carried) is held by an outer height loop. An inner
    /// climb-rate PI loop asks for a vertical acceleration, turned into throttle around this drone's hover throttle
    /// and corrected for tilt, so the assist behaves the same on a light or a heavy build.
    /// </summary>
    public sealed class AltitudeHold
    {
        // How far ahead the height target is set when the pilot lets go while still climbing or sinking (s).
        const float LatchLeadSeconds = 0.3f;
        // Close to the ground the descent slows down for a soft touchdown: this fast at the ground (m/s) and this much
        // faster per metre above it.
        const float TouchdownSpeed = 0.5f, TouchdownGain = 0.5f;
        // Throttle is corrected for tilt only down to this cosine (about 60°), so a hard bank cannot ask for full power.
        const float MinTiltCosine = 0.5f;
        // Throttle this far down, on the ground and no longer sinking fast: the drone has landed and the motors idle,
        // as a flight controller's land detector does. Otherwise the climb loop would hold them near hover on the ground.
        internal const float LandStick = -0.95f, LandedSinkSpeed = 0.3f;

        private readonly Pid climbRate = new Pid();
        private float? target;

        /// <summary>The height being held (m), or null while the pilot climbs or descends.</summary>
        public float? TargetAltitude => target;

        public void Reset()
        {
            climbRate.Reset();
            target = null;
        }

        /// <param name="climb">Climb command in [-1, 1]: up, down, or 0 to hold.</param>
        /// <param name="altitude">Height (m) above a fixed level, as a barometer gives it: not above whatever is below.</param>
        /// <param name="verticalSpeed">Upward speed (m/s).</param>
        /// <param name="tiltCosine">Cosine of the tilt from level (1 when level).</param>
        /// <param name="clearance">Height above what is below the drone (m); slows the descent near the ground.</param>
        /// <param name="onGround">The drone stands on something: with the throttle right down it has landed.</param>
        /// <returns>Throttle in [0, 1].</returns>
        public float Step(float climb, float altitude, float verticalSpeed, float tiltCosine, float dt, DroneConfig config,
            float clearance = float.PositiveInfinity, bool onGround = false)
        {
            if (!(dt > 0f)) return Mathf.Clamp01(config.HoverThrottle);
            climb = float.IsFinite(climb) ? Mathf.Clamp(climb, -1f, 1f) : 0f;

            if (onGround && climb <= LandStick && verticalSpeed > -LandedSinkSpeed)
            {
                Reset();
                return 0f;
            }

            float targetSpeed;
            if (climb != 0f)
            {
                target = null;
                targetSpeed = climb > 0f ? climb * config.AltHoldMaxClimbRate : climb * Mathf.Min(config.AltHoldMaxDescentRate, TouchdownSpeed + TouchdownGain * Mathf.Max(0f, clearance));
            }
            else
            {
                target ??= Mathf.Min(config.FlightCeiling, altitude + verticalSpeed * LatchLeadSeconds);
                targetSpeed = Mathf.Clamp((target.Value - altitude) * config.AltHoldAltitudeGain,
                    -config.AltHoldMaxDescentRate, config.AltHoldMaxClimbRate);
            }

            // Keep the climb controller from building up throttle against the fence.
            float ceilingSpeed = (config.FlightCeiling - altitude) * config.FenceSpeedGain;
            targetSpeed = Mathf.Min(targetSpeed, Mathf.Max(-config.AltHoldMaxDescentRate, ceilingSpeed));

            float g = DroneConfigMath.StandardGravityMps2;
            float accel = climbRate.Step(targetSpeed, verticalSpeed, dt, config.AltHoldClimbPid, config.AltHoldMaxAccel);
            float cos = Mathf.Max(MinTiltCosine, float.IsFinite(tiltCosine) ? tiltCosine : 1f);
            return Mathf.Clamp01(config.HoverThrottle * (g + accel) / (g * cos));
        }
    }

    /// <summary>Turns the pilot's throttle into the assist's climb command.</summary>
    public static class AltitudeHoldInput
    {
        /// <param name="keyboard">True when the keyboard owns the throttle.</param>
        /// <param name="throttleKeys">W/S as -1, 0 or 1.</param>
        /// <param name="stickThrottle">The shaped stick throttle in [0, 1]; its middle holds the height.</param>
        /// <param name="deadband">Half-width of the hold band around the stick's middle, as a fraction of its half travel.</param>
        public static float Climb(bool keyboard, float throttleKeys, float stickThrottle, float deadband)
        {
            if (keyboard) return float.IsFinite(throttleKeys) ? Mathf.Clamp(throttleKeys, -1f, 1f) : 0f;
            if (!float.IsFinite(stickThrottle)) return 0f;
            float s = Mathf.Clamp((stickThrottle - .5f) * 2f, -1f, 1f);
            deadband = Mathf.Clamp(deadband, 0f, .9f);
            if (Mathf.Abs(s) <= deadband) return 0f;
            return Mathf.Sign(s) * (Mathf.Abs(s) - deadband) / (1f - deadband);
        }
    }
}
