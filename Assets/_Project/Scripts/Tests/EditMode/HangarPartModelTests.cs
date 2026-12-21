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
        GameObject shelf;

        [SetUp]
        public void SetUp()
        {
            parts = PartDefinitionMapper.Map(Catalog.Parse(File.ReadAllText("data/parts/catalog.json")));
            shelf = new GameObject("Shelf");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(shelf);

        [Test]
        public void EverySlotGetsAColouredMultiPartModel()
        {
            Assert.AreEqual(12, parts.Length);
            foreach (var part in parts)
            {
                var model = HangarPartModels.BuildRaw(shelf.transform, part);
                var renderers = model.GetComponentsInChildren<Renderer>();
                Assert.GreaterOrEqual(renderers.Length, 5, part.slot);
                Assert.GreaterOrEqual(renderers.Select(r => r.sharedMaterial).Distinct().Count(), 3, part.slot);
                Assert.IsFalse(model.GetComponentsInChildren<Collider>().Any(), part.slot + " has colliders");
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
                var model = HangarPartModels.BuildRaw(shelf.transform, part);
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
