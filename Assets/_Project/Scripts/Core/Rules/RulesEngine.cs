using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static System.FormattableString;

namespace FlyZone.Core.Rules
{
    public sealed class Finding
    {
        public string RuleId, Severity, Message;
        public string[] Slots, PartIds;
        /// <summary>The English message as a format string, and its arguments: the UI translates the template
        /// and formats the numbers for the player's language. Message is the template filled in English.</summary>
        public string Template;
        public object[] Args;

        internal Finding(string id, string severity, string template, object[] args, params Part[] parts)
        {
            RuleId = id;
            Severity = severity;
            Template = template;
            Args = args;
            Message = string.Format(CultureInfo.InvariantCulture, template, args);
            Slots = parts.Select(p => p.Slot).ToArray();
            PartIds = parts.Select(p => p.Id).ToArray();
        }

        internal static object[] A(params object[] args) => args;
    }

    public sealed class Metrics
    {
        public double? AllUpWeightG, TotalMaxThrustG, ThrustToWeight, HoverThrottle, FlightTimeMin, PayloadPowerW;
    }

    public static class RulesEngine
    {
        private const int Motors = 4;
        private const double EscMargin = 0.2, UsableCapacity = 0.8;
        private const double ThrustError = 1.5, ThrustWarning = 2;
        private static readonly string[] Required = { "frame", "motor", "esc", "propeller", "battery", "flightController" };
        private static readonly string[] Mission = { "companionComputer", "gnss", "gimbalCamera", "lidar" };
        private static readonly string[] Slots = Required.Concat(new[] { "camera", "receiver" }).Concat(Mission).ToArray();

        public static (Finding[] Findings, Metrics Metrics) Evaluate(
            IReadOnlyDictionary<string, string> build, Catalog catalog)
        {
            var findings = new List<Finding>();
            var parts = new List<Part>();
            foreach (var slot in Slots)
            {
                build.TryGetValue(slot, out var id);
                var part = catalog.Parts.FirstOrDefault(p => p.Slot == slot && p.Id == id);
                if (part != null) parts.Add(part);
                else if (Required.Contains(slot))
                {
                    var label = slot == "flightController" ? "flight controller" : slot == "esc" ? "ESC" : slot;
                    // One template per slot, so each translates whole.
                    findings.Add(new Finding("missing-slot", "error", $"Choose a part for the {label} slot.", Finding.A())
                        { Slots = new[] { slot } });
                }
            }

            var motor = parts.Find(p => p.Slot == "motor");
            var battery = parts.Find(p => p.Slot == "battery");
            var esc = parts.Find(p => p.Slot == "esc");
            var prop = parts.Find(p => p.Slot == "propeller");
            var frame = parts.Find(p => p.Slot == "frame");
            var controller = parts.Find(p => p.Slot == "flightController");
            if (battery != null && motor != null) CheckCells(findings, battery, motor);
            if (battery != null && esc != null) CheckCells(findings, battery, esc);
            if (esc != null && motor != null) CheckCurrent(findings, esc, motor);
            if (prop != null && frame != null) CheckDiameter(findings, prop, frame);
            if (controller != null && esc != null) CheckProtocols(findings, controller, esc);

            var metrics = new Metrics();
            double? weight = parts.Count == 0 ? (double?)null : 0;
            foreach (var part in parts)
            {
                if (part.MassG == null)
                    findings.Add(new Finding("unknown-mass", "info",
                        "We need the mass of the {0} to calculate total weight.", Finding.A(part.Name), part));
                var quantity = part.Slot == "esc" ? Motors / part.Channels :
                    part.Slot == "motor" || part.Slot == "propeller" ? Motors : 1;
                weight += part.MassG * quantity;
            }
            metrics.AllUpWeightG = weight;
            if (motor != null && motor.MaxThrustG == null)
                findings.Add(new Finding("unknown-thrust", "info",
                    "We need the maximum thrust of the {0} to estimate hover throttle.", Finding.A(motor.Name), motor));
            var thrust = motor?.MaxThrustG * Motors;
            metrics.TotalMaxThrustG = thrust;
            if (weight.GetValueOrDefault() != 0) metrics.ThrustToWeight = thrust / weight;
            if (thrust.GetValueOrDefault() != 0) metrics.HoverThrottle = weight / thrust;
            if (metrics.ThrustToWeight < ThrustWarning)
            {
                var ratio = metrics.ThrustToWeight.Value;
                findings.Add(new Finding("thrust-to-weight", ratio < ThrustError ? "error" : "warning",
                    "With the {0}, thrust is {1:F2} times the build’s weight. Aim for at least {2} times its weight.",
                    Finding.A(motor.Name, DisplayRatio(ratio), ThrustWarning), parts.ToArray()));
            }

            EstimateFlightTime(findings, metrics, parts, motor, battery);
            // OrderBy is stable, preserving check and slot order within each severity.
            return (findings.OrderBy(f => f.Severity == "error" ? 0 : f.Severity == "warning" ? 1 : 2).ToArray(), metrics);
        }

        // JS toFixed rounds the actual binary value. Mono's F2 can round
        // 1.005 to 1.01 first. For ratios in [0.005, 2), scaling by 2^60
        // makes every double integral before conversion to decimal.
        private static decimal DisplayRatio(double ratio)
        {
            if (ratio < 0.005) return 0;
            const long scale = 1L << 60;
            var exactUnits = (long)(ratio * scale);
            return Math.Round((decimal)exactUnits / scale, 2, MidpointRounding.AwayFromZero);
        }

