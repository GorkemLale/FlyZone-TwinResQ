using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;

namespace FlyZone.Hangar.Bench
{
    /// <summary>A value no source gives, estimated so that the build can fly in the game. Never written to the catalog.</summary>
    public readonly struct Estimate
    {
        public readonly Part Part;
        /// <summary>True for a motor's thrust, false for a part's mass.</summary>
        public readonly bool Thrust;
        /// <summary>Grams (of thrust, or of one piece).</summary>
        public readonly double Grams;

        public Estimate(Part part, bool thrust, double grams) => (Part, Thrust, Grams) = (part, thrust, grams);
    }

    /// <summary>Turns a finished build into the numbers the flight model needs, or says why it cannot fly.</summary>
    public static class LoadoutFromBuild
    {
        const int Motors = 4;
        // The rules engine's own limit for known numbers: below this it calls the build an error.
        const double LeastThrustToWeight = 1.5;

        /// <summary>The unknown values the flight needs, estimated from the other parts of the same kind (#139).</summary>
        public static Estimate[] Estimates(DroneBuild build)
        {
            var estimates = new List<Estimate>();
            foreach (var slot in build.Slots.Keys)
            {
                var part = build.Part(slot);
                if (part == null || part.MassG != null) continue;
                // The middle of the others; a 4-in-1 ESC is no measure for a single one.
                var known = build.Choices(slot).Where(p => p.MassG != null && p.Channels == part.Channels).Select(p => p.MassG.Value);
                if (Median(known) is double mass) estimates.Add(new Estimate(part, false, mass));
            }
            var motor = build.Part("motor");
            if (motor != null && motor.MaxThrustG == null)
            {
                // Bigger motors push harder: thrust per gram of motor, times this motor's mass.
                var perGram = Median(build.Choices("motor").Where(m => m.MaxThrustG != null && m.MassG > 0).Select(m => m.MaxThrustG.Value / m.MassG.Value));
                double? mass = motor.MassG ?? estimates.Where(e => e.Part == motor).Select(e => (double?)e.Grams).FirstOrDefault();
                if (perGram * mass is double thrust) estimates.Add(new Estimate(motor, true, thrust));
            }
            return estimates.ToArray();
        }

        static double? Median(IEnumerable<double> values)
        {
            var sorted = values.OrderBy(v => v).ToArray();
            int n = sorted.Length;
            return n == 0 ? (double?)null : (sorted[(n - 1) / 2] + sorted[n / 2]) / 2;
        }

        /// <summary>The loadout, or null with a reason a learner can act on.</summary>
        public static (DroneLoadout loadout, string reason) Create(DroneBuild build)
        {
            if (build.HasErrors)
                return (null, "Fix the errors first.");
            var estimates = Estimates(build);
            var motor = build.Part("motor");
            var frame = build.Part("frame");
            double? weightG = build.Metrics.AllUpWeightG ?? Weight(build, estimates);
            if (weightG == null)
                return (null, "Some part masses are unknown, so the weight is unknown.");
            double? thrustG = motor?.MaxThrustG ?? estimates.Where(e => e.Thrust).Select(e => (double?)e.Grams).FirstOrDefault();
            if (thrustG == null)
                return (null, "The motor's thrust is unknown.");
            if (frame == null || !frame.Specs.TryGetValue("wheelbaseMm", out var wheelbase) || !(wheelbase is double mm))
                return (null, "The frame's size is unknown.");
            if (estimates.Length > 0 && thrustG * Motors < weightG * LeastThrustToWeight)
                return (null, "Too heavy for these motors, as far as we can estimate. Choose a lighter battery or stronger motors.");

            // Catalog thrust is in gram-force; convert with the flight model's g so hover throttle matches the panel.
            float thrustN = (float)(thrustG.Value / 1000 * DroneLoadout.Gravity);
            // The pre-flight check shows the battery; unknown values stay null.
            var battery = build.Part("battery");
            return (new DroneLoadout((float)(weightG.Value / 1000), thrustN, (float)(mm / 2000),
                build.Slots.ToDictionary(p => p.Key, p => p.Value),
                battery?.Cells is double cells ? (int)System.Math.Round(cells) : (int?)null,
                battery?.CapacityMah is double mah ? (float)mah : (float?)null, build.PropsOut), null);
        }

        // As the rules engine adds it up, with the estimates in the gaps.
        static double? Weight(DroneBuild build, Estimate[] estimates)
        {
            double? sum = 0;
            foreach (var slot in build.Slots.Keys)
            {
                var part = build.Part(slot);
                if (part == null) continue;
                double? pieces = slot == "esc" ? Motors / part.Channels : slot == "motor" || slot == "propeller" ? Motors : 1;
                sum += (part.MassG ?? estimates.Where(e => !e.Thrust && e.Part == part).Select(e => (double?)e.Grams).FirstOrDefault()) * pieces;
            }
            return sum;
        }
    }
}
