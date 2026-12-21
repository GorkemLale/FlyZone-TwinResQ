using System;
using System.Collections.Generic;
using System.Linq;

namespace FlyZone.Core.Rules
{
    /// <summary>
    /// The connection solver: which part plugs into which. Every part declares what it offers (ports with a
    /// capacity) and what it needs (one port out of several acceptable options); a maximum bipartite matching
    /// assigns needs to ports. The result depends only on the set of parts, never on the order they were
    /// picked, and one entry per part type covers every combination. Unknown capacities count as "enough"
    /// and are reported as info; a spec the catalog does not model never blocks anything.
    /// Keep in step with web/src/rules/connections.ts: the shared fixtures check both.
    /// </summary>
    public static class Connections
    {
        public sealed class Offer
        {
            public Part Part;
            public string Kind;
            /// <summary>What the ports accept (e.g. RC protocols); null when not modelled (accepts anything).</summary>
            public string[] Tags;
            /// <summary>Number of ports: null = unknown, infinity = a bus or not modelled.</summary>
            public double? Count;
        }

        public sealed class Option
        {
            public string Kind, Host;
            /// <summary>The port must accept one of these; null = any port of the kind.</summary>
            public string[] AnyTag;
            /// <summary>A cable has two ends: the port it also takes on the other part (kind, host slot); null = none.</summary>
            public string AlsoKind, AlsoHost;
        }

        public sealed class Need
        {
            public Part Part;
            public string RuleId, Severity;
            public int Units = 1;
            /// <summary>Tried in order, so the preferred connection wins when several fit.</summary>
            public Option[] Options;
            public string MissingTemplate, FullTemplate;
            public object[] MissingArgs, FullArgs;
        }

        const string Serial = "serial", Ethernet = "ethernet", EscPower = "escPower", FcPowerKind = "fcPower";
        const string FlightController = "flightController", Companion = "companionComputer", PowerBoard = "powerBoard";
        const int Motors = 4;

        static readonly Dictionary<string, string> FcPowerText = new Dictionary<string, string>
        {
            ["analogPowerModule"] = "The {0} takes its power and battery readings from an analog power module. Choose a power board that has one.",
            ["digitalPowerModule"] = "The {0} takes its power and battery readings from a digital (I2C) power module. Choose a power board that has one.",
            ["battery"] = "The {0} runs on battery voltage. Feed it from a 4-in-1 ESC or a power distribution board.",
        };

        const string NoFreeSerial = "The {1} has no free serial port left for the {0}.";

        static readonly Dictionary<string, string> Unknown = new Dictionary<string, string>
        {
            [EscPower] = "We need the number of ESC outputs on the {0} to check that every ESC gets one.",
            [Serial] = "We need the number of free serial ports on the {0} to check that every part gets one.",
            [Ethernet] = "We need the number of Ethernet ports on the {0} to check that every part gets one.",
        };

        /// <summary>Parts that only serve others: flagged when the build works just as well without them.</summary>
        static readonly string[] SupportSlots = { PowerBoard };

        /// <summary>What one part offers, read from its specs.</summary>
        public static List<Offer> Offers(Part part)
        {
            var list = new List<Offer>();
            void Add(string kind, double? count, string[] tags = null)
            {
                if (count != 0) list.Add(new Offer { Part = part, Kind = kind, Count = count, Tags = tags });
            }
            switch (part.Slot)
            {
                case "frame":
                    // Some frames carry a power distribution board in their bottom plate. Missing = none.
                    if (part.Specs.ContainsKey("escOutputs")) Add(EscPower, part.EscOutputs);
                    break;
                case PowerBoard:
                    Add(EscPower, part.EscOutputs);
                    if (part.FcPower?.Length > 0) Add(FcPowerKind, 1, part.FcPower);
                    break;
                case "esc":
                    if (part.FcPower?.Length > 0) Add(FcPowerKind, 1, part.FcPower);
                    break;
                case FlightController:
                    Add(Serial, part.SerialPorts, part.SerialRc);
                    if (part.RcInputs == null) Add("rcInput", double.PositiveInfinity);
                    else if (part.RcInputs.Length > 0) Add("rcInput", 1, part.RcInputs);
                    Add(Ethernet, part.EthernetPorts);
                    Add("i2c", double.PositiveInfinity); // a bus: every flight controller here has one
                    break;
                case Companion:
                    Add(Ethernet, part.EthernetPorts);
                    Add(Serial, part.SerialPorts);
                    break;
            }
            return list;
        }

