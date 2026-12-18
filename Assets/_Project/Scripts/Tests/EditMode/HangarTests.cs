using System.Linq;
using FlyZone.EditorTools;
using FlyZone.Hangar.Parts;
using FlyZone.Hangar.Stands;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public class HangarTests
    {
        [Test]
        public void Layout_RepeatsWithTwelveDistinctPositionsAndClearCenter()
        {
            var first = HangarSceneBuilder.Layout(12);
            CollectionAssert.AreEqual(first, HangarSceneBuilder.Layout(12));
            Assert.That(first.Distinct().Count(), Is.EqualTo(12));
            Assert.That(first.All(p => Mathf.Abs(p.z) >= 2), Is.True);
        }

        [Test]
        public void Step_IntegratesEaseInAcrossFrameBoundaries()
        {
            var settings = new TurntableSettings { degreesPerSecond = 60, easeInSeconds = 2 };
            Assert.That(TurntableMotion.Step(settings, 0, 1), Is.EqualTo(15));
            Assert.That(TurntableMotion.Step(settings, 1, 2), Is.EqualTo(105));
            Assert.That(TurntableMotion.Step(settings, 0, 3), Is.EqualTo(120));
            settings.easeInSeconds = 0;
            Assert.That(TurntableMotion.Step(settings, 0, .5f), Is.EqualTo(30));
        }

        sealed class FakeSource : IRaycastSource
        {
            public PartStand target;
            public PartStand Hit(Ray ray) => target;
        }

        [Test]
        public void Pointer_HighlightsOnHoverAndSelectsOnlyOnHitPress()
        {
            var root = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var part = ScriptableObject.CreateInstance<PartDefinition>();
            var highlight = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            try
            {
                var selection = root.AddComponent<StandSelection>();
                var rim = root.GetComponent<MeshRenderer>();
                var normal = rim.sharedMaterial;
                var table = root.AddComponent<Turntable>();
                var stand = root.AddComponent<PartStand>();
                stand.Configure(part, table, rim, highlight);
                var source = new FakeSource { target = stand };
                int calls = 0;
                selection.StandSelected += value =>
                {
                    Assert.That(value, Is.SameAs(part));
                    calls++;
                };

                selection.Process(source, default, false);
                Assert.That(rim.sharedMaterial, Is.SameAs(highlight));
                Assert.That(table.enabled, Is.False);
                Assert.That(calls, Is.Zero);

                selection.CanSelect = () => false;
                selection.Process(source, default, true);
                Assert.That(table.enabled, Is.False);
                Assert.That(calls, Is.Zero);

                selection.CanSelect = () => true;
                selection.Process(source, default, true);
                Assert.That(table.enabled, Is.True);
                Assert.That(calls, Is.EqualTo(1));
                source.target = null;
                selection.Process(source, default, true);
                Assert.That(rim.sharedMaterial, Is.SameAs(normal));
                Assert.That(calls, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(highlight);
                Object.DestroyImmediate(part);
            }
        }
    }
}
