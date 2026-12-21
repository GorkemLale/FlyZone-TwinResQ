using FlyZone.Drone;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public sealed class QuadModelTests
    {
        private DroneConfig config;

        [SetUp]
        public void SetUp() => config = ScriptableObject.CreateInstance<DroneConfig>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(config);

        [TestCase(0.05f)]
        [TestCase(0.1f)]
        public void MotorReaches63PercentAfterOneTimeConstant(float tau)
        {
            config.MotorTimeConstant = tau;
            const float dt = 0.01f;
            const float command = 0.75f;
            float thrust = 0f;
            int steps = Mathf.RoundToInt(tau / dt);
            for (int i = 0; i < steps; i++)
                thrust = MotorModel.Step(thrust, command, dt, config);

            Assert.That(thrust / (command * config.MotorMaxThrust), Is.EqualTo(0.63f).Within(0.02f));
        }

        [Test]
        public void MotorClampsCommandsAndRespectsReducedMaximumImmediately()
        {
            float max = config.MotorMaxThrust;
            float dt = config.MotorTimeConstant;
            Assert.That(MotorModel.Step(0f, 2f, dt, config),
                Is.EqualTo(MotorModel.Step(0f, 1f, dt, config)));
            Assert.That(MotorModel.Step(max, -1f, dt, config),
                Is.EqualTo(MotorModel.Step(max, 0f, dt, config)));

            config.MotorMaxThrust = max / 2f;
            Assert.That(MotorModel.Step(max, 1f, dt, config), Is.EqualTo(config.MotorMaxThrust));
        }

        [Test]
        public void EqualSettledHoverCommandsBalanceWeightWithoutTorque()
        {
            float thrust = config.HoverThrottle * config.MotorMaxThrust;
            var (force, torque) = QuadForceModel.Evaluate(Vector4.one * thrust, config);
            float weight = DroneConfigMath.Weight(config.TotalMass);
            Assert.That(force.y, Is.EqualTo(weight).Within(weight * 0.01f));
            Assert.That(force.x, Is.Zero);
            Assert.That(force.z, Is.Zero);
            Assert.That(torque, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void RaisingClockwisePairProducesOnlyNegativeYaw()
        {
            var thrust = Vector4.one;
            thrust[QuadForceModel.FrontLeftCw] += 1f;
            thrust[QuadForceModel.RearRightCw] += 1f;
            var torque = QuadForceModel.Evaluate(thrust, config).torque;
            Assert.That(torque.y, Is.LessThan(0f));
            Assert.That(torque.x, Is.Zero);
            Assert.That(torque.z, Is.Zero);
        }

        [TestCase(0, -1, 1, 1)]
        [TestCase(1, 1, 1, -1)]
        [TestCase(2, -1, -1, -1)]
        [TestCase(3, 1, -1, 1)]
        public void UnitThrustMatchesPx4ArmAndSpin(int motor, int pitch, int yaw, int roll)
        {
            var thrust = Vector4.zero;
            thrust[motor] = 1f;
            config.ArmLength = 0.4f;
            config.YawTorqueCoefficient = 0.03f;
            var torque = QuadForceModel.Evaluate(thrust, config).torque;
            float offset = 0.4f / Mathf.Sqrt(2f);
            Assert.That(torque, Is.EqualTo(new Vector3(pitch * offset, yaw * 0.03f, roll * offset)));
        }

        [Test]
        public void InertiaTracksMassAndSquaredArmLength()
        {
            config.TotalMass = 2f;
            config.ArmLength = 0.5f;
            Assert.That(QuadForceModel.InertiaTensor(config), Is.EqualTo(new Vector3(0.25f, 0.5f, 0.25f)));
            config.ArmLength = 1f;
            Assert.That(QuadForceModel.InertiaTensor(config), Is.EqualTo(new Vector3(1f, 2f, 1f)));
        }
    }
}