        static Option On(string kind, string host, string[] anyTag = null) =>
            new Option { Kind = kind, Host = host, AnyTag = anyTag };

        /// <summary>What one part needs, given the rest of the build.</summary>
        public static List<Need> Needs(Part part, IReadOnlyDictionary<string, Part> build)
        {
            var list = new List<Need>();
            build.TryGetValue(FlightController, out var fc);
            Need Add(string ruleId, string severity, Option[] options, string missing, object[] missingArgs,
                string full = null, object[] fullArgs = null)
            {
                var need = new Need
                {
                    Part = part, RuleId = ruleId, Severity = severity, Options = options,
                    MissingTemplate = missing, MissingArgs = missingArgs,
                    FullTemplate = full ?? missing, FullArgs = fullArgs ?? missingArgs
                };
                list.Add(need);
                return need;
            }
            switch (part.Slot)
            {
                case "esc":
                {
                    if (part.Channels != 1) break;
                    // The board's outputs, or the frame's built-in ones when there is no board.
                    build.TryGetValue(PowerBoard, out var board);
                    build.TryGetValue("frame", out var frame);
                    var host = board ?? frame;
                    var outputs = host?.EscOutputs ?? 0;
                    var units = Motors / (int)part.Channels.Value;
                    Add("power-distribution", "error", new[] { On(EscPower, PowerBoard), On(EscPower, "frame") },
                        "Single ESCs like the {0} need a power distribution board to share the battery current. A 4-in-1 ESC does not.",
                        Finding.A(part.Name),
                        "The {1} has {2} ESC outputs, but four single ESCs like the {0} need {3}.",
                        Finding.A(part.Name, host?.Name ?? "", outputs, units)).Units = units;
                    break;
                }
                case FlightController:
                {
                    var input = part.PowerInput;
                    if (input == null || !FcPowerText.TryGetValue(input, out var text)) break;
                    Add("flight-controller-power", "error",
                        new[] { On(FcPowerKind, PowerBoard, new[] { input }), On(FcPowerKind, "esc", new[] { input }) },
                        text, Finding.A(part.Name));
                    break;
                }
                case "receiver":
                {
                    if (fc == null || part.Outputs == null) break;
                    var reads = (fc.RcInputs ?? new string[0]).Concat(fc.SerialRc ?? new string[0]).Distinct().ToArray();
                    Add("receiver-link", "error",
                        new[] { On("rcInput", FlightController, part.Outputs), On(Serial, FlightController, part.Outputs) },
                        "The {1} cannot read the {0}: the receiver sends {2}, and the flight controller reads {3}.",
                        Finding.A(part.Name, fc.Name, string.Join(", ", part.Outputs), reads.Length > 0 ? string.Join(", ", reads) : "-"),
                        NoFreeSerial, Finding.A(part.Name, fc.Name));
                    break;
                }
                case "gnss":
                    if (fc == null) break;
                    Add("gnss-link", "warning", new[] { On(Serial, FlightController) }, NoFreeSerial, Finding.A(part.Name, fc.Name));
                    break;
                case Companion:
                    if (fc == null) break;
                    // The cable takes a port at both ends.
                    Add("companion-link", "warning", new[] { Serial, Ethernet }
                            .Select(kind => new Option { Kind = kind, Host = FlightController, AlsoKind = kind, AlsoHost = Companion }).ToArray(),
                        "The {1} has no free serial or Ethernet port left for the {0}.", Finding.A(part.Name, fc.Name));
                    break;
                case "gimbalCamera":
                    if (fc == null || part.Links == null) break;
                    Add("gimbal-link", "warning",
                        part.Links.SelectMany(link => link == Serial ? new[] { On(link, FlightController) }
                            : link == Ethernet ? new[] { On(link, Companion) } : new Option[0]).ToArray(),
                        "The {0} needs a free serial port on the {1} or an Ethernet port on a companion computer, and none is left.",
                        Finding.A(part.Name, fc.Name));
                    break;
                case "lidar":
                {
                    if (part.Links == null || part.Host == null) break;
                    build.TryGetValue(part.Host, out var host);
                    if (host == null && part.Host == FlightController) break;
                    const string full = "The {1} has no free port left for the {0}.";
                    var fullArgs = Finding.A(part.Name, host?.Name ?? "");
                    Add("lidar-link", "warning",
                        part.Links.Where(link => !(part.Host == Companion && link == "i2c")).Select(link => On(link, part.Host)).ToArray(),
                        host != null ? full : "The {0} sends a 3D point cloud that only a companion computer can process. Add one.",
                        host != null ? fullArgs : Finding.A(part.Name), full, fullArgs);
                    break;
                }
            }
            return list;
        }

