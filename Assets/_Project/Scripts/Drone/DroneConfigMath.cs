namespace FlyZone.Drone
{
    /// <summary>
    /// Pure static calculations for derived quadcopter configuration metrics.
    /// </summary>
    public static class DroneConfigMath
    {
        /// <summary>Standard gravitational acceleration (m/s^2).</summary>
        public const float StandardGravityMps2 = 9.81f;

        /// <summary>Number of motors on the reference quadcopter.</summary>
        public const int QuadcopterMotorCount = 4;

        /// <summary>
        /// Total aircraft weight m * g (N). Returns 0 if either input is non-positive or NaN.
        /// </summary>
        public static float Weight(float totalMassKg, float gravityMps2 = StandardGravityMps2)
        {
            if (IsInvalidPositive(totalMassKg) || IsInvalidPositive(gravityMps2))
            {
                return 0f;
            }

            return totalMassKg * gravityMps2;
        }

        /// <summary>
        /// Combined maximum static thrust across all motors (N). Returns 0 if either input is non-positive or NaN.
        /// </summary>
        public static float TotalMaxThrust(float motorMaxThrustN, int motorCount = QuadcopterMotorCount)
        {
            if (IsInvalidPositive(motorMaxThrustN) || motorCount <= 0)
            {
                return 0f;
            }

            return motorMaxThrustN * motorCount;
        }

        /// <summary>
        /// Hover throttle fraction m * g / (N * T_max). May exceed 1 if the aircraft cannot hover.
        /// Returns 0 if any input is non-positive or NaN.
        /// </summary>
        public static float HoverThrottle(
            float totalMassKg,
            float motorMaxThrustN,
            int motorCount = QuadcopterMotorCount,
            float gravityMps2 = StandardGravityMps2)
        {
            float weight = Weight(totalMassKg, gravityMps2);
            float totalThrust = TotalMaxThrust(motorMaxThrustN, motorCount);
            if (weight <= 0f || totalThrust <= 0f)
            {
                return 0f;
            }

            return weight / totalThrust;
        }

        /// <summary>
        /// Static thrust-to-weight ratio (N * T_max) / (m * g) (dimensionless).
        /// Returns 0 if any input is non-positive or NaN.
        /// </summary>
        public static float ThrustToWeight(
            float totalMassKg,
            float motorMaxThrustN,
            int motorCount = QuadcopterMotorCount,
            float gravityMps2 = StandardGravityMps2)
        {
            float weight = Weight(totalMassKg, gravityMps2);
            float totalThrust = TotalMaxThrust(motorMaxThrustN, motorCount);
            if (weight <= 0f || totalThrust <= 0f)
            {
                return 0f;
            }

            return totalThrust / weight;
        }

        private static bool IsInvalidPositive(float value)
        {
            return !float.IsFinite(value) || value <= 0f;
        }
    }
}
