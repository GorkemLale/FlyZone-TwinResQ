using FlyZone.Drone;
using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public sealed class FlightAreaTests
    {
        const float Dt = .02f;
        DroneConfig config;

        [SetUp]
        public void SetUp()
        {
            config = ScriptableObject.CreateInstance<DroneConfig>();
            config.ApplyDefaults();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(config);

        [Test]
        public void Inside_LeavesFlightAlone()
        {
            var area = new FlightArea(TrainingFieldLayout.DroneSpawnPosition, config);
            Assert.IsFalse(area.NearEdge || area.NearCeiling || area.NeedsReset);
            Vector3 velocity = new Vector3(12f, 6f, -20f);
            Assert.AreEqual(velocity, area.Assist(velocity, Dt));
        }

        [Test]
        public void Warning_StartsAtConfiguredDistanceFromEitherLimit()
        {
            config.FenceWarningDistance = 5f;
            float edge = config.FieldHalfExtent - config.FenceWarningDistance;
            float height = config.FlightCeiling - config.FenceWarningDistance;
            var inside = new FlightArea(new Vector3(-edge + .1f, height - .1f, 0f), config);
            Assert.IsFalse(inside.NearEdge || inside.NearCeiling);
            var warning = new FlightArea(new Vector3(-edge, height, 0f), config);
            Assert.IsTrue(warning.NearEdge && warning.NearCeiling);
            Assert.IsFalse(warning.NeedsReset);
        }

        [Test]
        public void AtSide_BrakesGraduallyAndPreservesTravelAlongTheFence()
        {
            var area = new FlightArea(Vector3.forward * config.FieldHalfExtent, config);
            Vector3 speed = area.Assist(new Vector3(-3f, 1f, 5f), Dt);
            Assert.AreEqual(new Vector3(-3f, 1f, 5f - config.FenceBraking * Dt), speed);
        }

        [Test]
        public void OutsideCornerAndCeiling_ReturnsInwardAndAllowsFasterEscape()
        {
            float outside = config.FieldHalfExtent + 1f;
            var area = new FlightArea(new Vector3(-outside, config.FlightCeiling + 1f, outside), config);
            Assert.IsFalse(area.NeedsReset);
            Vector3 speed = area.Assist(Vector3.zero, Dt);
            Assert.Greater(speed.x, 0f);
            Assert.Less(speed.y, 0f);
            Assert.Less(speed.z, 0f);
            Vector3 inward = new Vector3(5f, -5f, -5f);
            Assert.AreEqual(inward, area.Assist(inward, Dt));
        }

        [Test]
        public void PersistentOvershoot_ResetsBeforeGroundEndsOrAboveCeiling()
        {
            float reset = config.FieldHalfExtent + config.FenceResetDistance;
            Assert.Less(reset, Mathf.Min(TrainingFieldLayout.GroundWidth, TrainingFieldLayout.GroundLength) / 2f);
            Assert.IsTrue(new FlightArea(Vector3.left * reset, config).NeedsReset);
            Assert.IsTrue(new FlightArea(Vector3.forward * reset, config).NeedsReset);
            float top = config.FlightCeiling + config.FenceResetDistance;
            Assert.IsTrue(new FlightArea(Vector3.up * top, config).NeedsReset);
        }

        [Test]
        public void AltitudeHold_StopsRequestingClimbAtCeiling()
        {
            var hold = new AltitudeHold();
            float throttle = hold.Step(1f, config.FlightCeiling, 0f, 1f, Dt, config);
            Assert.AreEqual(config.HoverThrottle, throttle, 1e-5f);
            hold.Step(0f, config.FlightCeiling, 1f, 1f, Dt, config);
            Assert.AreEqual(config.FlightCeiling, hold.TargetAltitude);
        }
    }
}
