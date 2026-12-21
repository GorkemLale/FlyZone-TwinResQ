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
        private readonly Pid rollRate = new Pid();
        private readonly Pid pitchRate = new Pid();
        private readonly Pid yawRate = new Pid();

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
                return MixRates(throttle, Mathf.Clamp(roll, -1f, 1f) * config.MaxRollRate,
                    Mathf.Clamp(pitch, -1f, 1f) * config.MaxPitchRate, yaw, bodyRateRad, dt, config);
            }

            // World up in body space removes heading and avoids Euler wrap at level.
            Vector3 up = Quaternion.Inverse(attitude) * Vector3.up;
            float bank = Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg;
            float elevation = Mathf.Atan2(-up.z, Mathf.Sqrt(up.x * up.x + up.y * up.y)) * Mathf.Rad2Deg;
            float targetRoll = rollAngle.Step(Mathf.Clamp(roll, -1f, 1f) * config.MaxTiltAngle,
                bank, dt, config.AttitudeRollPid, config.MaxRollRate);
            float targetPitch = pitchAngle.Step(Mathf.Clamp(pitch, -1f, 1f) * config.MaxTiltAngle,
                elevation, dt, config.AttitudePitchPid, config.MaxPitchRate);
            return MixRates(throttle, targetRoll, targetPitch, yaw, bodyRateRad, dt, config);
        }

        private Vector4 MixRates(float throttle, float targetRoll, float targetPitch, float yaw, Vector3 bodyRateRad,
            float dt, DroneConfig config)
        {
            float targetYaw = Mathf.Clamp(yaw, -1f, 1f) * config.MaxYawRate;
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
            rollRate.Reset();
            pitchRate.Reset();
            yawRate.Reset();
        }
    }
}
