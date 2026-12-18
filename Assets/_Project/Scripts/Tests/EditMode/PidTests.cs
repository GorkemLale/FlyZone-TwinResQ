using FlyZone.Drone;
using NUnit.Framework;

namespace FlyZone.Tests.EditMode
{
    public class PidTests
    {
        [Test]
        public void ProportionalResponseUsesSignedErrorAndOutputLimit()
        {
            var pid = new Pid();
            var gains = new PidGains(2f, 0f, 0f);
            Assert.That(pid.Step(3f, 2f, 1f, gains, 3f), Is.EqualTo(2f));
            Assert.That(pid.Step(0f, 2f, 1f, gains, 3f), Is.EqualTo(-3f));
            Assert.That(pid.Step(4f, 2f, 1f, gains, 3f), Is.EqualTo(3f));
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void IntegralStopsAtClampAndReversesImmediately(float sign)
        {
            var pid = new Pid();
            var gains = new PidGains(0f, 2f, 0f, 1f);
            for (int i = 0; i < 100; i++)
                pid.Step(sign, 0f, 0.25f, gains, 10f);
            Assert.That(pid.Step(0f, 0f, 1f, gains, 10f), Is.EqualTo(sign));
            Assert.That(pid.Step(-sign, 0f, 0.25f, gains, 10f), Is.EqualTo(sign * 0.5f));
            pid.Reset();
            Assert.That(pid.Step(0f, 0f, 1f, gains, 10f), Is.Zero);
        }

        [Test]
        public void DerivativeOpposesMeasurementChangeAndIgnoresSetpointStep()
        {
            var pid = new Pid();
            var gains = new PidGains(0f, 0f, 2f);
            Assert.That(pid.Step(0f, 1f, 0.5f, gains, 10f), Is.Zero);
            Assert.That(pid.Step(5f, 1f, 0.5f, gains, 10f), Is.Zero);
            Assert.That(pid.Step(5f, 2f, 0.5f, gains, 10f), Is.EqualTo(-4f));
            pid.Reset();
            Assert.That(pid.Step(5f, 3f, 0.5f, gains, 10f), Is.Zero);
        }
    }
}
