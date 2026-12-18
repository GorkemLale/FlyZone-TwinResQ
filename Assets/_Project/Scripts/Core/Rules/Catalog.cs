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

        public static Catalog Parse(string json)
        {
            var root = JsonObject.Parse(json);
            var catalog = new Catalog(root.Objects("parts").Select(ReadPart));
            if (root.ContainsKey("referenceBuilds"))
                catalog.ReferenceBuilds = root.Objects("referenceBuilds").ToDictionary(
                    build => build.Text("id"),
                    build => (IReadOnlyDictionary<string, string>)build.Object("slots")
                        .ToDictionary(pair => pair.Key, pair => (string)pair.Value));
            return catalog;
        }

        private static Part ReadPart(JsonObject part)
        {
            var specs = part.Object("specs");
            part.TryGetValue("dimensionsMm", out var dimensions);
            var size = dimensions as JsonObject;
            return new Part
            {
                Specs = specs,
                LengthMm = size?.Number("lengthMm"), WidthMm = size?.Number("widthMm"),
                HeightMm = size?.Number("heightMm"),
                Id = part.Text("id"), Slot = part.Text("slot"), Name = part.Text("name"),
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
        public string Id, Slot, Name, Chemistry;
        public double? MassG, PowerW, Cells, CapacityMah, MinCells, MaxCells;
        public double? MaxCurrentA, HoverCurrentA, MaxThrustG, Channels, ContinuousCurrentA;
        public double? MaxPropIn, DiameterIn;
        public string[] Protocols = System.Array.Empty<string>(), EscProtocols = System.Array.Empty<string>();
    }
}