        static bool Fits(Option option, Offer offer) =>
            option.Kind == offer.Kind && option.Host == offer.Part.Slot &&
            (option.AnyTag == null || offer.Tags == null || option.AnyTag.Any(tag => offer.Tags.Contains(tag)));

        /// <summary>
        /// Maximum bipartite matching (Kuhn's augmenting paths) of need units to port units. Needs earlier in the
        /// list keep their port once they have one. Ports of known capacity come before any of unknown count; within each,
        /// a need tries its options in order. Returns the unmet units per need and the unknown offers that were used.
        /// </summary>
        static (int[] Unmet, List<Offer> UsedUnknown) Match(IReadOnlyList<Need> needs, IReadOnlyList<Offer> offers)
        {
            var units = new List<int>();
            for (int n = 0; n < needs.Count; n++)
                for (int u = 0; u < needs[n].Units; u++) units.Add(n);
            var ports = new List<(Offer Offer, bool Known)>();
            foreach (var offer in offers)
            {
                var count = offer.Count == null || double.IsPositiveInfinity(offer.Count.Value) ? units.Count : (int)offer.Count.Value;
                for (int i = 0; i < count; i++) ports.Add((offer, offer.Count != null));
            }
            var edges = units.Select(n =>
            {
                var result = new List<int>();
                // Every port of known capacity before any port whose count is unknown; options in their order within each.
                foreach (var known in new[] { true, false })
                    foreach (var option in needs[n].Options)
                        for (int p = 0; p < ports.Count; p++)
                            if (ports[p].Known == known && Fits(option, ports[p].Offer) && !result.Contains(p)) result.Add(p);
                return result;
            }).ToArray();
            var owner = Enumerable.Repeat(-1, ports.Count).ToArray();
            bool Augment(int unit, bool[] seen)
            {
                foreach (var p in edges[unit])
                {
                    if (seen[p]) continue;
                    seen[p] = true;
                    if (owner[p] < 0 || Augment(owner[p], seen))
                    {
                        owner[p] = unit;
                        return true;
                    }
                }
                return false;
            }
            var unmet = new int[needs.Count];
            for (int unit = 0; unit < units.Count; unit++)
                if (!Augment(unit, new bool[ports.Count])) unmet[units[unit]]++;
            var used = ports.Where((port, p) => !port.Known && owner[p] >= 0).Select(port => port.Offer).Distinct().ToList();
            return (unmet, used);
        }

        /// <summary>
        /// Like Match, but a need whose options take two ports (a cable with two ends) tries each option as a fixed
        /// choice: both ends become needs of their own. The choice that leaves the fewest units unmet wins, then the
        /// one that leans on fewest ports of unknown count, then the earlier option. Such needs are few.
        /// </summary>
        public static (int[] Unmet, List<Offer> UsedUnknown) Solve(IReadOnlyList<Need> needs, IReadOnlyList<Offer> offers)
        {
            var paired = Enumerable.Range(0, needs.Count).Where(i => needs[i].Options.Any(o => o.AlsoKind != null)).ToArray();
            int total = paired.Aggregate(1, (product, i) => product * needs[i].Options.Length);
            (int[] Unmet, List<Offer> UsedUnknown)? best = null;
            int bestMissed = int.MaxValue;
            for (int mix = 0; mix < total; mix++)
            {
                var choice = new Dictionary<int, Option>();
                int rest = mix;
                foreach (var i in paired)
                {
                    choice[i] = needs[i].Options[rest % needs[i].Options.Length];
                    rest /= needs[i].Options.Length;
                }
                // A cable that cannot be laid at both ends takes no port at either: drop it and match again.
                var dropped = new HashSet<int>();
                List<int> owner;
                (int[] Unmet, List<Offer> UsedUnknown) result;
                while (true)
                {
                    var expanded = new List<Need>();
                    owner = new List<int>();
                    for (int i = 0; i < needs.Count; i++)
                    {
                        if (dropped.Contains(i)) continue;
                        if (!choice.TryGetValue(i, out var chosen))
                        {
                            expanded.Add(needs[i]);
                            owner.Add(i);
                            continue;
                        }
                        expanded.Add(Copy(needs[i], On(chosen.Kind, chosen.Host, chosen.AnyTag)));
                        owner.Add(i);
                        if (chosen.AlsoKind != null)
                        {
                            expanded.Add(Copy(needs[i], On(chosen.AlsoKind, chosen.AlsoHost)));
                            owner.Add(i);
                        }
                    }
                    result = Match(expanded, offers);
                    var halfLaid = owner.Where((index, e) => result.Unmet[e] > 0 && choice.TryGetValue(index, out var c) && c.AlsoKind != null).ToList();
                    if (halfLaid.Count == 0) break;
                    foreach (var index in halfLaid) dropped.Add(index);
                }
                var unmet = new int[needs.Count];
                foreach (var index in dropped) unmet[index] = needs[index].Units;
                for (int e = 0; e < owner.Count; e++) unmet[owner[e]] = Math.Max(unmet[owner[e]], result.Unmet[e]);
                int missed = unmet.Sum();
                if (missed < bestMissed || missed == bestMissed && best != null && result.UsedUnknown.Count < best.Value.UsedUnknown.Count)
                {
                    bestMissed = missed;
                    best = (unmet, result.UsedUnknown);
                }
            }
            return best ?? (new int[needs.Count], new List<Offer>());
        }

