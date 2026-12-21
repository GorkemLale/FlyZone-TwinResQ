using System.IO;
using System.Linq;
using FlyZone.Core.Rules;
using FlyZone.EditorTools;
using FlyZone.Hangar.Parts;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    // Issue #130: no bare metal on the battery's plug, as on a real XT60 or XT90.
    public sealed class XtConnectorTests
    {
        GameObject parent;

        [SetUp]
        public void SetUp() => parent = new GameObject("Parent");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(parent);

        static PartDefinitionData[] Parts(string slot) =>
            Catalog.Parse(File.ReadAllText("data/parts/catalog.json")).Parts.Where(p => p.Slot == slot).Select(HangarBenchBuilder.Data).ToArray();

        static string[] Batteries() => Parts("battery").Select(p => p.id).ToArray();

        Transform Battery(string id) => HangarPartModels.BuildRaw(parent.transform, Parts("battery").Single(p => p.id == id));

        Transform EscBoard()
        {
            var data = Parts("esc").Single(p => p.id == "speedybee-bls-50a-4in1");
            data.slot = HangarPartModels.EscStackModel;
            return HangarPartModels.BuildRaw(parent.transform, data);
        }

        static Transform Plug(Transform model, string name) => model.GetComponentsInChildren<Transform>().Single(t => t.name == name);

        // Bounds of the named pieces in the plug's own axes: +Y is the way it opens, X its width.
        static Bounds Own(Transform plug, params string[] names)
        {
            Bounds? all = null;
            foreach (var f in plug.GetComponentsInChildren<MeshFilter>().Where(f => names.Contains(f.name)))
            foreach (var v in f.sharedMesh.vertices)
            {
                var p = plug.InverseTransformPoint(f.transform.TransformPoint(v));
                if (all is Bounds b) { b.Encapsulate(p); all = b; } else all = new Bounds(p, Vector3.zero);
            }
            Assert.IsTrue(all.HasValue, string.Join(",", names));
            return all.Value;
        }

        static void Inside(Bounds metal, Bounds plastic, string what)
        {
            Assert.Less(metal.max.y, plastic.max.y - .2f, what + ": ends short of the plastic");
            Assert.Greater(metal.min.x, plastic.min.x + .3f, what);
            Assert.Less(metal.max.x, plastic.max.x - .3f, what);
            Assert.Greater(metal.min.z, plastic.min.z + .3f, what);
            Assert.Less(metal.max.z, plastic.max.z - .3f, what);
        }

        [TestCaseSource(nameof(Batteries))]
        public void ABatterysSocketsAreInsideThePlastic(string id)
        {
            var model = Battery(id);
            Assert.IsFalse(model.GetComponentsInChildren<Transform>().Any(t => t.name == "Pin"), "a pack has no pins to short");
            var plug = Plug(model, "XtFemale");
            Inside(Own(plug, "Socket"), Own(plug, "Nose"), id);
        }

        [Test]
        public void TheDronesPinsStandInAShroud()
        {
            var plug = Plug(EscBoard(), "XtMale");
            Inside(Own(plug, "Pin"), Own(plug, "Shroud"), "4-in-1 ESC");
        }

        [TestCaseSource(nameof(Batteries))]
        public void ThePlugHasItsRealSizeOnEveryPack(string id)
        {
            var plastic = Own(Plug(Battery(id), "XtFemale"), "Housing", "Nose", "Cover");
            bool xt90 = id == "tattu-10000mah-6s-25c";
            Assert.AreEqual(xt90 ? 21.3f : 15.735f, plastic.size.x, .05f);
            Assert.AreEqual(xt90 ? 30.5f : 15.875f, plastic.size.y, .3f);
            Assert.AreEqual(Vector3.one, Plug(parent.transform.GetChild(0), "XtFemale").lossyScale);
        }

        [Test]
        public void RedGoesToTheStraightSideOnBothHalves()
        {
            foreach (var (model, name, red, black) in new[] { (Battery("tattu-5200mah-4s-35c"), "XtFemale", "LeadRed", "LeadBlack"), (EscBoard(), "XtMale", "PowerRed", "PowerBlack") })
            {
                var plug = Plug(model, name);
                // The straight end of the outline is at -x: full thickness there, narrow at the pointed end.
                var housing = plug.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Housing").sharedMesh.vertices;
                float Thickness(float x) => housing.Where(v => Mathf.Abs(v.x - x) < .4f).Max(v => v.z) * 2;
                Assert.Greater(Thickness(housing.Min(v => v.x)), 2 * Thickness(housing.Max(v => v.x)));
                float EndsAt(string wire)
                {
                    var f = model.GetComponentsInChildren<MeshFilter>().Single(m => m.name == wire);
                    var points = f.sharedMesh.vertices.Select(v => plug.InverseTransformPoint(f.transform.TransformPoint(v))).ToArray();
                    float end = points.Max(p => p.y);
                    var tip = points.Where(p => p.y > end - 2).Select(p => p.x).ToArray();
                    return (tip.Min() + tip.Max()) / 2;
                }
                Assert.Less(EndsAt(red), -2, name);
                Assert.Greater(EndsAt(black), 2, name);
            }
        }
    }
}
