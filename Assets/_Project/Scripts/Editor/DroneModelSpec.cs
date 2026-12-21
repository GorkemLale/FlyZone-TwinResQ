using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Real-world dimensions (metres) for the code-built ZD550-class model. Visual only: physics reads DroneConfig.
    /// Sourced values cite where they come from; the rest are visual approximations marked TODO(human), to be
    /// replaced by team CAD (docs/hardware/CAD.md). Unity axes: +z forward, +x right, +y up; origin at the frame centre.
    /// </summary>
    internal static class DroneModelSpec
    {
        // Frame: Readytosky ZD550, 550 mm wheelbase (catalog readytosky-zd550), 260 mm landing gear
        // (https://partsbaba.com/products/zd550-carbon-fiber-foldable-quadcopter-frame-kit).
        public const float WheelbaseM = 0.55f;
        public const float MotorRadiusM = WheelbaseM * 0.5f;
        public const float LandingGearHeightM = 0.26f;

        // TODO(human): verify against the ZD550 manual or a measurement; these are visual approximations.
        public static readonly Vector2 CenterPlateSize = new Vector2(0.17f, 0.19f);
        public const float PlateThicknessM = 0.002f;
        public const float PlateHalfGapM = 0.018f;
        public const float ArmTubeDiameterM = 0.016f;
        public const float ArmStartRadiusM = 0.06f;
        public const float HingeRadiusM = 0.09f;

        /// <summary>Lowest point of the skids below the frame centre: total landing-gear height minus the stack above.</summary>
        public const float SkidBottomBelowCenterM = 0.222f;

        // Motor: T-Motor MN3508 KV380, Φ41.8 × 26.5 mm (https://store.tmotor.com/goods-354-MN3508.html).
        public const float MotorDiameterM = 0.0418f;
        public const float MotorHeightM = 0.0265f;
        public const float MotorMountTopM = 0.012f;

        // Propeller: T-Motor P14x4.8 CF, 14 in two-blade (catalog tmotor-p14x4-8-cf).
        public const float PropDiameterIn = 14f;
        public const float PropDiameterM = PropDiameterIn * 0.0254f;
        public const float PropHeightM = MotorMountTopM + MotorHeightM + 0.006f;
        public const float PropHubDiameterM = 0.03f; // TODO(human): visual approximation

        // Battery: Tattu Plus 10000 mAh 6S 25C, 186 × 70 × 63 mm (https://www.getfpv.com/discontinued/tattu-plus-10000mah-22-2v-25c-6s-lipo-smart-battery-pack.html).
        public static readonly Vector3 BatterySize = new Vector3(0.070f, 0.063f, 0.186f);

        // Flight controller: Holybro Pixhawk 6C, 84.8 × 44 × 12.4 mm (https://docs.px4.io/main/en/flight_controller/pixhawk6c.html).
        public static readonly Vector3 FlightControllerSize = new Vector3(0.044f, 0.0124f, 0.0848f);

        // ESC: T-Motor Air 40A. TODO(human): size not found in a datasheet; visual approximation.
        public static readonly Vector3 EscSize = new Vector3(0.022f, 0.008f, 0.05f);
        public const float EscRadiusM = 0.14f;

        /// <summary>PX4 quad-X motor order used by QuadForceModel: 0 FR, 1 RL, 2 FL, 3 RR.</summary>
        public static readonly string[] MotorNames = { "FR", "RL", "FL", "RR" };

        /// <summary>Motor position on the frame for index i, at the arm plane (y = 0).</summary>
        public static Vector3 MotorPosition(int index, float radius)
        {
            float o = radius / Mathf.Sqrt(2f);
            switch (index)
            {
                case 0: return new Vector3(o, 0f, o);
                case 1: return new Vector3(-o, 0f, -o);
                case 2: return new Vector3(-o, 0f, o);
                default: return new Vector3(o, 0f, -o);
            }
        }

        /// <summary>Mount points for parts that are not on the reference build yet (assembly bench, #54).</summary>
        public static readonly (string Name, Vector3 Position)[] Sockets =
        {
            ("Socket_GNSS", new Vector3(0f, 0.11f, -0.07f)),
            ("Socket_CompanionComputer", new Vector3(0f, 0.022f, -0.065f)),
            ("Socket_GimbalCamera", new Vector3(0f, -0.03f, 0.13f)),
            ("Socket_LiDAR", new Vector3(0f, 0.03f, 0.095f)),
            ("Socket_Receiver", new Vector3(0.055f, 0.022f, -0.02f)),
            ("Socket_FpvCamera", new Vector3(0f, 0.0f, 0.1f)),
        };
    }
}
