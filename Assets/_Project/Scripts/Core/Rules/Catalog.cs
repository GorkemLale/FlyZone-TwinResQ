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
                Protocols = specs.Strings("protocols"), EscProtocols = specs.Strings("escProtocols")
            };
        }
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
    }
}
