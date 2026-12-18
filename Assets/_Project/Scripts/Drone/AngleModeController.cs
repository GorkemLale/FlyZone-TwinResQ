using UnityEngine;

namespace FlyZone.Drone
{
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
            Quaternion attitude, Vector3 bodyRateRad, float dt, DroneConfig config)
        {
            // World up in body space removes heading and avoids Euler wrap at level.
            Vector3 up = Quaternion.Inverse(attitude) * Vector3.up;
            float bank = Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg;
            float elevation = Mathf.Atan2(-up.z, Mathf.Sqrt(up.x * up.x + up.y * up.y)) * Mathf.Rad2Deg;
            float targetRoll = rollAngle.Step(Mathf.Clamp(roll, -1f, 1f) * config.MaxTiltAngle,
                bank, dt, config.AttitudeRollPid, config.MaxRollRate);
            float targetPitch = pitchAngle.Step(Mathf.Clamp(pitch, -1f, 1f) * config.MaxTiltAngle,
                elevation, dt, config.AttitudePitchPid, config.MaxPitchRate);
            float targetYaw = Mathf.Clamp(yaw, -1f, 1f) * config.MaxYawRate;

            Vector3 rate = bodyRateRad * Mathf.Rad2Deg;
            return QuadMixer.Mix(throttle,
                rollRate.Step(targetRoll, rate.z, dt, config.RateRollPid, 1f),
                pitchRate.Step(targetPitch, rate.x, dt, config.RatePitchPid, 1f),
                yawRate.Step(targetYaw, rate.y, dt, config.RateYawPid, 1f));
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
