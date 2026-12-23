using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>How the roll and pitch sticks are read.</summary>
    public enum FlightMode
    {
        /// <summary>Self-level: the sticks set a tilt angle and centred sticks level the drone.</summary>
        Angle,
        /// <summary>Rate: the sticks set a rotation rate and centred sticks hold the current tilt.</summary>
        Acro,
    }

    /// <summary>Cascaded attitude → rate controller for angle mode; in acro mode the sticks feed the rate loop directly.</summary>
    public sealed class AngleModeController
    {
        private readonly Pid rollAngle = new Pid();
        private readonly Pid pitchAngle = new Pid();
        private readonly Pid yawAngle = new Pid();
        private readonly Pid rollRate = new Pid();
        private readonly Pid pitchRate = new Pid();
        private readonly Pid yawRate = new Pid();
        private float? heading;

        // Positive sticks follow Unity body rotations: roll +Z, pitch +X, yaw +Y.
        // Rigidbody rates arrive in body rad/s. Config PID units are degrees and deg/s.
        public Vector4 Step(float throttle, float roll, float pitch, float yaw,
            Quaternion attitude, Vector3 bodyRateRad, float dt, DroneConfig config, FlightMode mode = FlightMode.Angle)
        {
            if (mode == FlightMode.Acro)
            {
                // The angle loops sit idle; clear them so angle mode starts fresh when it comes back.
                rollAngle.Reset();
                pitchAngle.Reset();
                heading = null;
                return MixRates(throttle, Mathf.Clamp(roll, -1f, 1f) * config.MaxRollRate,
                    Mathf.Clamp(pitch, -1f, 1f) * config.MaxPitchRate, YawStickRate(yaw, config), bodyRateRad, dt, config);
            }

            // World up in body space removes heading and avoids Euler wrap at level.
            Vector3 up = Quaternion.Inverse(attitude) * Vector3.up;
            float bank = Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg;
            float elevation = Mathf.Atan2(-up.z, Mathf.Sqrt(up.x * up.x + up.y * up.y)) * Mathf.Rad2Deg;
            float targetRoll = rollAngle.Step(Mathf.Clamp(roll, -1f, 1f) * config.MaxTiltAngle,
                bank, dt, config.AttitudeRollPid, config.MaxRollRate);
            float targetPitch = pitchAngle.Step(Mathf.Clamp(pitch, -1f, 1f) * config.MaxTiltAngle,
                elevation, dt, config.AttitudePitchPid, config.MaxPitchRate);
            return MixRates(throttle, targetRoll, targetPitch, TargetYawRate(yaw, attitude, bodyRateRad.y * Mathf.Rad2Deg, dt, config),
                bodyRateRad, dt, config);
        }

        static float YawStickRate(float yaw, DroneConfig config) => Mathf.Clamp(yaw, -1f, 1f) * config.MaxYawRate;

        // A centred yaw stick keeps the heading. Holding only the turn rate at zero is not enough: each time the tilt goes
        // from one side to another the nose ends up a few degrees round, and a square flown without yaw comes back turned.
        float TargetYawRate(float yaw, Quaternion attitude, float yawRateDeg, float dt, DroneConfig config)
        {
            if (yaw != 0f)
            {
                heading = null;
                return YawStickRate(yaw, config);
            }

            Vector3 nose = attitude * Vector3.forward;
            float now = Mathf.Atan2(nose.x, nose.z) * Mathf.Rad2Deg;
            // Let a turn run out first, and do not swing back after a knock.
            if (heading == null && Mathf.Abs(yawRateDeg) > DroneConfig.HeadingHoldMaxRateDegPerSec) return 0f;
            if (heading == null || Mathf.Abs(Mathf.DeltaAngle(now, heading.Value)) > DroneConfig.HeadingHoldMaxErrorDeg)
            {
                heading = now;
                yawAngle.Reset();
            }
            return yawAngle.Step(Mathf.DeltaAngle(now, heading.Value), 0f, dt, config.AttitudeYawPid, config.MaxYawRate);
        }

        private Vector4 MixRates(float throttle, float targetRoll, float targetPitch, float targetYaw, Vector3 bodyRateRad,
            float dt, DroneConfig config)
        {
            Vector3 rate = bodyRateRad * Mathf.Rad2Deg;
            // The gains were tuned on one airframe; scale their output to this one's turning authority (#102).
            float tilt = config.RollPitchRateGainScale, turn = config.YawRateGainScale;
            return QuadMixer.Mix(throttle,
                rollRate.Step(targetRoll, rate.z, dt, config.RateRollPid, 1f) * tilt,
                pitchRate.Step(targetPitch, rate.x, dt, config.RatePitchPid, 1f) * tilt,
                yawRate.Step(targetYaw, rate.y, dt, config.RateYawPid, 1f) * turn);
        }

        public void Reset()
        {
            rollAngle.Reset();
            pitchAngle.Reset();
            yawAngle.Reset();
            heading = null;
            rollRate.Reset();
            pitchRate.Reset();
            yawRate.Reset();
        }
    }
}
