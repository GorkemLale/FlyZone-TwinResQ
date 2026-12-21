using System.Linq;
using FlyZone.Core.Text;
using FlyZone.EditorTools;
using FlyZone.Hangar.Cameras;
using FlyZone.UI.Hangar;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    // Issue #182: free damped orbit and zoom in the bench view, bounded above the table, outside the drone and inside the garage.
    public sealed class BenchOrbitTests
    {
        static readonly Vector3 BenchPivot = new Vector3(0f, HangarBenchBuilder.TableHeight + .18f, 0f);
        const float MinHeight = HangarBenchBuilder.TableHeight + .08f;

        static Bounds GarageBounds()
        {
            var b = new Bounds();
            b.SetMinMax(new Vector3(-2.55f, MinHeight, -3.90f), new Vector3(2.55f, 2.40f, .62f));
            return b;
        }

        static BenchOrbit CreateBenchOrbit(Bounds? room = null) =>
            new BenchOrbit(BenchPivot, HangarBenchBuilder.ViewAt, HangarBenchBuilder.ViewTurn,
                minDistance: .50f, maxDistance: 2.80f, minPitch: -5f, maxPitch: 78f,
                minHeight: MinHeight, damping: 12f, roomBounds: room);

        [TearDown]
        public void TearDown()
        {
            Loc.Set(Language.English);
            Loc.Missing.Clear();
        }

        [Test]
        public void StartsAtTheExactDefaultBenchView()
        {
            var orbit = CreateBenchOrbit(GarageBounds());
            Assert.IsTrue(orbit.IsAtDefault);
            Assert.AreEqual(0f, Vector3.Distance(HangarBenchBuilder.ViewAt, orbit.Position), 1e-4f);
            Assert.AreEqual(0f, Quaternion.Angle(HangarBenchBuilder.ViewTurn, orbit.Rotation), 1e-3f);
        }

        [Test]
        public void OrbitAndZoomAreDampedAndConvergeSmoothly()
        {
            var orbit = CreateBenchOrbit();
            float startYaw = orbit.Yaw;
            float startPitch = orbit.Pitch;
            float startDist = orbit.Distance;

            orbit.Orbit(60f, 24f);
            orbit.ZoomSteps(3f);

            // Targets update immediately; the actual camera pose waits for Tick.
            Assert.AreEqual(startYaw, orbit.Yaw, 1e-5f);
            Assert.AreEqual(startPitch, orbit.Pitch, 1e-5f);
            Assert.AreEqual(startDist, orbit.Distance, 1e-5f);
            Assert.IsFalse(orbit.IsAtDefault);

            orbit.Tick(0f);
            Assert.AreEqual(startYaw, orbit.Yaw, 1e-5f, "zero dt moves nothing");

            orbit.Tick(.016f);
            Assert.Greater(orbit.Yaw, startYaw);
            Assert.Less(orbit.Yaw, orbit.TargetYaw, "damped, not an instant jump");
            Assert.Greater(orbit.Pitch, startPitch);
            Assert.Less(orbit.Pitch, orbit.TargetPitch);
            Assert.Less(orbit.Distance, startDist);
            Assert.Greater(orbit.Distance, orbit.TargetDistance);

            for (int i = 0; i < 150; i++) orbit.Tick(.016f);
            Assert.AreEqual(orbit.TargetYaw, orbit.Yaw, .05f);
            Assert.AreEqual(orbit.TargetPitch, orbit.Pitch, .05f);
            Assert.AreEqual(orbit.TargetDistance, orbit.Distance, .002f);
        }

        [Test]
        public void ZoomStaysWithinLimitsAndNeverEntersTheDrone()
        {
            var orbit = CreateBenchOrbit(GarageBounds());

            orbit.Zoom(-50f);
            orbit.ZoomSteps(100f);
            for (int i = 0; i < 150; i++) orbit.Tick(.016f);
            Assert.AreEqual(orbit.MinDistance, orbit.TargetDistance, 1e-5f);
            Assert.AreEqual(orbit.MinDistance, orbit.Distance, 1e-3f);
            Assert.GreaterOrEqual(Vector3.Distance(orbit.Position, orbit.Pivot), orbit.MinDistance - 1e-4f);

            // Raising min clearance (e.g. mounting larger frame/propellers) pushes the camera out safely.
            orbit.SetMinDistance(.60f);
            Assert.AreEqual(.60f, orbit.Distance, 1e-5f);
            Assert.GreaterOrEqual(Vector3.Distance(orbit.Position, orbit.Pivot), .60f - 1e-4f);

            orbit.Zoom(50f);
            orbit.ZoomSteps(-100f);
            for (int i = 0; i < 150; i++) orbit.Tick(.016f);
            Assert.AreEqual(orbit.MaxDistance, orbit.TargetDistance, 1e-5f);
            Assert.AreEqual(orbit.MaxDistance, orbit.Distance, 1e-3f);
        }

        [Test]
        public void PitchAndHeightNeverGoUnderTheBenchOrFlipOverhead()
        {
            var orbit = CreateBenchOrbit(GarageBounds());

            // Try to pitch far underneath at every zoom level.
            foreach (float targetDist in new[] { orbit.MinDistance, orbit.DefaultDistance, orbit.MaxDistance })
            {
                orbit.Zoom(targetDist - orbit.TargetDistance);
                orbit.Orbit(35f, -180f);
                for (int i = 0; i < 150; i++)
                {
                    orbit.Tick(.016f);
                    Assert.GreaterOrEqual(orbit.Position.y, MinHeight - 1e-4f, "camera must stay above the bench");
                    Assert.GreaterOrEqual(orbit.Pitch, orbit.MinPitch - 1e-4f);
                }
            }

            // Even with a flat FPV frame whose pivot sits below MinHeight, the camera stays above the table.
            var lowPivot = new BenchOrbit(new Vector3(0f, HangarBenchBuilder.TableHeight + .04f, 0f),
                HangarBenchBuilder.ViewAt, HangarBenchBuilder.ViewTurn, minHeight: MinHeight);
            lowPivot.Orbit(0f, -90f);
            for (int i = 0; i < 120; i++)
            {
                lowPivot.Tick(.016f);
                Assert.GreaterOrEqual(lowPivot.Position.y, MinHeight - 1e-4f, "flat frame camera stays above the bench");
            }

            // Pitching straight up clamps below gimbal lock.
            orbit.Orbit(0f, 300f);
            for (int i = 0; i < 150; i++) orbit.Tick(.016f);
            Assert.AreEqual(orbit.MaxPitch, orbit.TargetPitch, 1e-4f);
            Assert.LessOrEqual(orbit.Pitch, orbit.MaxPitch + 1e-4f);
        }

        [Test]
        public void RoomBoundsKeepOrbitingInsideTheGarageWallsAndCeiling()
        {
            var room = GarageBounds();
            var orbit = CreateBenchOrbit(room);

            // Orbit behind the drone (towards the shelves/back wall) and pitch high towards the ceiling.
            foreach (float yaw in new[] { 90f, 150f, 180f, -150f, -90f })
            foreach (float pitch in new[] { -5f, 15f, 45f, 78f })
            {
                orbit.SnapToDefault();
                orbit.Orbit(yaw, pitch - orbit.DefaultPitch);
                for (int i = 0; i < 150; i++) orbit.Tick(.016f);

                Assert.LessOrEqual(orbit.Position.z, room.max.z + 1e-4f, $"behind back wall at yaw={yaw}, pitch={pitch}");
                Assert.LessOrEqual(orbit.Position.y, room.max.y + 1e-4f, $"above ceiling at yaw={yaw}, pitch={pitch}");
                Assert.GreaterOrEqual(orbit.Position.y, MinHeight - 1e-4f, $"under bench at yaw={yaw}, pitch={pitch}");
                Assert.GreaterOrEqual(Vector3.Distance(orbit.Position, orbit.Pivot), orbit.MinDistance - 1e-4f,
                    $"inside drone at yaw={yaw}, pitch={pitch}");
            }
        }

        [Test]
        public void ResetReturnsSmoothlyAlongShortestYawArcAndSnapIsImmediate()
        {
            var orbit = CreateBenchOrbit(GarageBounds());

            // Spin more than a full turn (+370°) and zoom in.
            orbit.Orbit(370f, 30f);
            orbit.ZoomSteps(4f);
            for (int i = 0; i < 150; i++) orbit.Tick(.016f);
            Assert.IsFalse(orbit.IsAtDefault);

            orbit.Reset();
            Assert.IsFalse(orbit.IsAtDefault, "Reset damps smoothly rather than snapping");
            Assert.LessOrEqual(Mathf.Abs(orbit.TargetYaw - orbit.Yaw), 180.01f, "takes shortest arc back to default yaw");
            Assert.AreEqual(10f, Mathf.Abs(orbit.TargetYaw - orbit.Yaw), .2f, "370° wraps to a 10° return");

            for (int i = 0; i < 150; i++) orbit.Tick(.016f);
            Assert.IsTrue(orbit.IsAtDefault);
            Assert.AreEqual(0f, Vector3.Distance(HangarBenchBuilder.ViewAt, orbit.Position), 1e-3f);
            Assert.AreEqual(0f, Quaternion.Angle(HangarBenchBuilder.ViewTurn, orbit.Rotation), .05f);

            // SnapToDefault returns immediately without ticks.
            orbit.Orbit(-120f, 40f);
            orbit.ZoomSteps(3f);
            orbit.Tick(.2f);
            orbit.SnapToDefault();
            Assert.IsTrue(orbit.IsAtDefault);
            Assert.AreEqual(0f, Vector3.Distance(HangarBenchBuilder.ViewAt, orbit.Position), 1e-4f);
        }

        [Test]
        public void BenchKeyboardHintsShowOrbitZoomAndResetInAllThreeLanguages(
            [Values(Language.English, Language.Turkish, Language.Arabic)] Language language)
        {
            Loc.Missing.Clear();
            Loc.Set(language);

            string benchHint = BenchPanelViewModel.Controls(overview: false, atBench: true);
            string shelfHint = BenchPanelViewModel.Controls(overview: false, atBench: false);
            Assert.AreNotEqual(shelfHint, benchHint, "bench view shows the orbit/zoom/reset hint");
            StringAssert.Contains("Home", benchHint);
            StringAssert.Contains("+ −", benchHint);

            var workshopKeys = KeyList.Workshop.ToArray();
            Assert.IsTrue(workshopKeys.Any(k => k.keys == "Home"), "workshop key list includes Home");
            Assert.IsTrue(workshopKeys.Any(k => k.keys.Contains("+ −")), "workshop key list includes zoom keys");
            Assert.IsEmpty(Loc.Missing, "no missing translations: " + string.Join(", ", Loc.Missing));
        }
    }
}
