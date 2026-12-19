using System.Collections.Generic;
using System.Linq;
using FlyZone.Drone;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    // Issue #101: the TBS Source One V5 is drawn as a real FPV frame (flat carbon X, no landing gear) on the bench.
    public sealed class FpvFrameBenchTests
    {
        const string SourceOne = "tbs-source-one-v5";
        readonly List<Object> created = new List<Object>();
        AssemblyBench bench;

        [SetUp]
        public void SetUp() => bench = BenchFixture.Create(created);

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        bool Put(string slot, string id) => bench.Build[slot] == id || bench.Install(slot, id);

        BenchMount FrameMount => bench.Mounts.Single(m => m.slot == "frame");

        Bounds[] FramePieces(string name) => FrameMount.mount.GetComponentsInChildren<Renderer>()
            .Where(r => r.name == name)
            .Select(r => new Bounds(FrameMount.mount.parent.InverseTransformPoint(r.bounds.center), r.bounds.size * 1000))
            .ToArray();

        void InstallSource5()
        {
            foreach (var pair in BenchInspector.DefaultBuilds.Single(b => b.tag == "source5").slots.Split(';'))
            {
                var kv = pair.Split('=');
                Assert.IsTrue(Put(kv[0], kv[1]), kv[1]);
            }
        }

        [Test]
        public void TheSourceOneHasItsOwnModelWithoutLandingGear()
        {
            Assert.IsFalse(bench.FpvLayout, "the ZD550 starts on the bench");
            Assert.IsNotEmpty(FramePieces("Leg"), "the ZD550 stands on legs");
            Assert.IsTrue(Put("frame", SourceOne));
            Assert.IsTrue(bench.FpvLayout);
            Assert.IsEmpty(FramePieces("Leg"));
            Assert.IsEmpty(FramePieces("Skid"));
            Assert.AreEqual(4, FramePieces("Arm").Length);
            Assert.AreEqual(1, FramePieces("TopPlate").Length);
            Assert.AreEqual(2, FramePieces("CameraPlate").Length);
            Assert.IsTrue(Put("frame", "readytosky-zd550"));
            Assert.IsFalse(bench.FpvLayout, "back to the ZD550 layout");
            Assert.IsNotEmpty(FramePieces("Leg"));
        }

        [Test]
        public void ItsMotorsAreAWheelbaseApartDiagonally()
        {
            Assert.IsTrue(Put("frame", SourceOne));
            var pads = FramePieces("MotorMount").Select(p => BenchFixture.Flat(p.center)).ToArray();
            Assert.AreEqual(4, pads.Length);
            float diagonal = pads.SelectMany(a => pads, (a, b) => Vector2.Distance(a, b)).Max();
            Assert.AreEqual(SourceOneSpec.Wheelbase, diagonal, 1f, "226 mm motor to motor (TBS)");
        }

        [Test]
        public void TheBatteryIsStrappedOnTheTopPlateAndTheCameraSitsInItsCage()
        {
            Assert.IsTrue(Put("frame", SourceOne));
            InstallSource5();
            var top = FramePieces("TopPlate").Single();
            var battery = BenchFixture.Box(bench.Mounts.Single(m => m.slot == "battery")).Value;
            Assert.Greater(battery.min.y, top.min.y, "above the top plate");
            Assert.Less(battery.min.y, top.max.y + 1, "resting on it, not floating");
            var camera = BenchFixture.Box(bench.Mounts.Single(m => m.slot == "camera")).Value;
            var plates = FramePieces("CameraPlate");
            float inner = plates.Min(p => Mathf.Abs(p.center.x) - p.extents.x);
            Assert.LessOrEqual(camera.extents.x, inner + .5f, "between the camera plates");
            Assert.Less(camera.center.z, plates[0].max.z, "at the front");
        }

        [Test]
        public void TheSource5BuildStandsOnItsArms()
        {
            Assert.IsTrue(Put("frame", SourceOne));
            InstallSource5();
            Assert.IsNull(bench.RestingSlot, "nothing hangs below the arms with a 4-in-1 ESC in the stack");
            Assert.AreEqual(0, bench.LiftMm, .5f);
            var stack = bench.Mounts.Single(m => m.stack);
            var deck = FramePieces("BottomPlate").Single();
            Assert.AreEqual(deck.max.y, BenchFixture.Box(stack).Value.min.y, .5f, "the 4-in-1 on the bottom plate");
            var fc = BenchFixture.Box(bench.Mounts.Single(m => m.slot == "flightController")).Value;
            Assert.Greater(fc.min.y, BenchFixture.Box(stack).Value.max.y - .5f, "the flight controller above the 4-in-1");
            Assert.Less(fc.max.y, FramePieces("TopPlate").Single().min.y, "and under the top plate");
        }
    }

    // Issue #101: flying an FPV build shows the drone with the Source One frame, on its arms instead of landing gear.
    public sealed class FpvFrameFlightTests
    {
        string path;
        GameObject drone;

        [SetUp]
        public void SetUp()
        {
            path = AssetDatabase.GenerateUniqueAssetPath("Assets/_Project/Prefabs/ZD550_FpvTest.prefab");
            drone = Object.Instantiate(DronePrefabBuilder.BuildAtPath(path));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(drone);
            AssetDatabase.DeleteAsset(path);
        }

        Transform Fpv => drone.transform.Find(DronePrefabBuilder.FpvVisualName);
        Transform Standard => drone.transform.Find(DronePrefabBuilder.VisualName);

        float LowestRenderer(Transform visual) => visual.GetComponentsInChildren<Renderer>()
            .Min(r => r.bounds.min.y) - drone.transform.position.y;

        [Test]
        public void ThePrefabCarriesAHiddenSourceOneVisual()
        {
            var frameSwitch = drone.GetComponent<FrameVisualSwitch>();
            Assert.IsNotNull(frameSwitch);
            Assert.IsTrue(frameSwitch.IsFpvFrame("tbs-source-one-v5"));
            Assert.IsFalse(frameSwitch.IsFpvFrame("readytosky-zd550"));
            Assert.IsNotNull(Fpv);
            Assert.IsFalse(Fpv.gameObject.activeSelf, "the ZD550 shows until a build says otherwise");
            Assert.IsNull(Fpv.Find(DronePrefabBuilder.LandingGearName), "an FPV frame has no landing gear");
            Assert.IsNotNull(Fpv.Find(DronePrefabBuilder.BatteryName));
            foreach (string m in DroneModelSpec.MotorNames)
            {
                var rotor = Fpv.Find($"Motor_{m}/{DronePrefabBuilder.RotorName}");
                Assert.IsNotNull(rotor, m);
                Assert.AreEqual(3, rotor.Find(DronePrefabBuilder.BladesName).childCount, "HQProp Ethix S5 is three-bladed");
            }
            float diagonal = Vector3.Distance(Fpv.Find("Motor_FR").localPosition, Fpv.Find("Motor_RL").localPosition);
            Assert.AreEqual(SourceOneSpec.Wheelbase / 1000f, diagonal, .001f, "226 mm motor to motor");
        }

        [Test]
        public void SwitchingToTheFpvFrameSwapsTheVisualSpinnerAndContactsAndKeepsTheDroneOnTheGround()
        {
            var frameSwitch = drone.GetComponent<FrameVisualSwitch>();
            var spinner = drone.GetComponent<PropSpinner>();
            drone.transform.position = new Vector3(0, DroneModelSpec.SkidBottomBelowCenterM, 0);
            // The skid foam is a little thicker than the skid (3.5 mm lower).
            Assert.AreEqual(-DroneModelSpec.SkidBottomBelowCenterM, LowestRenderer(Standard), .004f, "on its skids");

            frameSwitch.Apply(true);
            Assert.IsTrue(frameSwitch.ShowsFpv);
            Assert.IsTrue(Fpv.gameObject.activeSelf);
            Assert.IsFalse(Standard.gameObject.activeSelf);
            Assert.IsTrue(spinner.Rotors.All(r => r.IsChildOf(Fpv)), "the spinner turns the FPV props");
            Assert.IsTrue(spinner.Blades.All(b => b.transform.IsChildOf(Fpv)) && spinner.Discs.All(d => d.transform.IsChildOf(Fpv)));
            Assert.AreEqual(-DronePrefabBuilder.FpvBottomBelowCenterM, LowestRenderer(Fpv), .001f, "the arms are its lowest point");
            Assert.AreEqual(0, drone.transform.position.y - DronePrefabBuilder.FpvBottomBelowCenterM, .0005f, "still standing on the ground");
            foreach (var box in drone.GetComponents<BoxCollider>())
                Assert.AreEqual(-DronePrefabBuilder.FpvBottomBelowCenterM, box.center.y - box.size.y / 2, .001f, "contacts end at the arms");
            Assert.Less(drone.GetComponents<BoxCollider>().Max(b => b.size.x), .3f, "contacts shrink to the 5-inch");

            frameSwitch.Apply(false);
            Assert.IsTrue(Standard.gameObject.activeSelf);
            Assert.AreEqual(DroneModelSpec.SkidBottomBelowCenterM, drone.transform.position.y, .0005f, "back on its skids");
            Assert.IsTrue(spinner.Rotors.All(r => r.IsChildOf(Standard)));
        }
    }
}