        private static void EstimateFlightTime(List<Finding> findings, Metrics metrics, List<Part> parts,
            Part motor, Part battery)
        {
            var capacity = battery?.CapacityMah;
            var current = motor?.HoverCurrentA;
            if (battery != null && capacity == null)
                findings.Add(new Finding("battery-capacity", "info",
                    "We need the capacity of the {0} battery to estimate flight time.", Finding.A(battery.Name), battery));
            if (motor != null && current.GetValueOrDefault() == 0)
                findings.Add(new Finding("hover-current", "info",
                    "We need a positive hover current for the {0} to estimate flight time.", Finding.A(motor.Name), motor));

            double? power = 0;
            foreach (var part in parts.Where(p => Mission.Contains(p.Slot)))
            {
                if (part.PowerW == null)
                    findings.Add(new Finding("unknown-power", "info",
                        "We need the power draw of the {0} to estimate flight time.", Finding.A(part.Name), part));
                power += part.PowerW;
            }
            metrics.PayloadPowerW = power;
            double? cellVoltage = battery?.Chemistry switch
            {
                "LiPo" => 3.7, "Li-ion" => 3.6, "LiHV" => 3.8, _ => null
            };
            var voltage = battery?.Cells * cellVoltage;
            if (battery != null && power.GetValueOrDefault() != 0 && voltage == null)
                findings.Add(new Finding("pack-voltage", "info",
                    "We need the cell count and chemistry of the {0} battery to include the mission parts in flight time.",
                    Finding.A(battery.Name), battery));
            double? payloadCurrent = power == 0 ? 0 : voltage.GetValueOrDefault() != 0 ? power / voltage : null;
            if (current.GetValueOrDefault() != 0)
                metrics.FlightTimeMin = capacity / 1000 * UsableCapacity / (current * Motors + payloadCurrent) * 60;
        }

        private static void CheckCells(List<Finding> findings, Part battery, Part part)
        {
            var id = "battery-cells-vs-" + part.Slot;
            var cells = battery.Cells;
            var min = part.MinCells;
            var max = part.MaxCells;
            if (cells == null || min == null || max == null)
            {
                findings.Add(cells == null
                    ? new Finding(id, "info", "We need the cell count for {0} to check whether these parts work together.",
                        Finding.A(battery.Name), battery, part)
                    : new Finding(id, "info", "We need the cell range for {0} to check whether these parts work together.",
                        Finding.A(part.Name), battery, part));
            }
            else if (cells < min || cells > max)
            {
                var range = min == max ? Invariant($"{min}") : Invariant($"{min}–{max}");
                findings.Add(new Finding(id, "error", "The {0} battery has {1} cells, but the {2} supports {3} cells.",
                    Finding.A(battery.Name, cells, part.Name, range), battery, part));
            }
        }

        private static void CheckCurrent(List<Finding> findings, Part esc, Part motor)
        {
            var rated = esc.ContinuousCurrentA;
            var peak = motor.MaxCurrentA;
            if (rated == null || peak == null)
                findings.Add(new Finding("esc-current", "info",
                    "We need both current ratings to compare the {0} and the {1}.", Finding.A(esc.Name, motor.Name), esc, motor));
            else if (rated < peak * (1 + EscMargin))
            {
                var low = rated < peak;
                findings.Add(new Finding("esc-current", low ? "error" : "warning", low
                        ? "The {0} can draw {1} A. The {2} can supply {3} A continuously. That is too little."
                        : "The {0} can draw {1} A. The {2} can supply {3} A continuously. That leaves less than {4}% extra capacity.",
                    Finding.A(motor.Name, peak, esc.Name, rated, EscMargin * 100), esc, motor));
            }
        }

        private static void CheckDiameter(List<Finding> findings, Part prop, Part frame)
        {
            if (prop.DiameterIn == null || frame.MaxPropIn == null)
                findings.Add(new Finding("propeller-diameter", "info",
                    "We need the diameter of the {0} and the size limit for the {1} to check the fit.", Finding.A(prop.Name, frame.Name), prop, frame));
            else if (prop.DiameterIn > frame.MaxPropIn)
                findings.Add(new Finding("propeller-diameter", "error",
                    "The {0} is {1} inches across, but the {2} fits up to {3} inches.",
                    Finding.A(prop.Name, prop.DiameterIn, frame.Name, frame.MaxPropIn), prop, frame));
        }

        private static void CheckProtocols(List<Finding> findings, Part controller, Part esc)
        {
            var supported = controller.EscProtocols;
            var protocols = esc.Protocols;
            if (supported.Length == 0 || protocols.Length == 0)
                findings.Add(new Finding("esc-protocol", "info",
                    "We need both protocol lists to check whether the {0} can talk to the {1}.", Finding.A(controller.Name, esc.Name), controller, esc));
            else if (!supported.Intersect(protocols).Any())
                findings.Add(new Finding("esc-protocol", "error",
                    "The {0} uses {1}. The {2} uses {3}. They share no protocol.",
                    Finding.A(controller.Name, string.Join(", ", supported), esc.Name, string.Join(", ", protocols)), controller, esc));
        }
    }
}
