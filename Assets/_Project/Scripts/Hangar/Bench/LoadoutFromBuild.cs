using System.Linq;
using FlyZone.Core;

namespace FlyZone.Hangar.Bench
{
    /// <summary>Turns a finished build into the numbers the flight model needs, or says why it cannot fly.</summary>
    public static class LoadoutFromBuild
    {
        /// <summary>The loadout, or null with a reason a learner can act on.</summary>
        public static (DroneLoadout loadout, string reason) Create(DroneBuild build)
        {
            if (build.HasErrors)
                return (null, "Fix the errors first.");
            var weightG = build.Metrics.AllUpWeightG;
            var motor = build.Part("motor");
            var frame = build.Part("frame");
            if (weightG == null)
                return (null, "Some part masses are unknown, so the weight is unknown.");
            if (motor?.MaxThrustG == null)
                return (null, "The motor's thrust is unknown.");
            if (frame == null || !frame.Specs.TryGetValue("wheelbaseMm", out var wheelbase) || !(wheelbase is double mm))
                return (null, "The frame's size is unknown.");

            // Catalog thrust is in gram-force; convert with the flight model's g so hover throttle matches the panel.
            float thrustN = (float)(motor.MaxThrustG.Value / 1000 * DroneLoadout.Gravity);
            // The pre-flight check shows the battery; unknown values stay null.
            var battery = build.Part("battery");
            return (new DroneLoadout((float)(weightG.Value / 1000), thrustN, (float)(mm / 2000),
                build.Slots.ToDictionary(p => p.Key, p => p.Value),
                battery?.Cells is double cells ? (int)System.Math.Round(cells) : (int?)null,
                battery?.CapacityMah is double mah ? (float)mah : (float?)null), null);
        }
    }
}
