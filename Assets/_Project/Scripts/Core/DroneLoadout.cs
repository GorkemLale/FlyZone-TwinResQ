using System;
using System.Collections.Generic;

namespace FlyZone.Core
{
    /// <summary>
    /// What the Hangar hands to the flight: the numbers that change how the drone flies, plus the build it came
    /// from so the Hangar can show it again on return. Core owns it, so Hangar and Drone never reference each other.
    /// </summary>
    public sealed class DroneLoadout
    {
        // Same g as DroneConfigMath, so the hover throttle in flight equals the one the bench panel shows.
        public const float Gravity = 9.81f;

        public float TotalMassKg { get; }
        public float MotorMaxThrustN { get; }
        public float ArmLengthM { get; }
        public IReadOnlyDictionary<string, string> Build { get; }

        /// <summary>The battery's cell count in series (the "S" in 6S), or null when unknown.</summary>
        public int? BatteryCells { get; }

        /// <summary>The battery's capacity in mAh, or null when unknown.</summary>
        public float? BatteryCapacityMah { get; }

        /// <summary>
        /// True when the propellers went on "props out" (every motor turning the other way from PX4's quad X). The flight
        /// controller's yaw mix is set to match, so it flies the same; only the turning directions differ.
        /// </summary>
        public bool PropsOut { get; }

        public DroneLoadout(float totalMassKg, float motorMaxThrustN, float armLengthM,
            IReadOnlyDictionary<string, string> build, int? batteryCells = null, float? batteryCapacityMah = null,
            bool propsOut = false)
        {
            if (!(totalMassKg > 0)) throw new ArgumentOutOfRangeException(nameof(totalMassKg));
            if (!(motorMaxThrustN > 0)) throw new ArgumentOutOfRangeException(nameof(motorMaxThrustN));
            if (!(armLengthM > 0)) throw new ArgumentOutOfRangeException(nameof(armLengthM));
            TotalMassKg = totalMassKg;
            MotorMaxThrustN = motorMaxThrustN;
            ArmLengthM = armLengthM;
            Build = new Dictionary<string, string>(build ?? new Dictionary<string, string>());
            BatteryCells = batteryCells > 0 ? batteryCells : null;
            BatteryCapacityMah = batteryCapacityMah > 0 ? batteryCapacityMah : null;
            PropsOut = propsOut;
        }

        /// <summary>The same loadout with the propellers' turning pattern given.</summary>
        public DroneLoadout WithPropsOut(bool propsOut) =>
            propsOut == PropsOut ? this : new DroneLoadout(TotalMassKg, MotorMaxThrustN, ArmLengthM, Build, BatteryCells, BatteryCapacityMah, propsOut);

        /// <summary>Throttle fraction needed to hover with four motors: m·g / (4·T).</summary>
        public float HoverThrottle => TotalMassKg * Gravity / (4 * MotorMaxThrustN);
    }

    /// <summary>The loadout chosen in the Hangar for the next flight. Null means "fly the default DroneConfig".</summary>
    public static class LoadoutSession
    {
        public static DroneLoadout Current { get; private set; }

        public static void Set(DroneLoadout loadout) => Current = loadout;

        public static void Clear() => Current = null;
    }
}
