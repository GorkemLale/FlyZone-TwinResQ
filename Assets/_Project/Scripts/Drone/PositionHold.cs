using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// The hover assist's hold on the place, plain C#. With the roll and pitch sticks centred the drone brakes, takes the
    /// place where it came to rest and keeps it, leaning into the wind as far as it needs to. It works along the world's
    /// axes, so the drone may turn while it holds.
    /// </summary>
    public sealed class PositionHold
    {
        // World x and z in both. The push is the lasting acceleration that a steady wind asks for.
        private Vector2? target;
        private Vector2 push;
        private float brakingFor;

        /// <summary>The place being held (world x and z, m), or null while the drone flies or brakes.</summary>
        public Vector2? Target => target;

        /// <summary>The pilot leans the drone: the place is given up. What was learned about the wind stays.</summary>
        public void Release()
        {
            target = null;
            brakingFor = 0f;
        }

        public void Reset()
        {
            Release();
            push = Vector2.zero;
        }

        /// <returns>Roll and pitch for <see cref="AngleModeController"/>, in [-1, 1].</returns>
        public (float roll, float pitch) Step(Vector3 position, Vector3 velocity, Quaternion attitude, float dt, DroneConfig config)
        {
            Vector3 nose = attitude * Vector3.forward;
            var ahead = new Vector2(nose.x, nose.z).normalized;
            if (!(dt > 0f) || !(config.MaxTiltAngle > 0f) || ahead == Vector2.zero) return (0f, 0f);

            var place = new Vector2(position.x, position.z);
            var speed = new Vector2(velocity.x, velocity.z);
            PidGains gains = config.PosHoldSpeedPid;
            if (target == null)
            {
                // Slow is not enough: after a tap on an arrow the drone is slow but still leaning, and a place taken then would
                // pull it back. The time limit is for a wind that never lets it get slow.
                bool calm = speed.magnitude < DroneConfig.PosHoldTakeSpeedMps
                            && (attitude * Vector3.up).y > Mathf.Cos(DroneConfig.PosHoldTakeTiltDeg * Mathf.Deg2Rad);
                brakingFor += dt;
                if (calm || brakingFor > DroneConfig.PosHoldBrakeSeconds) target = place + speed / Mathf.Max(1f, gains.kp);
            }

            var wanted = target == null
                ? Vector2.zero
                : Vector2.ClampMagnitude((target.Value - place) * config.PosHoldPositionGain, config.PosHoldMaxSpeed);
            var error = wanted - speed;
            float g = DroneConfigMath.StandardGravityMps2;
            float limit = g * Mathf.Tan(Mathf.Min(config.PosHoldMaxTilt, config.MaxTiltAngle) * Mathf.Deg2Rad);
            var accel = error * gains.kp + push;
            // Learn the wind only while holding still: a long brake is not a wind.
            if (target != null && accel.magnitude < limit)
                push = Vector2.ClampMagnitude(push + error * (gains.ki * dt), gains.maxIntegral);
            accel = Vector2.ClampMagnitude(accel, limit);

            float forward = Vector2.Dot(accel, ahead), right = accel.x * ahead.y - accel.y * ahead.x;
            return (-Lean(right), Lean(forward));

            // The tilt that gives this acceleration while the height is kept, as a share of the stick's full tilt.
            float Lean(float a) => Mathf.Clamp(Mathf.Atan(a / g) * Mathf.Rad2Deg / config.MaxTiltAngle, -1f, 1f);
        }
    }
}
