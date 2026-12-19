using FlyZone.Drone;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    // Issue #102: the rate gains were tuned on the ZD550; a light, short-armed FPV build must not oscillate or climb away.
    public sealed class RateGainScaleTests
    {
        DroneConfig config;

        [SetUp]
        public void SetUp()
        {
            config = ScriptableObject.CreateInstance<DroneConfig>();
            config.ApplyDefaults();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(config);

        // A 5-inch FPV quad: 226 mm wheelbase (TBS Source One V5), about 0.65 kg flying, about 1.4 kgf per motor.
        // Illustrative numbers for the test, not catalog data.
        void MakeFiveInch()
        {
            config.TotalMass = 0.65f;
            config.ArmLength = 0.113f;
            config.MotorMaxThrust = 1.4f * DroneConfigMath.StandardGravityMps2;
        }

        [Test]
        public void TheDroneTheGainsWereTunedOnKeepsThemUnchanged()
        {
            Assert.AreEqual(1f, config.RollPitchRateGainScale, 1e-6f);
            Assert.AreEqual(1f, config.YawRateGainScale, 1e-6f);
        }

        [Test]
        public void TheScaleFollowsTurningAuthority()
        {
            config.ArmLength = DroneConfig.DefaultArmLengthM / 2;
            Assert.AreEqual(.5f, config.RollPitchRateGainScale, 1e-4f, "half the arm: torque halves, inertia quarters");
            Assert.AreEqual(.25f, config.YawRateGainScale, 1e-4f, "yaw torque does not grow with the arm");
            config.ArmLength = DroneConfig.DefaultArmLengthM;
            config.MotorMaxThrust = DroneConfig.DefaultMotorMaxThrustN * 2;
            Assert.AreEqual(.5f, config.RollPitchRateGainScale, 1e-4f);
            config.TotalMass = DroneConfig.DefaultTotalMassKg * 4;
            Assert.AreEqual(2f, config.RollPitchRateGainScale, 1e-4f, "twice as sluggish needs twice the output");
            config.ScaleRateGains = false;
            Assert.AreEqual(1f, config.RollPitchRateGainScale);
            Assert.AreEqual(1f, config.YawRateGainScale);
        }

        [Test]
        public void NonsenseInputsLeaveTheGainsAlone()
        {
            Assert.AreEqual(1f, DroneConfigMath.RateGainScale(0, .1f, 10, 3, .275f, 12, 1));
            Assert.AreEqual(1f, DroneConfigMath.RateGainScale(float.NaN, .1f, 10, 3, .275f, 12, 1));
            Assert.AreEqual(DroneConfigMath.MaxRateGainScale, DroneConfigMath.RateGainScale(1e6f, 1, 1, 1, 1, 1, 1));
            Assert.AreEqual(DroneConfigMath.MinRateGainScale, DroneConfigMath.RateGainScale(1e-6f, 1, 1e6f, 1, 1, 1, 1));
        }

        // Rigid-body roll/pitch/yaw and vertical motion with the real controller, mixer, motor lag and force model,
        // at the project's 50 Hz physics step. Starts tilted 10° in roll and 5° in pitch at hover throttle with
        // centred sticks; returns the tilt and climb rate at the end and the largest tilt after the first second.
        (float tilt, float climb, float lateTiltPeak) Fly(float seconds)
        {
            const float dt = .02f;
            var controller = new AngleModeController();
            var attitude = Quaternion.Euler(5f, 0f, 10f);
            var rate = Vector3.zero;
            var thrust = Vector4.one * (config.HoverThrottle * config.MotorMaxThrust);
            float climb = 0, lateTiltPeak = 0;
            var inertia = QuadForceModel.InertiaTensor(config);
            for (float t = 0; t < seconds; t += dt)
            {
                var command = controller.Step(config.HoverThrottle, 0, 0, 0, attitude, rate, dt, config);
                for (int i = 0; i < 4; i++) thrust[i] = MotorModel.Step(thrust[i], command[i], dt, config);
                var (force, torque) = QuadForceModel.Evaluate(thrust, config);
                rate += new Vector3(torque.x / inertia.x, torque.y / inertia.y, torque.z / inertia.z) * dt;
                rate /= 1 + config.AngularDrag * dt;
                attitude = (attitude * Quaternion.Euler(rate * Mathf.Rad2Deg * dt)).normalized;
                float up = (attitude * Vector3.up).y;
                climb += (force.y * up / config.TotalMass - DroneConfigMath.StandardGravityMps2) * dt;
                climb /= 1 + config.LinearDrag * dt;
                float tilt = Vector3.Angle(attitude * Vector3.up, Vector3.up);
                if (t > 1f) lateTiltPeak = Mathf.Max(lateTiltPeak, tilt);
                if (float.IsNaN(tilt)) return (float.NaN, float.NaN, float.NaN);
            }
            return (Vector3.Angle(attitude * Vector3.up, Vector3.up), climb, lateTiltPeak);
        }

        [Test]
        public void TheZd550LevelsItselfAsBefore()
        {
            var (tilt, climb, _) = Fly(4f);
            Assert.Less(tilt, 1f);
            Assert.Less(Mathf.Abs(climb), .3f);
        }

        [Test]
        public void AFiveInchBuildLevelsItselfWithoutClimbingAway()
        {
            MakeFiveInch();
            var (tilt, climb, late) = Fly(4f);
            Assert.Less(tilt, 1f, "level after 4 s");
            Assert.Less(late, 3f, "no oscillation after the first second");
            Assert.Less(Mathf.Abs(climb), .3f, "the collective stays at hover");
        }

        [Test]
        public void WithoutScalingTheSameBuildDoesNotSettle()
        {
            MakeFiveInch();
            config.ScaleRateGains = false;
            var (tilt, climb, late) = Fly(4f);
            Assert.IsTrue(float.IsNaN(tilt) || late > 3f || Mathf.Abs(climb) > .3f,
                $"the ZD550 gains on a 5-inch should misbehave (tilt {tilt:0.0}°, late peak {late:0.0}°, climb {climb:0.00} m/s)");
        }
    }
}