        static Need Copy(Need need, Option only) => new Need
        {
            Part = need.Part, RuleId = need.RuleId, Severity = need.Severity, Units = need.Units, Options = new[] { only },
            MissingTemplate = need.MissingTemplate, MissingArgs = need.MissingArgs, FullTemplate = need.FullTemplate, FullArgs = need.FullArgs
        };

        static int SlotOrder(string slot)
        {
            var index = System.Array.IndexOf(RulesEngine.Slots, slot);
            return index < 0 ? int.MaxValue : index;
        }

        static bool FitsAny(Option option, Offer offer) =>
            Fits(option, offer) || option.AlsoKind != null && Fits(On(option.AlsoKind, option.AlsoHost), offer);

        /// <summary>Connection findings for the parts of a build, listed in slot order.</summary>
        public static List<Finding> Check(IReadOnlyList<Part> input)
        {
            // Slot order, whatever order the parts came in.
            var parts = input.OrderBy(p => SlotOrder(p.Slot)).ToList();
            var build = parts.ToDictionary(p => p.Slot);
            var needs = parts.SelectMany(p => Needs(p, build)).ToList();
            var all = parts.SelectMany(Offers).ToList();
            var (unmet, usedUnknown) = Solve(needs, all);
            var findings = new List<Finding>();
            foreach (var part in parts)
                if (part.Slot == FlightController && part.PowerInputStated && part.PowerInput == null)
                    findings.Add(new Finding("flight-controller-power", "info",
                        "We need to know how the {0} is powered to check its power supply.", Finding.A(part.Name), part));
            build.TryGetValue(PowerBoard, out var board);
            for (int i = 0; i < needs.Count; i++)
            {
                if (unmet[i] == 0) continue;
                var need = needs[i];
                var hosts = all.Where(offer => need.Options.Any(option => FitsAny(option, offer))).ToList();
                var involved = new List<Part> { need.Part };
                foreach (var host in hosts.Select(o => o.Part).Distinct())
                    if (!involved.Contains(host)) involved.Add(host);
                if ((need.RuleId == "power-distribution" || need.RuleId == "flight-controller-power") &&
                    board != null && !involved.Contains(board))
                    involved.Add(board);
                findings.Add(hosts.Count > 0
                    ? new Finding(need.RuleId, need.Severity, need.FullTemplate, need.FullArgs, involved.ToArray())
                    : new Finding(need.RuleId, need.Severity, need.MissingTemplate, need.MissingArgs, involved.ToArray()));
            }
            foreach (var offer in usedUnknown)
                if (Unknown.TryGetValue(offer.Kind, out var template))
                    findings.Add(new Finding("unknown-ports", "info", template, Finding.A(offer.Part.Name), offer.Part));
            var missed = unmet.Sum();
            // While a flight controller's power input is unknown, a board that can feed it may well be needed.
            var fcPowerUnknown = parts.Any(p => p.Slot == FlightController && p.PowerInputStated && p.PowerInput == null);
            foreach (var part in parts.Where(p => SupportSlots.Contains(p.Slot)))
                if (fcPowerUnknown && Offers(part).Any(offer => offer.Kind == FcPowerKind)) continue;
                else if (Solve(needs, all.Where(offer => offer.Part != part).ToList()).Unmet.Sum() == missed)
                    findings.Add(new Finding("not-needed", "warning",
                        "Nothing in this build needs the {0}. Leave it out to save weight.", Finding.A(part.Name), part));
            return findings;
        }
    }
}
