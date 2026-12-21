using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    // Issue #83: the ZD550 stands on its real landing gear, and a gimbal hangs above the ground.
    public sealed class BenchClearanceTests
    {
        readonly List<Object> created = new List<Object>();
        readonly List<string> problems = new List<string>();
        AssemblyBench bench;

        [SetUp]
        public void SetUp()
        {
            problems.Clear();
            bench = BenchFixture.Create(created);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        bool Put(string slot, string id) => bench.Build[slot] == id || bench.Install(slot, id);
        void Expect(bool ok, string what) { if (!ok) problems.Add(what); }
        void Report() => Assert.IsEmpty(problems, $"{problems.Count} problems:\n" + string.Join("\n", problems));

        PartMount Shown(string slot) =>
            bench.Mounts.Single(m => m.slot == slot && m.mount.GetComponentsInChildren<Renderer>().Length > 0);

        IEnumerable<Part> Gimbals => bench.Catalog.Parts.Where(p => p.Slot == "gimbalCamera");

        // One piece of the frame model, in drone millimetres.
        Bounds FramePiece(string name)
        {
            var frame = bench.Mounts.Single(m => m.slot == "frame").mount;
            var r = frame.GetComponentsInChildren<Renderer>().First(x => x.name == name);
            return new Bounds(frame.parent.InverseTransformPoint(r.bounds.center), r.bounds.size * 1000);
        }

        [Test]
        public void TheZd550StandsOnItsSourcedLandingGear()
        {
            // Catalog source: "Landing gear height: 260mm", a 16 mm carbon tube and a 330 mm crossbar.
            Assert.AreEqual("readytosky-zd550", bench.Build["frame"]);
            var plate = FramePiece("BottomPlate");
            var skid = FramePiece("Skid");
            Assert.AreEqual(260, plate.min.y - skid.min.y, 1, "landing gear height under the bottom plate");
            Assert.AreEqual(16, skid.size.x, .5f, "tube diameter");
            Assert.AreEqual(330, skid.size.z, 1, "skid length");
        }

        [Test]
        public void EveryCatalogGimbalHangsAboveTheGroundOnTheZd550()
        {
            float ground = FramePiece("Skid").min.y;
            foreach (var gimbal in Gimbals)
            {
                Expect(Put("gimbalCamera", gimbal.Id), $"install {gimbal.Id}");
                float bottom = BenchFixture.Box(Shown("gimbalCamera")).Value.min.y;
                Expect(bench.RestingSlot == null && bench.LiftMm == 0, $"{gimbal.Id}: the drone rests on {bench.RestingSlot}");
                // The ZR30, the tallest (180 mm), clears the ground by about 75 mm under the dampers.
                Expect(bottom - ground > 50, $"{gimbal.Id}: {bottom - ground:0} mm above the ground");
            }
            Report();
        }

        [Test]
        public void AGimbalsCameraGrowsWithTheGimbalAndStaysInItsCatalogSize()
        {
            foreach (var gimbal in Gimbals)
            {
                Expect(Put("gimbalCamera", gimbal.Id), $"install {gimbal.Id}");
                var m = Shown("gimbalCamera");
                float ball = BenchFixture.Box(m, named: "Camera").Value.size.y;
                float arm = BenchFixture.Box(m, named: "Arm").Value.size.y;
                // The plate and clamps that hang it on the rails are the frame's, not the gimbal's.
                var body = BenchFixture.Box(m, risers: false).Value.size;
                float w = (float)gimbal.WidthMm, h = (float)gimbal.HeightMm, l = (float)gimbal.LengthMm;
                Expect(ball >= .45f * Mathf.Min(w, h), $"{gimbal.Id}: a {ball:0} mm camera on a {w}×{h} mm gimbal");
                Expect(arm <= 2 * ball, $"{gimbal.Id}: a {arm:0} mm arm holds a {ball:0} mm camera");
                Expect(body.x <= w + 1 && body.y <= h + 1 && body.z <= l + 1,
                    $"{gimbal.Id}: body {body.x:0} × {body.y:0} × {body.z:0} mm, catalog {w} × {h} × {l} mm");
            }
            Report();
        }

        [Test]
        public void TheInspectionBuildsStandOnTheirSkids()
        {
            foreach (var (tag, slots) in BenchInspector.DefaultBuilds)
            {
                foreach (var slot in bench.Build.Slots.Keys.ToArray()) bench.Remove(slot);
                foreach (var pair in slots.Split(';'))
                {
                    var kv = pair.Split('=');
                    Expect(Put(kv[0], kv[1]), $"{tag}: {kv[1]}");
                }
                Expect(bench.RestingSlot == null, $"{tag}: rests on {bench.RestingSlot}, {bench.LiftMm:0.0} mm below the skids");
            }
            Report();
        }
    }
}
