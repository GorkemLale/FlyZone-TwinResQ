using UnityEngine;

namespace FlyZone.Drone
{
    // PX4 quad-X viewed from above, Unity +Z forward, +X right, +Y up.
    // 0 front-right CCW, 1 rear-left CCW, 2 front-left CW, 3 rear-right CW.
    // Positive Unity yaw turns +Z toward +X (CW). Faster CW rotors react
    // against the body, producing negative yaw (CCW).
    public static class QuadForceModel
    {
        public const int FrontRightCcw = 0;
        public const int RearLeftCcw = 1;
        public const int FrontLeftCw = 2;
        public const int RearRightCw = 3;

        /// <summary>Body-frame motor force (N) and torque about the center of mass (N*m).</summary>
        public static (Vector3 force, Vector3 torque) Evaluate(Vector4 thrustN, DroneConfig config)
        {
            float fr = thrustN[FrontRightCcw];
            float rl = thrustN[RearLeftCcw];
            float fl = thrustN[FrontLeftCw];
            float rr = thrustN[RearRightCw];
            float ccw = fr + rl;
            float cw = fl + rr;

            // Each r x (0,T,0) contributes (-z*T, 0, x*T) at its arm tip.
            float offset = config.ArmLength / Mathf.Sqrt(2f);
            var torque = new Vector3(
                offset * ((rl + rr) - (fl + fr)),
                config.YawTorqueCoefficient * (ccw - cw),
                offset * ((fr + rr) - (fl + rl)));
            return (Vector3.up * (ccw + cw), torque);
        }

        // Approximate the airframe as four equal point masses at the motor shafts.
        // Each is radius r from Y and r/sqrt(2) from X and Z. Units are kg*m^2.
        public static Vector3 InertiaTensor(DroneConfig config)
        {
            float yaw = config.TotalMass * config.ArmLength * config.ArmLength;
            return new Vector3(yaw / 2f, yaw, yaw / 2f);
        }
    }
}
