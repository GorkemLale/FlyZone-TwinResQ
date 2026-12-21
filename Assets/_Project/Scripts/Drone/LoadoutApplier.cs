using FlyZone.Core;
using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Applies the Hangar's loadout to a runtime copy of the DroneConfig. The asset itself is never changed, so
    /// clearing the loadout flies the base values again.
    /// </summary>
    public static class LoadoutApplier
    {
        /// <summary>A copy with the loadout's mass, thrust and arm length, or the base config when there is no loadout.</summary>
        public static DroneConfig Apply(DroneConfig baseConfig, DroneLoadout loadout)
        {
            if (baseConfig == null || loadout == null) return baseConfig;
            var copy = Object.Instantiate(baseConfig);
            copy.name = baseConfig.name + " (hangar build)";
            copy.hideFlags = HideFlags.DontSave;
            copy.TotalMass = loadout.TotalMassKg;
            copy.MotorMaxThrust = loadout.MotorMaxThrustN;
            copy.ArmLength = loadout.ArmLengthM;
            copy.ClampValues();
            return copy;
        }
    }
}
