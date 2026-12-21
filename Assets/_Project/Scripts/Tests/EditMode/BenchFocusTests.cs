using System.Collections.Generic;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    /// <summary>The bench shows a newly installed part up close, and the drone fills the bench view.</summary>
    public sealed class BenchFocusTests
    {
        readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void TheQueueKeepsEachNewSlotOnceNewestLastAndEmptiesWhenTaken()
        {
            var queue = new BenchFocusQueue();
            queue.Add("motor");
            queue.Add("gnss");
            queue.Add("motor");
            queue.Add(null);
            CollectionAssert.AreEqual(new[] { "gnss", "motor" }, queue.Take());
            CollectionAssert.IsEmpty(queue.Take());
        }

        [Test]
        public void TheCloseUpFitsThePartWithRoomAndStaysBetweenItsLimits()
        {
            var rotation = Quaternion.Euler(24, -28, 0);
            var gnss = new Bounds(new Vector3(0, 1, 0), new Vector3(.06f, .02f, .06f));
            var lidar = new Bounds(new Vector3(0, 1, 0), new Vector3(.12f, .08f, .12f));

            float small = BenchFocusMath.HalfHeight(gnss, rotation, 16f / 9f, 2.2f, .09f, .35f);
            float big = BenchFocusMath.HalfHeight(lidar, rotation, 16f / 9f, 2.2f, .09f, .35f);
            Assert.AreEqual(.09f, small, 1e-4f, "a tiny part keeps some context");
            Assert.Greater(big, small);
            Assert.Less(big, .35f, "closer than the whole-drone view");
            Assert.AreEqual(.35f, BenchFocusMath.HalfHeight(new Bounds(Vector3.zero, Vector3.one), rotation, 16f / 9f, 2.2f, .09f, .35f));

            // Padding 1 frames the part exactly: its half-height on a wide screen, its half-width ÷ aspect on a square one.
            var box = new Bounds(Vector3.zero, new Vector3(.2f, .1f, .2f));
            Assert.AreEqual(.05f, BenchFocusMath.HalfHeight(box, Quaternion.identity, 4f, 1f, 0f, 1f), 1e-4f);
            Assert.AreEqual(.1f, BenchFocusMath.HalfHeight(box, Quaternion.identity, 1f, 1f, 0f, 1f), 1e-4f);

            Vector3 at = BenchFocusMath.Position(lidar, rotation, 3f);
            Assert.AreEqual(3f, Vector3.Distance(at, lidar.center), 1e-4f);
            Assert.Greater(Vector3.Dot(rotation * Vector3.forward, lidar.center - at), 0f, "it looks at the part");
        }

        [Test]
        public void TheBenchSaysWhichPartWentOnAndWhereItShows()
        {
            AssemblyBench bench = BenchFixture.Create(created);
            var installed = new List<string>();
            bench.Installed += installed.Add;

            Assert.IsNull(bench.PartBounds("gnss"), "nothing shows before it is installed");
            Assert.IsTrue(bench.Install("gnss", "holybro-m10-gps-v2"));
            Assert.IsFalse(bench.Install("gnss", "holybro-m10-gps-v2"), "the same part again changes nothing");
            Assert.IsTrue(bench.Install("motor", "tmotor-mn3508-kv380"));
            Assert.IsTrue(bench.Remove("gnss"));
            CollectionAssert.AreEqual(new[] { "gnss", "motor" }, installed, "removing is not installing");

            Assert.AreEqual(4, bench.PartMounts("motor").Length, "four motors");
            Bounds motors = bench.PartBounds("motor").Value;
            Assert.Greater(motors.size.x, .3f, "the four motors span the frame");
            Assert.IsNull(bench.PartBounds("gnss"));
        }

        [Test]
        public void TheCloseUpStandsWhereItsPictureIsTheWantedHeight()
        {
            float distance = BenchFocusMath.Distance(.1f, BenchFocusMath.FieldOfView);
            Assert.AreEqual(BenchFocusMath.FieldOfView, BenchFocusMath.FieldOfViewAt(.1f, distance), .01f);
            Assert.AreEqual(62, BenchFocusMath.FieldOfViewAt(1, .2f), "never a fish-eye");
        }

        [Test]
        public void TheBenchViewShowsTheWholeDroneAndTheShelvesAboveIt()
        {
            float Up(Vector3 at)
            {
                var v = Quaternion.Inverse(HangarBenchBuilder.ViewTurn) * (at - HangarBenchBuilder.ViewAt);
                return v.y / v.z / Mathf.Tan(HangarBenchBuilder.ViewAngle * Mathf.Deg2Rad / 2); // -1 bottom, 1 top of the picture
            }
            const float top = HangarBenchBuilder.TableHeight;
            Assert.Greater(Up(new Vector3(0, top, -.35f)), -1, "the table in front of the drone");
            Assert.Less(Up(new Vector3(0, GarageBuilder.Boards[^1], GarageBuilder.ShelfFrontZ)), 1, "the top shelf");
            // A ZD550 with its GNSS mast stands about 0.45 m; behind it only the pegboard is hidden, not a shelf.
            Assert.Less(Up(new Vector3(0, top + .45f, 0)), Up(new Vector3(0, GarageBuilder.Boards[1], GarageBuilder.ShelfFrontZ)));
        }
    }
}
