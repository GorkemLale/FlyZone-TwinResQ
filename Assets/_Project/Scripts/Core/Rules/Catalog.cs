using System.Collections.Generic;
using System.Linq;

namespace FlyZone.Core.Rules
{
    public sealed class Catalog
    {
        public IReadOnlyList<Part> Parts { get; }

        public Catalog(IEnumerable<Part> parts) => Parts = parts.ToArray();

        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> ReferenceBuilds { get; private set; }
            = new Dictionary<string, IReadOnlyDictionary<string, string>>();

        /// <param name="gameNames">Show each part under its playful in-game name (gameName) instead of
        /// its real name. The real name stays in <see cref="Part.RealName"/>.</param>
        public static Catalog Parse(string json, bool gameNames = false)
        {
            var root = JsonObject.Parse(json);
            var catalog = new Catalog(root.Objects("parts").Select(part => ReadPart(part, gameNames)));
            if (root.ContainsKey("referenceBuilds"))
                catalog.ReferenceBuilds = root.Objects("referenceBuilds").ToDictionary(
                    build => build.Text("id"),
                    build => (IReadOnlyDictionary<string, string>)build.Object("slots")
                        .ToDictionary(pair => pair.Key, pair => (string)pair.Value));
            return catalog;
        }

        private static Part ReadPart(JsonObject part, bool gameNames)
        {
            string Optional(string key) => part.TryGetValue(key, out var value) ? value as string : null;
            var realName = part.Text("name");
            var gameName = Optional("gameName");
            var specs = part.Object("specs");
            part.TryGetValue("dimensionsMm", out var dimensions);
            var size = dimensions as JsonObject;
            return new Part
            {
                Specs = specs,
                LengthMm = size?.Number("lengthMm"), WidthMm = size?.Number("widthMm"),
                HeightMm = size?.Number("heightMm"),
                Id = part.Text("id"), Slot = part.Text("slot"),
                Name = gameNames && !string.IsNullOrEmpty(gameName) ? gameName : realName,
                RealName = realName, GameName = gameName, GameBrand = Optional("gameBrand"),
                Manufacturer = Optional("manufacturer"),
                MassG = part.Number("massG"), PowerW = specs.Number("powerW"),
                Cells = specs.Number("cells"), Chemistry = specs.TryGetValue("chemistry", out var chemistry) ? (string)chemistry : null,
                CapacityMah = specs.Number("capacityMah"),
                MinCells = specs.Number("minCells"), MaxCells = specs.Number("maxCells"),
                MaxCurrentA = specs.Number("maxCurrentA"), HoverCurrentA = specs.Number("hoverCurrentA"),
                MaxThrustG = specs.Number("maxThrustG"), Channels = specs.Number("channels"),
                ContinuousCurrentA = specs.Number("continuousCurrentA"),
                MaxPropIn = specs.Number("maxPropIn"), DiameterIn = specs.Number("diameterIn"),
                Protocols = specs.Strings("protocols"), EscProtocols = specs.Strings("escProtocols"),
                // Connection specs: a missing key means "not modelled" (no limit), null means unknown.
                EscOutputs = Ports(specs, "escOutputs"), SerialPorts = Ports(specs, "serialPorts"),
                EthernetPorts = Ports(specs, "ethernetPorts"),
                PowerInputStated = specs.ContainsKey("powerInput"),
                PowerInput = specs.TryGetValue("powerInput", out var power) ? power as string : null,
                FcPower = List(specs, "fcPower"), RcInputs = List(specs, "rcInputs"), SerialRc = List(specs, "serialRc"),
                Outputs = List(specs, "outputs"), Links = List(specs, "links"),
                Host = specs.TryGetValue("host", out var host) ? host as string : null,
                LeadCurrentA = specs.TryGetValue("leadCurrentA", out var lead) ? lead as double? : null,
                FirmwareMin = Versions(specs, "firmwareMin"), FirmwareMax = Versions(specs, "firmwareMax")
            };
        }

        // Read only values of the right type: a slot the solver does not model may use the same key for
        // something else (a camera's "outputs": "CVBS"), and that must not break the catalog.
        static double? Ports(JsonObject specs, string key) =>
            !specs.TryGetValue(key, out var value) ? double.PositiveInfinity : value as double?;

        static string[] List(JsonObject specs, string key) =>
            specs.TryGetValue(key, out var value) && value is List<object> items ? items.OfType<string>().ToArray() : null;

        static IReadOnlyDictionary<string, string> Versions(JsonObject specs, string key) =>
            specs.TryGetValue(key, out var value) && value is JsonObject map
                ? map.Where(pair => pair.Value is string).ToDictionary(pair => pair.Key, pair => (string)pair.Value)
                : null;
    }

    public sealed class Part
    {
        public IReadOnlyDictionary<string, object> Specs = new Dictionary<string, object>();
        public double? LengthMm, WidthMm, HeightMm;
        /// <summary>The name to show: the real one, or the in-game one when parsed with gameNames.</summary>
        public string Name;
        public string Id, Slot, Chemistry, RealName, GameName, GameBrand, Manufacturer;
        public double? MassG, PowerW, Cells, CapacityMah, MinCells, MaxCells;
        public double? MaxCurrentA, HoverCurrentA, MaxThrustG, Channels, ContinuousCurrentA;
        public double? MaxPropIn, DiameterIn;
        public string[] Protocols = System.Array.Empty<string>(), EscProtocols = System.Array.Empty<string>();

        /// <summary>Port counts: null = unknown, infinity = not modelled (no limit).</summary>
        public double? EscOutputs = double.PositiveInfinity, SerialPorts = double.PositiveInfinity,
            EthernetPorts = double.PositiveInfinity;
        /// <summary>How a flight controller is powered: analogPowerModule, digitalPowerModule or battery.
        /// Null with <see cref="PowerInputStated"/> means unknown; without it, not modelled.</summary>
        public string PowerInput;
        public bool PowerInputStated;
        /// <summary>Lists from the catalog; null when the spec is not modelled.</summary>
        public string[] FcPower, RcInputs, SerialRc, Outputs, Links;
        /// <summary>A LiDAR's reader: flightController or companionComputer.</summary>
        public string Host;
        /// <summary>Rating of the battery lead a power board comes with, when lower than the board's.</summary>
        public double? LeadCurrentA;
        /// <summary>Oldest firmware versions a part needs, and newest a flight controller runs; null = no limit.</summary>
        public IReadOnlyDictionary<string, string> FirmwareMin, FirmwareMax;
    }
}
