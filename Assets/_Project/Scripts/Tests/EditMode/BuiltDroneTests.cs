using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Drone;
using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    // Issue #118: the drone in the air is the one built on the bench.
    public sealed class BuiltDroneTests
    {
        const float GroundY = 2;
        readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        static Dictionary<string, string> Slots(string tag) => BenchInspector.DefaultBuilds.Single(b => b.tag == tag).slots
            .Split(';').Select(pair => pair.Split('=')).ToDictionary(kv => kv[0], kv => kv[1]);

        static IEnumerable<string> Tags => BenchInspector.DefaultBuilds.Select(b => b.tag);

        GameObject Drone(string tag = null)
        {
            var drone = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabBuilder.DefaultPrefabPath));
            created.Add(drone);
            drone.transform.position = new Vector3(0, GroundY + DroneModelSpec.SkidBottomBelowCenterM, 0);
            if (tag != null) drone.GetComponent<BuiltDroneVisual>().Show(Slots(tag));
            return drone;
        }

        static float Bottom(GameObject drone) => drone.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.y);

        [Test]
        public void WithoutABuildTheStandardDroneFlies()
        {
            var drone = Drone();
            Assert.IsNull(drone.GetComponent<BuiltDroneVisual>().View);
            Assert.IsTrue(drone.transform.Find(DronePrefabBuilder.VisualName).gameObject.activeSelf);
        }

        [TestCaseSource(nameof(Tags))]
        public void EveryPartOfTheBuildShowsAndNothingElseIsKept(string tag)
        {
            var view = Drone(tag).GetComponent<BuiltDroneVisual>().View;
            Assert.IsFalse(view.transform.parent.Find(DronePrefabBuilder.VisualName).gameObject.activeSelf);
            var build = Slots(tag);
            foreach (string slot in view.Mounts.Select(m => m.slot).Distinct())
                Assert.AreEqual(build.ContainsKey(slot), view.Mounts.Any(m => m.slot == slot && m.Shows), $"{tag}: {slot}");
            foreach (var m in view.Mounts)
                Assert.LessOrEqual(m.variants.Length, 1, "hidden models are dropped");
        }

        [TestCaseSource(nameof(Tags))]
        public void ItStandsOnThePadAndItsContactsReachTheGround(string tag)
        {
            var drone = Drone(tag);
            Assert.AreEqual(GroundY, Bottom(drone), .002f, "its lowest part is where the standard skids were");
            var boxes = drone.GetComponents<BoxCollider>();
            Assert.AreEqual(2, drone.GetComponentsInChildren<Collider>().Length, "models bring no colliders");
            float lowest = boxes.Min(b => drone.transform.TransformPoint(b.center).y - b.size.y / 2);
            Assert.AreEqual(GroundY, lowest, .002f);
            Assert.IsTrue(boxes.All(b => b.size.x > 0 && b.size.y > 0 && b.size.z > 0));
        }

        [TestCaseSource(nameof(Tags))]
        public void EachPropellerTurnsWithItsMotorAndHasADiscOfItsDiameter(string tag)
        {
            var drone = Drone(tag);
            var view = drone.GetComponent<BuiltDroneVisual>().View;
            var spinner = drone.GetComponent<PropSpinner>();
            string id = Slots(tag)["propeller"];
            float diameter = (float)view.Catalog.Parts.Single(p => p.Id == id).DiameterIn * .0254f;
            for (int i = 0; i < 4; i++)
            {
                var at = drone.transform.InverseTransformPoint(spinner.Rotors[i].position);
                var expected = DroneModelSpec.MotorPosition(i, new Vector2(at.x, at.z).magnitude);
                Assert.AreEqual(expected.x, at.x, .002f, $"rotor {i} in QuadForceModel order");
                Assert.AreEqual(expected.z, at.z, .002f);
                Assert.AreEqual(diameter, spinner.Discs[i].transform.lossyScale.x, .001f);
                Assert.IsFalse(spinner.Discs[i].activeSelf);
                Assert.Greater(spinner.Blades[i].transform.childCount, 1);
                Assert.IsTrue(spinner.Rotors[i].GetComponentsInChildren<MeshFilter>().Any(f => f.name == "Bell"), "the bell turns too");
                // The blade is pitched for the way the rotor turns: its leading edge is the high one.
                var mesh = spinner.Blades[i].GetComponentsInChildren<MeshFilter>()[0].sharedMesh;
                var highest = mesh.vertices.Where(v => v.x > diameter * 250 && v.x < diameter * 300).OrderByDescending(v => v.y).First();
                Assert.AreEqual(PropVisual.SpinSign(i) < 0, highest.z > 0, $"rotor {i} pitch");
            }
        }

        // Issue #193: a drone whose propellers went on "props out" flies with each propeller mirrored, turning the other way.
        [Test]
        public void PropsOutMirrorsEveryPropellerAndTurnsItTheOtherWay()
        {
            string tag = Tags.First();
            var drone = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabBuilder.DefaultPrefabPath));
            created.Add(drone);
            drone.GetComponent<BuiltDroneVisual>().Show(Slots(tag), propsOut: true);
            var spinner = drone.GetComponent<PropSpinner>();
            Assert.IsTrue(spinner.PropsOut);
            for (int i = 0; i < 4; i++)
            {
                Assert.Less(spinner.Rotors[i].lossyScale.x * spinner.Rotors[i].lossyScale.y * spinner.Rotors[i].lossyScale.z, 0, $"rotor {i} is mirrored");
                float before = spinner.Rotors[i].localEulerAngles.y;
                spinner.Turn(i, .6f, true, .02f);
                float turned = Mathf.DeltaAngle(before, spinner.Rotors[i].localEulerAngles.y);
                Assert.AreEqual(-PropVisual.SpinSign(i), Mathf.Sign(turned), $"rotor {i} turns the other way");
            }
        }

        [Test]
        public void ItFliesNoseFirst()
        {
            var drone = Drone("zd550-mission");
            var view = drone.GetComponent<BuiltDroneVisual>().View;
            Vector3 At(string slot) => drone.transform.InverseTransformPoint(view.Mounts.Single(m => m.slot == slot && m.Shows).mount.position);
            Assert.Greater(At("gimbalCamera").z, .03f, "the gimbal hangs at the front");
            Assert.Less(At("gnss").z, -.03f, "the GNSS mast stands at the rear");
            Assert.AreEqual(0, drone.transform.InverseTransformPoint(view.Mounts.First(m => m.slot == "motor").mount.position).y, .02f, "the arms are at the drone's centre");
        }
    }
}
