using UnityEngine;

namespace FlyZone.Drone
{
    public static class MotorModel
    {
        /// <summary>Advance thrust (N) for a held command expressed as a fraction of maximum thrust.</summary>
        public static float Step(float thrustN, float command, float deltaTimeS, DroneConfig config)
        {
            float max = config.MotorMaxThrust;
            float target = Mathf.Clamp01(command) * max;
            // Exact first-order solution remains stable even when the timestep exceeds tau.
            float response = 1f - Mathf.Exp(-deltaTimeS / config.MotorTimeConstant);
            return Mathf.Clamp(Mathf.Lerp(thrustN, target, response), 0f, max);
        }
    }
}
