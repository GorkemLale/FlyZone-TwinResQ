using FlyZone.Drone;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public class QuadMixerTests
    {
        [TestCase(0.1f)]
        [TestCase(-0.1f)]
        public void PureYawTransfersThrustBetweenDiagonals(float yaw)
        {
            const float throttle = 0.6f;
            Vector4 m = QuadMixer.Mix(throttle, 0f, 0f, yaw);
            Assert.That(m[QuadForceModel.FrontRightCcw], Is.EqualTo(throttle + yaw));
            Assert.That(m[QuadForceModel.RearLeftCcw], Is.EqualTo(throttle + yaw));
            Assert.That(m[QuadForceModel.FrontLeftCw], Is.EqualTo(throttle - yaw));
            Assert.That(m[QuadForceModel.RearRightCw], Is.EqualTo(throttle - yaw));
            Assert.That(Vector4.Dot(m, Vector4.one), Is.EqualTo(4f * throttle).Within(1e-6f));
        }

        [TestCase(0f)]
        [TestCase(1f)]
        public void TheCollectiveMakesRoomForTiltButNotForYaw(float throttle)
        {
            Vector4 m = QuadMixer.Mix(throttle, 0.3f, 0.1f, 0.15f);
            Assert.That(m.x - m.y, Is.EqualTo(0.4f).Within(1e-6f));
            Assert.That(m.w - m.z, Is.EqualTo(0.8f).Within(1e-6f));
            Assert.That(Vector4.Dot(m, Vector4.one), Is.EqualTo(4f * Mathf.Clamp(throttle, .4f, .6f)).Within(1e-6f), "just enough for the tilt");
        }

        // Issue #137: turning lifted a light drone and dropped a heavy one.
        [Test]
        public void HoweverHardItTurnsTheTotalThrustStays([Values(.1f, .25f, .46f, .6f, .85f)] float throttle, [Values(-1f, -.4f, .4f, 1f)] float yaw)
        {
            foreach (float tilt in new[] { 0f, .05f, .1f })
            {
                Vector4 m = QuadMixer.Mix(throttle, tilt, 0f, yaw);
                Assert.That(Vector4.Dot(m, Vector4.one), Is.EqualTo(4f * throttle).Within(1e-5f), $"tilt {tilt}");
                if (tilt < .1f) Assert.That((m.x + m.y - m.z - m.w) * yaw, Is.Positive, "it still turns the right way");
            }
        }

        [Test]
        public void ExcessYawYieldsToTilt()
        {
            Vector4 m = QuadMixer.Mix(0.9f, 0.3f, 0.1f, 1f);
            Assert.That(m.x - m.y, Is.EqualTo(0.4f).Within(1e-6f));
            Assert.That(m.w - m.z, Is.EqualTo(0.8f).Within(1e-6f));
            Assert.That(m.x + m.y - m.z - m.w, Is.EqualTo(0.8f).Within(1e-6f));
        }

        [Test]
        public void CombinedCommandsStayInRange()
        {
            float[] inputs = { -1f, -0.35f, 0f, 0.2f, 1f };
            foreach (float throttle in new[] { 0f, 0.6f, 1f })
            foreach (float roll in inputs)
            foreach (float pitch in inputs)
            foreach (float yaw in inputs)
            {
                Vector4 m = QuadMixer.Mix(throttle, roll, pitch, yaw);
                for (int i = 0; i < DroneConfigMath.QuadcopterMotorCount; i++)
                    Assert.That(m[i], Is.InRange(0f, 1f));
            }
        }
    }
}
