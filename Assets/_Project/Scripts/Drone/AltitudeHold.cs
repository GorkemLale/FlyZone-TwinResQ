using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// The hover assist's hold on the height, plain C#. A climb command in [-1, 1] becomes a climb-rate target; at zero the
    /// drone stops and an outer height loop holds the height where it stopped. An inner climb-rate PI loop asks for a
    /// vertical acceleration, turned into throttle around this drone's hover throttle and corrected for tilt, so the assist
    /// behaves the same on a light or a heavy build. Standing on the ground the motors idle until the pilot climbs.
    /// </summary>
    public sealed class AltitudeHold
    {
        // Close to the ground the descent slows down for a soft touchdown: this fast at the ground (m/s) and this much
        // faster per metre above it.
        const float TouchdownSpeed = 0.5f, TouchdownGain = 0.5f;
        // Throttle is corrected for tilt only down to this cosine (about 60°), so a hard bank cannot ask for full power.
        const float MinTiltCosine = 0.5f;
        // Throttle this far down, on the ground and no longer sinking fast: the drone has landed and the motors idle,
        // as a flight controller's land detector does. Otherwise the climb loop would hold them near hover on the ground,
        // where the drone weighs next to nothing and the wind pushes it along.
        internal const float LandStick = -0.95f, LandedSinkSpeed = 0.3f;
        // Thrust of the idling motors, as a share of what this drone needs to hover.
        internal const float IdleShare = 0.2f;

        private readonly Pid climbRate = new Pid();
        private float? target;
        private bool landed = true;
        private float standingFor;

        /// <summary>The height being held (m), or null while the drone climbs, descends, stops or stands.</summary>
        public float? TargetAltitude => target;

        /// <summary>The drone stands on the ground with its motors idling, until the pilot climbs.</summary>
        public bool Landed => landed;

        public void Reset()
        {
            climbRate.Reset();
            target = null;
            landed = true; // before the first take-off; in the air the next step finds that out
            standingFor = 0f;
        }

        /// <param name="climb">Climb command in [-1, 1]: up, down, or 0 to hold.</param>
        /// <param name="altitude">Height (m) above a fixed level, as a barometer gives it: not above whatever is below.</param>
        /// <param name="verticalSpeed">Upward speed (m/s).</param>
        /// <param name="tiltCosine">Cosine of the tilt from level (1 when level).</param>
        /// <param name="clearance">Height above what is below the drone (m); slows the descent near the ground.</param>
        /// <param name="onGround">The drone touches something: with the throttle right down, or resting there, it has landed.</param>
        /// <returns>Throttle in [0, 1].</returns>
        public float Step(float climb, float altitude, float verticalSpeed, float tiltCosine, float dt, DroneConfig config,
            float clearance = float.PositiveInfinity, bool onGround = false)
        {
            if (!(dt > 0f)) return Mathf.Clamp01(config.HoverThrottle);
            climb = float.IsFinite(climb) ? Mathf.Clamp(climb, -1f, 1f) : 0f;

            bool resting = onGround && climb <= 0f && verticalSpeed > -LandedSinkSpeed;
            standingFor = resting && clearance < config.AirborneHeight ? standingFor + dt : 0f;
            if (!resting) landed = false;
            else if (climb <= LandStick || standingFor >= config.LandedSettleSeconds) landed = true;
            if (landed)
            {
                climbRate.Reset();
                target = null;
                return Mathf.Clamp01(config.HoverThrottle * IdleShare);
            }

            PidGains gains = config.AltHoldClimbPid;
            bool held = target != null;
            float targetSpeed;
            if (climb != 0f)
            {
                target = null;
                targetSpeed = climb > 0f ? climb * config.AltHoldMaxClimbRate : climb * Mathf.Min(config.AltHoldMaxDescentRate, TouchdownSpeed + TouchdownGain * Mathf.Max(0f, clearance));
            }
            else
            {
                // Stop first, then take the height: one taken earlier lay below the point where the drone could stop, and it
                // sank back after every climb.
                if (target == null && (Mathf.Abs(verticalSpeed) < DroneConfig.AltHoldTakeSpeedMps || altitude >= config.FlightCeiling))
                    target = Mathf.Min(config.FlightCeiling, altitude + verticalSpeed / Mathf.Max(1f, gains.kp));
                targetSpeed = target == null
                    ? 0f
                    : Mathf.Clamp((target.Value - altitude) * config.AltHoldAltitudeGain, -config.AltHoldMaxDescentRate, config.AltHoldMaxClimbRate);
            }

            // Keep the climb controller from building up throttle against the fence.
            float ceilingSpeed = (config.FlightCeiling - altitude) * config.FenceSpeedGain;
            targetSpeed = Mathf.Min(targetSpeed, Mathf.Max(-config.AltHoldMaxDescentRate, ceilingSpeed));

            // The integral is for holding a height. Wound up in a climb, it would carry the drone on after the key is let go.
            if (target == null || !held) climbRate.Reset();
            float g = DroneConfigMath.StandardGravityMps2;
            float accel = climbRate.Step(targetSpeed, verticalSpeed, dt, gains, config.AltHoldMaxAccel) + config.LinearDrag * verticalSpeed;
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
