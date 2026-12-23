using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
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

        PartMount FrameMount => bench.Mounts.Single(m => m.slot == "frame");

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

        // The QA plan's MD-04: without a 4-in-1 ESC under it the controller hung 7.8 mm above the deck.
        [Test]
        public void WithoutA4In1TheFlightControllerStandsOnTheDeck(
            [Values("holybro-pixhawk-6c", "holybro-pixhawk-6x", "speedybee-f7-v3", "ardupilot-apm-2-8")] string controller, [Values(null, "tmotor-air-40a")] string esc)
        {
            Assert.IsTrue(Put("frame", SourceOne));
            Assert.IsTrue(Put("motor", "tmotor-velox-v2207-v3-kv1950"));
            Assert.IsTrue(Put("flightController", controller));
            if (esc == null) bench.Remove("esc");
            else Assert.IsTrue(Put("esc", esc));
            var mount = bench.Mounts.Single(m => m.slot == "flightController");
            float Bottom() => mount.mount.GetComponentsInChildren<Renderer>().Where(r => !r.name.Contains("Wire") && !r.name.Contains("Cable") && !r.name.Contains("Lead") && !r.name.Contains("Screw") && !r.name.Contains("Bolt"))
                .Min(r => mount.mount.parent.InverseTransformPoint(r.bounds.min).y);
            Assert.AreEqual(SourceOneSpec.DeckTop, Bottom(), .5f, "on the deck");
            Assert.IsTrue(Put("esc", "speedybee-bls-50a-4in1"));
            Assert.AreEqual(SourceOneSpec.DeckTop + HangarBenchBuilder.FpvEscHeight, Bottom(), .5f, "on the nuts of a 4-in-1 when there is one");
        }

        [Test]
        public void TheReceiverLiesWhereNothingCoversIt([Values("radiomaster-rp1-v2", "frsky-r-xsr", "tbs-crossfire-nano-rx")] string receiver)
        {
            var created = new System.Collections.Generic.List<Object>();
            try
            {
                var bench = BenchFixture.Create(created);
                foreach (var (slot, id) in new[] { ("frame", "tbs-source-one-v5"), ("motor", "tmotor-velox-v2207-v3-kv1950"), ("esc", "speedybee-bls-50a-4in1"),
                             ("flightController", "speedybee-f7-v3"), ("camera", "caddx-ratel-2"), ("receiver", receiver) })
                    Assert.IsTrue(bench.Install(slot, id), id);
                var board = BenchFixture.Box(bench.Mounts.First(m => m.slot == "receiver" && m.Shows)).Value;
                foreach (var m in bench.Mounts.Where(m => m.Shows && (m.slot == "esc" || m.slot == "flightController" || m.slot == "camera")))
                    foreach (var r in m.mount.GetComponentsInChildren<Renderer>())
                    {
                        var drone = m.mount.parent;
                        var over = new Bounds(drone.InverseTransformPoint(r.bounds.center), r.bounds.size * 1000);
                        bool covers = over.min.x < board.max.x && over.max.x > board.min.x && over.min.z < board.max.z && over.max.z > board.min.z;
                        Assert.IsFalse(covers && !r.name.Contains("Cable") && !r.name.Contains("Wire") && !r.name.Contains("Lead"), $"{m.slot}: {r.name} {over} lies over the receiver {board}");
                    }
            }
            finally
            {
                foreach (var o in created)
                    if (o) Object.DestroyImmediate(o);
            }
        }
    }
}
