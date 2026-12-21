using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core.Rules;
using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    // Issue #175: each catalog motor carries the colours, finish and details of its real product line, while
    // two KV versions of the MN3508 keep a common family look and no real trademarks appear on the labels.
    public sealed class MotorLookTests
    {
        readonly List<Object> created = new List<Object>();
        Catalog catalog;
        GameObject shelf;

        [SetUp]
        public void SetUp()
        {
            catalog = Catalog.Parse(File.ReadAllText("data/parts/catalog.json"));
            shelf = new GameObject("MotorLookShelf");
            created.Add(shelf);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o) Object.DestroyImmediate(o);
            created.Clear();
        }

        Part[] Motors => catalog.Parts.Where(p => p.Slot == "motor").ToArray();

        Transform Build(string id)
        {
            var part = catalog.Parts.Single(p => p.Id == id);
            var root = new GameObject(id);
            root.transform.SetParent(shelf.transform, false);
            return HangarPartModels.BuildRaw(root.transform, HangarBenchBuilder.Data(part));
        }

        static Material PieceMaterial(Transform model, string name) =>
            model.GetComponentsInChildren<Renderer>().First(r => r.name == name).sharedMaterial;

        static Mesh PieceMesh(Transform model, string name) =>
            model.GetComponentsInChildren<MeshFilter>().First(f => f.name == name).sharedMesh;

        [Test]
        public void CatalogMotorLinesDifferInBellAccentCrownShaftAndWireLook()
        {
            var lines = new[]
            {
                "tmotor-mn3508-kv380",
                "tmotor-mn4014-kv400",
                "tmotor-air2216-ii-kv920",
                "tmotor-velox-v2207-v3-kv1950",
            };
            var models = lines.ToDictionary(id => id, Build);

            Assert.AreEqual(4, models.Values.Select(m => PieceMaterial(m, "Bell")).Distinct().Count(), "four product-line bell finishes");
            Assert.AreEqual(4, models.Values.Select(m => PieceMaterial(m, "Stripe")).Distinct().Count(), "four product-line accent rings");
            Assert.AreEqual(4, models.Values.Select(m => PieceMesh(m, "Spokes")).Distinct().Count(), "four product-line crown vent patterns");
            Assert.AreEqual(4, models.Values.Select(m => PieceMesh(m, "Shaft")).Distinct().Count(), "four product-line shafts");
            Assert.GreaterOrEqual(models.Values.Select(m => PieceMaterial(m, "Wire")).Distinct().Count(), 3, "distinct wire sleeve materials");

            // Velox V2207 V3 1950KV is colour-coded light green by T-Motor.
            var veloxBell = PieceMaterial(models["tmotor-velox-v2207-v3-kv1950"], "Bell").color;
            Assert.Greater(veloxBell.g, veloxBell.r, "Velox V2207 V3 1950KV bell should be green");
            Assert.Greater(veloxBell.g, veloxBell.b, "Velox V2207 V3 1950KV bell should be green");

            // Every catalog motor still gets its own unique printed label material.
            var labels = Motors.Select(p => PieceMaterial(Build(p.Id), "Label")).Distinct().ToArray();
            Assert.AreEqual(Motors.Length, labels.Length, "each motor carries its own printed label");
        }

        [Test]
        public void BothMn3508KvVersionsShareAFamilyLookWithOwnKvLabel()
        {
            var kv380 = Build("tmotor-mn3508-kv380");
            var kv700 = Build("tmotor-mn3508-kv700");

            foreach (var piece in new[] { "Base", "Bell", "Spokes", "Stripe", "Cap", "Shaft", "Gap", "Wire" })
                Assert.AreSame(PieceMaterial(kv380, piece), PieceMaterial(kv700, piece), $"MN3508 family {piece} material");

            foreach (var piece in new[] { "Spokes", "Stripe", "Shaft", "Gap" })
                Assert.AreSame(PieceMesh(kv380, piece), PieceMesh(kv700, piece), $"MN3508 family {piece} mesh");

            Assert.AreNotSame(PieceMaterial(kv380, "Label"), PieceMaterial(kv700, "Label"), "distinct KV print on each bell");
        }

        [Test]
        public void MotorWireSleeveColoursCarryOntoTheBenchArms()
        {
            var bench = BenchFixture.Create(created);
            var armMaterials = new HashSet<Material>();
            foreach (var motor in Motors)
            {
                Assert.IsTrue(bench.Build["motor"] == motor.Id || bench.Install("motor", motor.Id), motor.Id);
                var shelfWire = PieceMaterial(Build(motor.Id), "Wire");
                var armWires = bench.PartMounts("motor").First().GetComponentsInChildren<SkinnedMeshRenderer>()
                    .Where(r => r.name == "Wire").ToArray();
                Assert.AreEqual(3, armWires.Length, motor.Id);
                foreach (var wire in armWires)
                    Assert.AreSame(shelfWire, wire.sharedMaterial, $"{motor.Id} arm lead should match shelf wire sleeve");
                armMaterials.Add(shelfWire);
            }
            Assert.GreaterOrEqual(armMaterials.Count, 3, "arm leads keep distinct product-line sleeves");
        }

        [Test]
        public void MotorLabelsUseGameNamesAndStatorKvWithoutRealTrademarks()
        {
            var forbidden = new[] { "t-motor", "tmotor", "navigator", "velox", "mn3508", "mn4014", "air2216" };
            foreach (var part in Motors)
            {
                var (series, spec) = HangarPartModels.MotorLabelLines(part);
                Assert.IsTrue(PartCanvas.CanWrite(series), part.Id + " series");
                Assert.IsTrue(PartCanvas.CanWrite(spec), part.Id + " spec");
                string combined = $"{series} {spec}";
                Assert.That(combined, Does.Contain(part.GameBrand.ToUpperInvariant()), part.Id);
                Assert.That(spec, Does.Contain("KV"), part.Id);
                foreach (var word in forbidden)
                    Assert.That(combined.ToLowerInvariant(), Does.Not.Contain(word), $"{part.Id} leaks trademark '{word}'");
            }
        }

        [Test]
        public void MotorGeometryKeepsMountingHolesHeightsAndRetainerHardware()
        {
            foreach (var part in Motors)
            {
                var model = Build(part.Id);
                var holes = model.Cast<Transform>().Where(t => t.name == "Hole").ToArray();
                Assert.AreEqual(4, holes.Length, part.Id + " mounting holes");
                foreach (var hole in holes)
                    Assert.AreEqual(0f, hole.localPosition.y, .01f, part.Id + " hole on base plane");

                var envelope = HangarPartModels.WorldBounds(model, envelopeOnly: true);
                float expectedHeight = part.HeightMm.HasValue ? (float)part.HeightMm.Value : HangarPartModels.StatorSize(part).Value.y;
                Assert.AreEqual(0f, envelope.min.y, .05f, part.Id + " base bottom");
                Assert.AreEqual(expectedHeight, envelope.max.y, .1f, part.Id + " motor height");
                Assert.IsNotNull(model.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "Stripe"), part.Id + " accent ring");
                Assert.IsNotNull(model.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "Gap"), part.Id + " shaft retainer");
            }
        }
    }
}
