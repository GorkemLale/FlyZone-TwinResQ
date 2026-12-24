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
        // Public so the quiz teaches the same numbers the bench checks (#201).
        public const double EscMargin = 0.2, UsableCapacity = 0.8;
        public const double ThrustError = 1.5, ThrustWarning = 2;
        private static readonly string[] Required = { "frame", "motor", "esc", "propeller", "battery", "flightController" };
        private static readonly string[] Mission = { "companionComputer", "gnss", "gimbalCamera", "lidar" };
        internal static readonly string[] Slots = Required.Concat(new[] { "powerBoard", "camera", "receiver" }).Concat(Mission).ToArray();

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
            var board = parts.Find(p => p.Slot == "powerBoard");
            if (battery != null && motor != null) CheckCells(findings, battery, motor);
            if (battery != null && esc != null) CheckCells(findings, battery, esc);
            if (battery != null && board != null) CheckCells(findings, battery, board);
            // A flight controller behind a power module has no cell range of its own: check only a stated one.
            if (battery != null && (controller?.MinCells != null || controller?.MaxCells != null))
                CheckCells(findings, battery, controller);
            if (esc != null && motor != null) CheckCellOverlap(findings, esc, motor);
            if (motor != null)
            {
                var (amps, biggestTested) = MotorLoad(motor, esc, prop, battery);
                if (biggestTested != null) CheckPropellerLoad(findings, motor, prop, biggestTested);
                if (esc != null) CheckCurrent(findings, esc, motor, amps);
                if (board != null) CheckBoardCurrent(findings, board, motor, amps);
                if (board != null) CheckBoardLead(findings, board, motor, amps);
            }
            if (controller != null) CheckFirmware(findings, controller, parts);
            if (prop != null && frame != null) CheckDiameter(findings, prop, frame);
            if (controller != null && esc != null) CheckProtocols(findings, controller, esc);
            if (battery != null) foreach (var part in parts) CheckSupplyVoltage(findings, battery, part);
            bool clash = Clash(esc, board);
            if (clash) CheckEscBoard(findings, esc, board);
            // A board that cannot be fitted at all is not also "not needed".
            findings.AddRange(Connections.Check(parts).Where(f => !(clash && f.RuleId == "not-needed" && f.Slots.Contains("powerBoard"))));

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
            if (cells == null)
                findings.Add(new Finding(id, "info", "We need the cell count for {0} to check whether these parts work together.",
                    Finding.A(battery.Name), battery, part));
            // Each known limit counts on its own: an unknown minimum does not hide a known maximum.
            else if (min != null && max != null)
            {
                if (cells < min || cells > max)
                {
                    var range = min == max ? Invariant($"{min}") : Invariant($"{min}–{max}");
                    findings.Add(new Finding(id, "error", "The {0} battery has {1} cells, but the {2} supports {3} cells.",
                        Finding.A(battery.Name, cells, part.Name, range), battery, part));
                }
            }
            else if (max != null && cells > max)
                findings.Add(new Finding(id, "error", "The {0} battery has {1} cells, but the {2} supports at most {3} cells.",
                    Finding.A(battery.Name, cells, part.Name, max), battery, part));
            else if (min != null && cells < min)
                findings.Add(new Finding(id, "error", "The {0} battery has {1} cells, but the {2} needs at least {3} cells.",
                    Finding.A(battery.Name, cells, part.Name, min), battery, part));
            else
                findings.Add(new Finding(id, "info", "We need the cell range for {0} to check whether these parts work together.",
                    Finding.A(part.Name), battery, part));
        }

        /// <summary>An ESC and a motor that no battery suits: one needs more cells than the other takes.</summary>
        private static void CheckCellOverlap(List<Finding> findings, Part esc, Part motor)
        {
            (Part high, Part low) = esc.MaxCells < motor.MinCells ? (motor, esc) : motor.MaxCells < esc.MinCells ? (esc, motor) : (null, null);
            if (high == null) return;
            findings.Add(new Finding("esc-cells-vs-motor", "error",
                "The {0} needs at least {1} cells, but the {2} takes at most {3}. No battery suits both.",
                Finding.A(high.Name, high.MinCells, low.Name, low.MaxCells), esc, motor));
        }

        /// <summary>
        /// The most current one motor draws at full throttle in this build. Every row measured with a propeller at least as
        /// big, on at least as many cells, is an upper limit; on fewer cells the motor draws less, at least in proportion to
        /// the voltage. The motor's own limit counts while nothing was measured, or when the propeller is bigger than any the
        /// maker tested (BiggestTested is then that row). A part that is not chosen yet counts as in the row of the motor's
        /// highest thrust, on a battery the ESC takes.
        /// </summary>
        internal static (double? Amps, ThrottleRow BiggestTested) MotorLoad(Part motor, Part esc = null, Part prop = null, Part battery = null)
        {
            var usual = motor.UsualRow;
            if (usual == null) return (motor.MaxCurrentA, null);
            double cells = battery?.Cells ?? Math.Min(usual.Cells, esc?.MaxCells ?? usual.Cells);
            double size = prop?.DiameterIn ?? usual.PropIn;
            var enoughCells = motor.FullThrottle.Where(row => row.Cells >= cells).ToArray();
            var limits = enoughCells.Where(row => row.PropIn >= size).Select(row => row.CurrentA * cells / row.Cells).ToArray();
            return limits.Length > 0
                ? (Math.Round(limits.Min() * 100, MidpointRounding.AwayFromZero) / 100, null)
                : (motor.MaxCurrentA, enoughCells.OrderByDescending(row => row.PropIn).FirstOrDefault());
        }

        /// <summary>A propeller bigger than the maker tested: the ESC and the power board then have to carry the motor's own limit.</summary>
        private static void CheckPropellerLoad(List<Finding> findings, Part motor, Part prop, ThrottleRow biggestTested) =>
            findings.Add(new Finding("motor-propeller", "warning",
                "The maker tested the {0} on {1} cells with propellers of up to {2} inches. The {3} is bigger, so the motor draws more current and can overheat. Choose a smaller propeller.",
                Finding.A(motor.Name, biggestTested.Cells, biggestTested.PropIn, prop.Name), motor, prop));

        private static void CheckCurrent(List<Finding> findings, Part esc, Part motor, double? peak)
        {
            var rated = esc.ContinuousCurrentA;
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

        private static double? BoardRating(Part board) => board.BurstCurrentA ?? board.ContinuousCurrentA;

        /// <summary>
        /// The power board carries the current of all four motors. Full throttle lasts seconds, so the board's rating for
        /// up to a minute counts; its continuous rating is for the hover, which draws far less.
        /// </summary>
        private static void CheckBoardCurrent(List<Finding> findings, Part board, Part motor, double? each)
        {
            var rated = BoardRating(board);
            var total = each * Motors;
            if (rated == null || total == null)
                findings.Add(new Finding("power-board-current", "info",
                    "We need both current ratings to compare the {0} and the {1}.", Finding.A(board.Name, motor.Name), board, motor));
            else if (rated < total * (1 + EscMargin))
            {
                var low = rated < total;
                findings.Add(new Finding("power-board-current", low ? "error" : "warning", low
                        ? "The four {0} motors can draw {1} A together. The {2} can carry {3} A at most. That is too little."
                        : "The four {0} motors can draw {1} A together. The {2} can carry {3} A at most. That leaves less than {4}% extra capacity.",
                    Finding.A(motor.Name, total, board.Name, rated, EscMargin * 100), board, motor));
            }
        }

        /// <summary>The battery lead a board comes with can be rated lower than the board itself. As for the board, up to a minute counts.</summary>
        private static void CheckBoardLead(List<Finding> findings, Part board, Part motor, double? each)
        {
            var lead = board.LeadBurstCurrentA ?? board.LeadCurrentA;
            var total = each * Motors;
            // A board too small for the motors is already an error: the lead adds nothing to that.
            if (lead == null || total == null || lead >= total || BoardRating(board) < total) return;
            findings.Add(new Finding("power-board-lead", "warning",
                "The battery lead and plug that come with the {0} carry {1} A at most, but the four {2} motors can draw {3} A. Fit thicker wire and a bigger plug.",
                Finding.A(board.Name, lead, motor.Name, total), board, motor));
        }

        /// <summary>A board with ESC outputs shares the battery among single ESCs; an unknown count still means it has some.</summary>
        public static bool Distributes(Part board) => board.EscOutputs != 0;

        /// <summary>A 4-in-1 ESC shares the battery itself: a distribution board would do the same job in the same place.</summary>
        public static bool Clash(Part esc, Part board) => esc != null && board != null && esc.Channels != 1 && Distributes(board);

        private static void CheckEscBoard(List<Finding> findings, Part esc, Part board)
        {
            if (!Clash(esc, board)) return;
            findings.Add(new Finding("esc-board-clash", "error",
                "The {0} shares the battery among the four motors itself, so it cannot be fitted with the {1}, a distribution board for single ESCs. Leave the board out, or use a power module without ESC outputs.",
                Finding.A(esc.Name, board.Name), esc, board));
        }

        /// <summary>"4.3" &lt; "4.3.1" &lt; "4.10".</summary>
        internal static int CompareVersions(string a, string b)
        {
            var x = a.Split('.').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            var y = b.Split('.').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                var d = (i < x.Length ? x[i] : 0) - (i < y.Length ? y[i] : 0);
                if (d != 0) return Math.Sign(d);
            }
            return 0;
        }

        /// <summary>
        /// Parts that need newer firmware than the flight controller can run. The controller runs one firmware for all of
        /// them, so besides each part on its own, one firmware must suit them all.
        /// </summary>
        private static void CheckFirmware(List<Finding> findings, Part controller, List<Part> parts)
        {
            var limits = controller.FirmwareMax;
            var names = controller.Specs.TryGetValue("firmware", out var list) && list is List<object> items
                ? items.OfType<string>().ToArray() : new string[0];
            if (limits == null || names.Length == 0) return;
            string Get(IReadOnlyDictionary<string, string> map, string key) => map != null && map.TryGetValue(key, out var v) ? v : null;
            // One firmware can carry a part: no stated limit, or new enough.
            bool Runs(Part part, string name) =>
                Get(limits, name) == null || Get(part.FirmwareMin, name) == null || CompareVersions(Get(limits, name), Get(part.FirmwareMin, name)) >= 0;
            var limited = parts.Where(p => p != controller && p.FirmwareMin != null).ToList();
            int before = findings.Count;
            foreach (var part in limited)
            {
                if (names.Any(name => Runs(part, name))) continue;
                var first = names[0];
                findings.Add(new Finding("firmware-version", "error",
                    "The {0} needs {1} {2} or newer, but the {3} can only run up to {1} {4}.",
                    Finding.A(part.Name, first, Get(part.FirmwareMin, first) ?? "", controller.Name, Get(limits, first) ?? ""), part, controller));
            }
            if (findings.Count == before && limited.Count > 1 && !names.Any(name => limited.All(part => Runs(part, name))))
                findings.Add(new Finding("firmware-version", "error",
                    "No firmware the {0} can run supports all of these parts at once: {1}.",
                    Finding.A(controller.Name, string.Join(", ", limited.Select(p => p.Name))), new[] { controller }.Concat(limited).ToArray()));
        }

        // A part whose input range starts above the 5 V rail takes battery voltage.
        private const double RegulatedRailV = 5.5;
        private static readonly System.Text.RegularExpressions.Regex Range =
            new System.Text.RegularExpressions.Regex(@"^\s*(\d+(?:\.\d+)?)\s*-\s*(\d+(?:\.\d+)?)\s*$");

        /// <summary>"11-25.2" or 5 as (min, max) volts; null when it is not a range.</summary>
        internal static (double Min, double Max)? VoltageRange(object value)
        {
            if (value is double volts) return (volts, volts);
            if (!(value is string text)) return null;
            var match = Range.Match(text);
            if (!match.Success) return null;
            return (double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
        }

        /// <summary>Parts that only run above the 5 V rail take battery voltage: the pack must stay in their range.</summary>
        private static void CheckSupplyVoltage(List<Finding> findings, Part battery, Part part)
        {
            part.Specs.TryGetValue("inputVoltageV", out var value);
            var range = VoltageRange(value);
            double? fullCell = battery.Chemistry switch { "LiPo" => 4.2, "Li-ion" => 4.2, "LiHV" => 4.35, _ => null };
            double? nominalCell = battery.Chemistry switch { "LiPo" => 3.7, "Li-ion" => 3.6, "LiHV" => 3.8, _ => null };
            if (range == null || range.Value.Min <= RegulatedRailV || battery.Cells == null || fullCell == null) return;
            // Rounded to millivolts, so 6 × 4.2 V is exactly 25.2 V.
            double Volts(double cell) => Math.Round(battery.Cells.Value * cell * 1000, MidpointRounding.AwayFromZero) / 1000;
            var (min, max) = range.Value;
            var full = Volts(fullCell.Value);
            var nominal = Volts(nominalCell.Value);
            // Shown to a tenth of a volt, rounded from whole millivolts so both engines print the same digits.
            double Tenths(double volts) => Math.Round(Math.Round(volts * 1000, MidpointRounding.AwayFromZero) / 100, MidpointRounding.AwayFromZero) / 10;
            if (full > max)
                findings.Add(new Finding("supply-voltage", "error",
                    "The {0} works on {1}–{2} V, but the {3} battery reaches {4:F1} V when full.",
                    Finding.A(part.Name, min, max, battery.Name, Tenths(full)), battery, part));
            else if (nominal < min)
                findings.Add(new Finding("supply-voltage", "error",
                    "The {0} works on {1}–{2} V, but the {3} battery gives only {4:F1} V.",
                    Finding.A(part.Name, min, max, battery.Name, Tenths(nominal)), battery, part));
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
