using System;
using FlyZone.Core;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public class WaypointPathTests
    {
        [Test]
        public void Advance_InterpolatesDescentWithSignedVelocity()
        {
            var path = new WaypointPath(new[] { Vector3.up * 4f, Vector3.right * 3f }, Vector3.zero);

            path.Advance(0.5f, 5f);

            Assert.That(path.Position, Is.EqualTo(new Vector3(1.5f, 2f, 0f)));
            Assert.That(path.AltitudeAgl, Is.EqualTo(2f));
            Assert.That(path.Velocity, Is.EqualTo(new Vector3(3f, -4f, 0f)));
            Assert.That(path.Velocity.magnitude, Is.EqualTo(5f));
        }

        [Test]
        public void Advance_CarriesDistanceThroughDuplicateAndCornerThenStops()
        {
            var end = Vector3.right + Vector3.forward * 3f;
            var path = new WaypointPath(new[] { Vector3.zero, Vector3.right, Vector3.right, end }, Vector3.zero);

            path.Advance(1f, 2f);
            Assert.That(path.Position, Is.EqualTo(Vector3.right + Vector3.forward));
            Assert.That(path.Velocity, Is.EqualTo(Vector3.forward * 2f));
            Assert.That(path.Complete, Is.False);

            path.Advance(5f, 2f);
            Assert.That(path.Position, Is.EqualTo(end));
            Assert.That(path.Velocity, Is.EqualTo(Vector3.zero));
            Assert.That(path.Complete, Is.True);
        }
    }

    public class MockDroneTests
    {
        MockDrone _drone;
        int _landings;
        int _crashes;

        [SetUp]
        public void SetUp()
        {
            _drone = new GameObject().AddComponent<MockDrone>();
            _landings = _crashes = 0;
            IDroneTelemetry telemetry = _drone;
            telemetry.Landed += () => _landings++;
            telemetry.Crashed += () => _crashes++;
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_drone.gameObject);

        [TestCase(0f, 1)]
        [TestCase(0.05f, 1)]
        [TestCase(0.051f, 0)]
        public void Landing_RequiresFinalWaypointAndLowAltitude(float height, int expected)
        {
            var end = Vector3.right + Vector3.up * height;
            _drone.StartPath(new[] { Vector3.up, Vector3.zero, end }, 1f);
            _drone.Advance(1f);
            Assert.That(_landings, Is.Zero);

            _drone.Advance(2f);
            Assert.That(_drone.Position, Is.EqualTo(end));
            Assert.That(_drone.AltitudeAgl, Is.EqualTo(height));
            Assert.That(((IDroneTelemetry)_drone).OnGround, Is.EqualTo(expected == 1), "the mock touches the ground where its path does");
            Assert.That(_landings, Is.EqualTo(expected));

            _drone.Advance(1f);
            Assert.That(_landings, Is.EqualTo(expected));
            Assert.That(_crashes, Is.Zero);
        }

        [TestCase(0f, 1)]
        [TestCase(0.05f, 1)]
        [TestCase(0.051f, 0)]
        public void SingleWaypoint_IsCompleteAndLandsOnlyNearGround(float height, int expected)
        {
            var point = Vector3.up * height;
            _drone.StartPath(new[] { point }, 1f);

            _drone.Advance(1f);
            _drone.Advance(1f);

            Assert.That(_drone.Position, Is.EqualTo(point));
            Assert.That(_drone.Velocity, Is.EqualTo(Vector3.zero));
            Assert.That(_landings, Is.EqualTo(expected));
            Assert.That(_crashes, Is.Zero);
        }

        [Test]
        public void EmptyPath_PreservesPositionWithoutLanding()
        {
            _drone.transform.position = Vector3.right;
            _drone.StartPath(Array.Empty<Vector3>(), 1f);
            _drone.Advance(1f);
            Assert.That(_drone.Position, Is.EqualTo(Vector3.right));
            Assert.That(_landings, Is.Zero);
            Assert.That(_crashes, Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ManualTrigger_EndsFlightOnce(bool crash)
        {
            _drone.StartPath(new[] { Vector3.up, Vector3.zero }, 1f);
            _drone.Advance(0.5f);
            Assert.That(_drone.Velocity, Is.EqualTo(Vector3.down));
            Assert.That(_crashes, Is.Zero);

            if (crash) _drone.TriggerCrash();
            else _drone.TriggerLanding();

            _drone.TriggerCrash();
            _drone.TriggerLanding();
            _drone.Advance(1f);
            Assert.That(_crashes, Is.EqualTo(crash ? 1 : 0));
            Assert.That(_landings, Is.EqualTo(crash ? 0 : 1));
            Assert.That(_drone.Position, Is.EqualTo(Vector3.up * 0.5f));
            Assert.That(_drone.Velocity, Is.EqualTo(Vector3.zero));
        }
    }
}
