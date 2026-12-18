using FlyZone.Drone;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public class AngleModeControllerTests
    {
        private DroneConfig config;
        private AngleModeController controller;

        [SetUp]
        public void SetUp()
        {
            config = ScriptableObject.CreateInstance<DroneConfig>();
            controller = new AngleModeController();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(config);

        [TestCase(1f, 0f, 0f, 2)]
        [TestCase(0f, 1f, 0f, 0)]
        [TestCase(0f, 0f, 1f, 1)]
        public void PositiveStickProducesPositiveBodyTorque(float roll, float pitch, float yaw, int axis)
        {
            Vector4 m = controller.Step(config.HoverThrottle, roll, pitch, yaw,
                Quaternion.Euler(0f, 130f, 0f), Vector3.zero, 0.005f, config);
            Vector3 torque = QuadForceModel.Evaluate(m * config.MotorMaxThrust, config).torque;
            Assert.That(torque[axis], Is.Positive);
            for (int i = 0; i < 3; i++)
                if (i != axis) Assert.That(torque[i], Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void RateLimitsAndYawStickMatchMeasuredBodyRatesWithoutHeadingHold()
        {
            config.MaxRollRate = 10f;
            config.MaxPitchRate = 20f;
            Vector3 bodyRate = new Vector3(-20f, config.MaxYawRate / 2f, 10f) * Mathf.Deg2Rad;
            Vector4 m = controller.Step(0.5f, 1f, -1f, 0.5f,
                Quaternion.Euler(0f, 90f, 0f), bodyRate, 0.005f, config);
            Assert.That((m - Vector4.one * 0.5f).magnitude, Is.LessThan(1e-5f));
        }

        [TestCase(0.005f)]
        [TestCase(0.02f)]
        public void RollDisturbanceSettlesWithinOneAndAHalfSeconds(float dt)
        {
            // Pure roll is a principal-axis rotation, so gyroscopic coupling vanishes.
            float roll = 20f;
            float rate = 0f;
            float inertia = QuadForceModel.InertiaTensor(config).z;
            Vector4 thrust = Vector4.one * (config.HoverThrottle * config.MotorMaxThrust);
            for (int step = 1; step <= Mathf.RoundToInt(2f / dt); step++)
            {
                Vector4 commands = controller.Step(config.HoverThrottle, 0f, 0f, 0f,
                    Quaternion.AngleAxis(roll, Vector3.forward), Vector3.forward * rate, dt, config);
                for (int i = 0; i < DroneConfigMath.QuadcopterMotorCount; i++)
                    thrust[i] = MotorModel.Step(thrust[i], commands[i], dt, config);

                float torque = QuadForceModel.Evaluate(thrust, config).torque.z;
                rate += torque / inertia * dt;
                rate *= Mathf.Max(0f, 1f - config.AngularDrag * dt);
                roll += rate * Mathf.Rad2Deg * dt;
                if (step >= Mathf.RoundToInt(1.5f / dt))
                    Assert.That(Mathf.Abs(roll), Is.LessThan(2f), $"At {step * dt}s");
            }
        }
    }
}
