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

            float small = BenchFocusMath.OrthoSize(gnss, rotation, 16f / 9f, 2.2f, .09f, .35f);
            float big = BenchFocusMath.OrthoSize(lidar, rotation, 16f / 9f, 2.2f, .09f, .35f);
            Assert.AreEqual(.09f, small, 1e-4f, "a tiny part keeps some context");
            Assert.Greater(big, small);
            Assert.Less(big, .35f, "closer than the whole-drone view");
            Assert.AreEqual(.35f, BenchFocusMath.OrthoSize(new Bounds(Vector3.zero, Vector3.one), rotation, 16f / 9f, 2.2f, .09f, .35f));

            // Padding 1 frames the part exactly: its half-height on a wide screen, its half-width ÷ aspect on a square one.
            var box = new Bounds(Vector3.zero, new Vector3(.2f, .1f, .2f));
            Assert.AreEqual(.05f, BenchFocusMath.OrthoSize(box, Quaternion.identity, 4f, 1f, 0f, 1f), 1e-4f);
            Assert.AreEqual(.1f, BenchFocusMath.OrthoSize(box, Quaternion.identity, 1f, 1f, 0f, 1f), 1e-4f);

            Vector3 at = BenchFocusMath.Position(lidar, rotation, 3f);
            Assert.AreEqual(3f, Vector3.Distance(at, lidar.center), 1e-4f);
            Assert.Greater(Vector3.Dot(rotation * Vector3.forward, lidar.center - at), 0f, "it looks at the part");
        }

        [Test]
        public void APopSwellsAndSettlesBackToItsSize()
        {
            Assert.AreEqual(1f, BenchFocusMath.PopScale(-.1f, .5f, 1.2f));
            Assert.AreEqual(1.2f, BenchFocusMath.PopScale(.25f, .5f, 1.2f), 1e-4f);
            Assert.Greater(BenchFocusMath.PopScale(.1f, .5f, 1.2f), 1f);
            Assert.AreEqual(1f, BenchFocusMath.PopScale(.5f, .5f, 1.2f));
            Assert.AreEqual(1f, BenchFocusMath.PopScale(.2f, 0f, 1.2f));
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
        public void TheBenchViewIsCloserThanBeforeButStillFitsAMissionDrone()
        {
            Assert.Less(HangarBenchBuilder.BenchViewSize, .46f);
            // The view shows 2 × size vertically; a ZD550 with LiDAR on top and a gimbal below stands about 0.5 m.
            Assert.Greater(HangarBenchBuilder.BenchViewSize * 2f, .55f);
        }
    }
}
