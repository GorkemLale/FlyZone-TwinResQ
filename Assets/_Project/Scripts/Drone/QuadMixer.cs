using UnityEngine;

namespace FlyZone.Drone
{
    public static class QuadMixer
    {
        // Unity body axes: +Z roll lifts right, +X pitch lifts rear, +Y yaw boosts CCW.
        public static Vector4 Mix(float throttle, float roll, float pitch, float yaw)
        {
            // Each diagonal has opposite tilt offsets around its own collective.
            // Scale both together only if tilt alone spans more than the motor range.
            float ccw = roll - pitch;
            float cw = roll + pitch;
            float scale = Mathf.Max(1f, 2f * Mathf.Max(Mathf.Abs(ccw), Mathf.Abs(cw)));
            ccw /= scale;
            cw /= scale;

            // A collective shift can fit both pairs iff their centers are separated
            // by at most 1 minus both half-spans. Keep as much yaw as that allows.
            float a = Mathf.Abs(ccw);
            float b = Mathf.Abs(cw);
            float yawLimit = (1f - a - b) / 2f;
            yaw = Mathf.Clamp(yaw, -yawLimit, yawLimit);
            float low = Mathf.Max(a - yaw, b + yaw);
            float high = 1f - Mathf.Max(a + yaw, b - yaw);
            float collective = Mathf.Clamp(throttle, low, high);

            var motors = Vector4.zero;
            motors[QuadForceModel.FrontRightCcw] = Mathf.Clamp01(collective + yaw + ccw);
            motors[QuadForceModel.RearLeftCcw] = Mathf.Clamp01(collective + yaw - ccw);
            motors[QuadForceModel.FrontLeftCw] = Mathf.Clamp01(collective - yaw - cw);
            motors[QuadForceModel.RearRightCw] = Mathf.Clamp01(collective - yaw + cw);
            return motors;
        }
    }
}
