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

            // Staying level comes first: the collective moves just enough for both pairs to tilt.
            float a = Mathf.Abs(ccw);
            float b = Mathf.Abs(cw);
            float tilt = Mathf.Max(a, b);
            float collective = Mathf.Clamp(throttle, tilt, 1f - tilt);
            // Yaw only moves thrust from one pair to the other, as far as the motors have room. It never moves the
            // collective: otherwise turning would lift a light drone and drop a heavy one (#137).
            yaw = Mathf.Clamp(yaw, Mathf.Max(a - collective, collective + b - 1f), Mathf.Min(1f - collective - a, collective - b));

            var motors = Vector4.zero;
            motors[QuadForceModel.FrontRightCcw] = Mathf.Clamp01(collective + yaw + ccw);
            motors[QuadForceModel.RearLeftCcw] = Mathf.Clamp01(collective + yaw - ccw);
            motors[QuadForceModel.FrontLeftCw] = Mathf.Clamp01(collective - yaw - cw);
            motors[QuadForceModel.RearRightCw] = Mathf.Clamp01(collective - yaw + cw);
            return motors;
        }
    }
}
