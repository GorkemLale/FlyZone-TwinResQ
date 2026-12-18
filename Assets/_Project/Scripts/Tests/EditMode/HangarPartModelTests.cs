using System.IO;
using System.Linq;
using FlyZone.Core.Rules;
using FlyZone.EditorTools;
using FlyZone.Hangar.Parts;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public sealed class HangarPartModelTests
    {
        PartDefinitionData[] parts;
        GameObject turntable;

        [SetUp]
        public void SetUp()
        {
            parts = PartDefinitionMapper.Map(Catalog.Parse(File.ReadAllText("data/parts/catalog.json")));
            turntable = new GameObject("Turntable");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(turntable);

        [Test]
        public void EverySlotGetsAColouredMultiPartModelThatFitsTheTurntable()
        {
            Assert.AreEqual(12, parts.Length);
            foreach (var part in parts)
            {
                var bounds = HangarPartModels.Build(turntable.transform, part, .085f);
                var model = turntable.transform.Cast<Transform>().Last();
                var renderers = model.GetComponentsInChildren<Renderer>();
                Assert.GreaterOrEqual(renderers.Length, 5, part.slot);
                Assert.GreaterOrEqual(renderers.Select(r => r.sharedMaterial).Distinct().Count(), 3, part.slot);
                Assert.IsFalse(model.GetComponentsInChildren<Collider>().Any(), part.slot + " has colliders");
                Assert.LessOrEqual(Mathf.Max(bounds.size.x, bounds.size.z), 1.0f, part.slot + " is wider than the plate");
                Assert.AreEqual(.085f, bounds.min.y, 1e-3f, part.slot + " does not sit on the plate");
            }
        }

        [Test]
        public void MeasuredPartsKeepTheirCatalogProportions()
        {
            var measured = parts.Where(p => p.dimensionsMm.length.known && p.dimensionsMm.width.known &&
                p.dimensionsMm.height.known).ToArray();
            CollectionAssert.IsSupersetOf(measured.Select(p => p.slot).ToArray(),
                new[] { "motor", "battery", "flightController", "gnss", "gimbalCamera", "lidar" });
            foreach (var part in measured)
            {
                HangarPartModels.Build(turntable.transform, part, .085f);
                var model = turntable.transform.Cast<Transform>().Last();
                var size = HangarPartModels.WorldBounds(model, envelopeOnly: true).size;
                var model3 = new[] { size.x, size.y, size.z }.OrderBy(v => v).ToArray();
                var d = part.dimensionsMm;
                var real = new[] { d.length.value, d.width.value, d.height.value }.Select(v => (float)v).OrderBy(v => v).ToArray();
                for (int i = 0; i < 2; i++)
                    Assert.AreEqual(real[i] / real[2], model3[i] / model3[2], .03f, $"{part.slot} axis {i}");
            }
        }
    }
}
