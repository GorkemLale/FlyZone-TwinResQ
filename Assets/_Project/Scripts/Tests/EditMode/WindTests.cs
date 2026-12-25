using System.Linq;
using System.Reflection;
using FlyZone.Drone;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    /// <summary>Issue #93: wind and turbulence disturbance with a windsock.</summary>
    public sealed class WindTests
    {
        const float Dt = .02f;

        static WindSettings Steady(float speed, float from) => new WindSettings(speed, from, 0f, 5f, 0f, 0f);

        static float HeadingFrom(Vector3 wind) => Mathf.Repeat(Mathf.Atan2(-wind.x, -wind.z) * Mathf.Rad2Deg, 360f);

        [Test]
        public void StillAirSettingsGiveNoWindAndNoForce()
        {
            var calm = new WindSettings(0f, 90f, 0f, 5f, 30f, 0f);
            Assert.IsTrue(calm.Calm);
            var model = new WindModel();
            for (float t = 0f; t < 30f; t += .37f)
                Assert.AreEqual(Vector3.zero, model.Sample(t, calm));
            Assert.AreEqual(Vector3.zero, WindModel.DragForce(Vector3.zero, 3f, .2f));
            Assert.AreEqual(Vector3.zero, WindModel.DragForce(Vector3.right, 3f, 0f), "no drag, no push");
            Assert.AreEqual(Vector3.zero, WindModel.DragForce(Vector3.right, 0f, .2f));
            Assert.AreEqual(Vector3.zero, model.Sample(float.NaN, Steady(2f, 0f)));
        }

        [Test]
        public void TheMeanWindBlowsAwayFromItsFromDirection()
        {
            var model = new WindModel();
            AssertVector(new Vector3(-2f, 0f, 0f), model.Sample(3f, Steady(2f, 90f)), "from the east blows west");
            AssertVector(new Vector3(0f, 0f, -2f), model.Sample(3f, Steady(2f, 0f)), "from the north blows south");
            AssertVector(new Vector3(0f, 0f, 1.5f), model.Sample(3f, Steady(1.5f, 180f)), "from the south blows north");
        }

        [Test]
        public void GustsVarySmoothlyWithinTheirLimits()
        {
            var s = new WindSettings(3f, 90f, 1f, 5f, 20f, .4f);
            var model = new WindModel();
            float min = float.MaxValue, max = float.MinValue, largestStep = 0f;
            Vector3 previous = model.Sample(0f, s);
            for (float t = Dt; t < 300f; t += Dt)
            {
                Vector3 w = model.Sample(t, s);
                float speed = new Vector2(w.x, w.z).magnitude;
                min = Mathf.Min(min, speed);
                max = Mathf.Max(max, speed);
                Assert.That(speed, Is.InRange(2f - 1e-3f, 4f + 1e-3f), $"speed at {t:0.00}s");
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(90f, HeadingFrom(w))), Is.LessThanOrEqualTo(20f + 1e-2f), $"direction at {t:0.00}s");
                Assert.That(Mathf.Abs(w.y), Is.LessThanOrEqualTo(.4f + 1e-4f), $"vertical at {t:0.00}s");
                largestStep = Mathf.Max(largestStep, (w - previous).magnitude);
                previous = w;
            }

            Assert.Greater(max - min, 1f, "the gusts really change the speed");
            Assert.Less(largestStep, .15f, "no jumps between physics steps");
        }

        [Test]
        public void TheSameSeedGivesTheSameWind()
        {
            var s = new WindSettings(2f, 45f, 1f, 4f, 30f, .3f);
            WindModel a = new WindModel(7), b = new WindModel(7), c = new WindModel(8);
            bool differs = false;
            for (float t = 0f; t < 20f; t += .5f)
            {
                Assert.AreEqual(a.Sample(t, s), b.Sample(t, s));
                differs |= (a.Sample(t, s) - c.Sample(t, s)).sqrMagnitude > 1e-6f;
            }

            Assert.IsTrue(differs, "another seed gives other gusts");
        }

        [Test]
        public void AnIdleDroneDriftsDownwindTowardsTheWindSpeed()
        {
            // The body's own damping k slows it against still air (a = -k v); the wind force adds k w.
            const float mass = 3f, k = .2f;
            var wind = new Vector3(-2f, 0f, 0f);
            Vector3 v = Vector3.zero;
            for (float t = 0f; t < 30f; t += Dt)
            {
                Vector3 accel = WindModel.DragForce(wind, mass, k) / mass;
                v = (v + accel * Dt) * (1f / (1f + k * Dt));
            }

            Assert.Less(v.x, -1.9f, "after 30 s the drone moves almost with the air");
            Assert.Greater(v.x, -2.01f, "but never faster than the wind");
            Assert.AreEqual(0f, v.z, 1e-6f);
        }

        // Play-test of 2026-12-25: in light wind a parked drone turned by several degrees in two minutes.
        [Test]
        public void TheWindLeavesADroneAloneThatStandsWithItsMotorsOff()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var config = ScriptableObject.CreateInstance<DroneConfig>();
            var go = new GameObject("Drone", typeof(Rigidbody));
            try
            {
                config.ApplyDefaults();
                var quad = go.AddComponent<QuadBody>();
                typeof(QuadBody).GetField("config", hidden).SetValue(quad, config);
                typeof(QuadBody).GetMethod("Awake", hidden).Invoke(quad, null);
                var body = go.GetComponent<Rigidbody>();

                // What one physics step adds to the drone sideways; thrust points straight up.
                float Push(bool touching, float motors)
                {
                    typeof(QuadBody).GetProperty(nameof(QuadBody.OnGround)).SetValue(quad, touching);
                    typeof(QuadBody).GetField("touching", hidden).SetValue(quad, touching);
                    quad.SetMotorCommands(motors, motors, motors, motors);
                    Vector3 before = body.GetAccumulatedForce();
                    typeof(QuadBody).GetMethod("FixedUpdate", hidden).Invoke(quad, null);
                    Assert.AreEqual(touching, quad.OnGround);
                    Assert.Greater(quad.Wind.magnitude, .1f, "the windsock still shows the wind");
                    return Vector3.ProjectOnPlane(body.GetAccumulatedForce() - before, Vector3.up).magnitude;
                }

                Assert.AreEqual(0f, Push(touching: true, motors: 0f), 1e-6f);
                Assert.Greater(Push(touching: true, motors: .3f), .01f, "from take-off on it blows as before");
                Assert.Greater(Push(touching: false, motors: .3f), .01f);
                Assert.Greater(Push(touching: false, motors: 0f), .01f, "also on a drone that falls");
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void TheWindsockPointsDownwindAndLiftsAsTheWindGrows()
        {
            var keep = Quaternion.Euler(0f, 30f, 0f);
            Quaternion light = WindsockMath.Rotation(new Vector3(1f, 0f, 0f), 7.7f, 75f, 4f, keep, out Quaternion heading);
            AssertVector(Vector3.right, heading * Vector3.forward, "heading points downwind");
            Vector3 tail = light * Vector3.forward;
            Assert.Greater(tail.x, 0f, "the tail is downwind of the mast");
            Assert.Less(tail.y, 0f, "a light wind leaves the sock drooping");

            Quaternion strong = WindsockMath.Rotation(new Vector3(10f, 0f, 0f), 7.7f, 75f, 4f, keep, out _);
            Assert.AreEqual(-Mathf.Sin(4f * Mathf.Deg2Rad), (strong * Vector3.forward).y, 1e-4f, "a full wind holds it nearly level");
            Assert.Greater((strong * Vector3.forward).y, tail.y);

            Quaternion calm = WindsockMath.Rotation(new Vector3(0f, .3f, 0f), 7.7f, 75f, 4f, keep, out Quaternion still);
            Assert.AreEqual(0f, Quaternion.Angle(keep, still), 1e-3f, "no horizontal wind keeps the last heading");
            Assert.AreEqual(-Mathf.Sin(75f * Mathf.Deg2Rad), (calm * Vector3.forward).y, 1e-4f, "and hangs limp");

            Assert.AreEqual(0f, WindsockMath.Extension(0f, 7.7f));
            Assert.AreEqual(.5f, WindsockMath.Extension(3.85f, 7.7f), 1e-5f);
            Assert.AreEqual(1f, WindsockMath.Extension(20f, 7.7f));
            Assert.AreEqual(0f, WindsockMath.Extension(float.NaN, 7.7f));
        }

        // #110: the droop is shared along the sock like fabric.
        [Test]
        public void TheSockCurlsAlongItsJointsAndTheTailEndsAtTheFullDroop()
        {
            float sum = 0f, previous = float.MaxValue;
            for (int i = 0; i < 5; i++)
            {
                float pitch = WindsockMath.JointPitch(85f, i, 5);
                Assert.Greater(pitch, 0f);
                Assert.Less(pitch, previous, "each joint bends a little less than the one before");
                previous = pitch;
                sum += pitch;
            }
            Assert.AreEqual(85f, sum, 1e-3f, "the tail hangs at the full droop");
            Assert.AreEqual(85f * 6f / 20f, WindsockMath.JointPitch(85f, 0, 5), 1e-4f);
            Assert.AreEqual(0f, WindsockMath.JointPitch(85f, 5, 5), "outside the chain");
            Assert.AreEqual(0f, WindsockMath.JointPitch(85f, 0, 0));
            Assert.AreEqual(85f, WindsockMath.Droop(0f, 7.7f, 85f, 4f));
            Assert.AreEqual(4f, WindsockMath.Droop(20f, 7.7f, 85f, 4f));
        }

        // #110: the mast never runs through the sock, at any heading, droop or length.
        [Test]
        public void TheSockAndItsRingStayClearOfTheMast()
        {
            GameObject root = FlyZone.EditorTools.GameplaySceneBuilder.BuildWindsock(null);
            try
            {
                var windsock = root.GetComponent<Windsock>();
                Transform mast = root.transform.Find("Mast");
                float mastRadius = FlyZone.EditorTools.GameplaySceneBuilder.WindsockMastRadiusM;
                float mastTop = mast.position.y + mast.lossyScale.y;
                Transform ring = windsock.Swivel.Find("Ring");
                Assert.Greater(Horizontal(ring.position - mast.position), mastRadius + .2f, "the ring hangs clear of the mast");
                Assert.AreEqual(16, ring.childCount, "an open hoop, not a lid over the mouth");
                foreach (Transform hoop in ring)
                    Assert.Greater(Horizontal(hoop.position - mast.position), mastRadius + .2f);

                foreach (float yaw in new[] { 0f, 90f, 200f })
                foreach (float droop in new[] { 0f, 40f, 85f, 90f })
                foreach (float length in new[] { .7f, 1f })
                {
                    windsock.Swivel.rotation = Quaternion.Euler(0f, yaw, 0f);
                    windsock.Pose(droop, length);
                    for (int i = 1; i <= 5; i++)
                    {
                        Transform band = windsock.Swivel.GetComponentsInChildren<Transform>().First(t => t.name == $"Band{i}");
                        float radius = band.lossyScale.x * .5f;
                        // Sample the band's axis (a cylinder's local Y, half-length = scale.y) and its rim.
                        for (float s = -1f; s <= 1.001f; s += .25f)
                        {
                            Vector3 p = band.position + band.up * (band.lossyScale.y * s);
                            if (p.y - radius > mastTop) continue;
                            float clear = Horizontal(p - mast.position) - radius - mastRadius;
                            Assert.Greater(clear, 0f, $"Band{i} touches the mast at yaw {yaw}, droop {droop}, length {length}");
                        }
                    }
                }

                windsock.Pose(85f, .7f);
                Transform tail = windsock.Swivel.GetComponentsInChildren<Transform>().First(t => t.name == "Band5");
                Assert.Less(tail.up.y, -.9f, "limp, the tail hangs nearly straight down");
                windsock.Pose(4f, 1f);
                Assert.AreEqual(0f, tail.up.y, .1f, "in a full wind the sock is nearly level");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static float Horizontal(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        [Test]
        public void WindTunablesHaveDefaultsAndValidRanges()
        {
            var c = ScriptableObject.CreateInstance<DroneConfig>();
            try
            {
                c.ApplyDefaults();
                Assert.AreEqual(DroneConfig.DefaultWindSpeedMps, c.Wind.Speed);
                Assert.AreEqual(DroneConfig.DefaultWindFromDegrees, c.Wind.FromDegrees);
                Assert.AreEqual(DroneConfig.DefaultWindGustSpeedMps, c.Wind.GustSpeed);
                Assert.AreEqual(DroneConfig.DefaultWindGustPeriodS, c.Wind.GustPeriod);
                Assert.AreEqual(DroneConfig.DefaultWindDirectionWobbleDeg, c.Wind.DirectionWobble);
                Assert.AreEqual(DroneConfig.DefaultWindVerticalTurbulenceMps, c.Wind.VerticalTurbulence);

                c.WindSpeed = -3f;
                c.WindFromDegrees = 450f;
                c.WindGustSpeed = float.NaN;
                c.WindGustPeriod = 0f;
                c.WindDirectionWobble = 400f;
                c.WindVerticalTurbulence = -1f;
                c.ClampValues();
                Assert.AreEqual(0f, c.WindSpeed);
                Assert.AreEqual(90f, c.WindFromDegrees, 1e-4f);
                Assert.AreEqual(0f, c.WindGustSpeed);
                Assert.AreEqual(.5f, c.WindGustPeriod);
                Assert.AreEqual(180f, c.WindDirectionWobble);
                Assert.AreEqual(0f, c.WindVerticalTurbulence);
            }
            finally
            {
                Object.DestroyImmediate(c);
            }
        }

        static void AssertVector(Vector3 expected, Vector3 actual, string message)
        {
            Assert.That((expected - actual).magnitude, Is.LessThan(1e-4f), $"{message}: expected {expected}, got {actual}");
        }
    }
}
