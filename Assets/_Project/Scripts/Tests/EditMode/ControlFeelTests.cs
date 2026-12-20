using System;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    /// <summary>
    /// What a pilot on the keyboard feels: W climbs, and turning or leaning does not. Flies the whole chain (keys,
    /// altitude hold, attitude controller, mixer, motor lag, rigid body) at the project's 50 Hz step, from 10 m up.
    /// </summary>
    public sealed class ControlFeelTests
    {
        const float Dt = .02f, Start = 10f;
        DroneConfig config;

        [SetUp]
        public void SetUp()
        {
            config = ScriptableObject.CreateInstance<DroneConfig>();
            config.ApplyDefaults();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(config);

        void Hover(float throttle) => config.MotorMaxThrust = config.TotalMass * DroneConfigMath.StandardGravityMps2 / (4 * throttle);

        struct Flight
        {
            public float Highest, Lowest, End, Climb, Heading, YawRate;
        }

        /// <param name="keys">(throttle, yaw, pitch, roll) keys at a time, each -1, 0 or 1.</param>
        Flight Fly(float seconds, Func<float, (float w, float yaw, float pitch, float roll)> keys, bool assist = true)
        {
            var hands = new KeyboardFlightKeys();
            var tuning = KeyboardTuning.Default();
            var hold = new AltitudeHold();
            var controller = new AngleModeController();
            var attitude = Quaternion.identity;
            var rate = Vector3.zero;
            float height = Start, climb = 0;
            var thrust = Vector4.one * (config.HoverThrottle * config.MotorMaxThrust);
            var inertia = QuadForceModel.InertiaTensor(config);
            var f = new Flight { Highest = Start, Lowest = Start };
            for (float t = 0; t < seconds; t += Dt)
            {
                var (w, yaw, pitch, roll) = keys(t);
                hands.Step(w, yaw, pitch, roll, Dt, in tuning);
                var up = attitude * Vector3.up;
                float throttle = assist
                    ? hold.Step(AltitudeHoldInput.Climb(true, hands.ThrottleKeys, 0, 0), height, climb, up.y, Dt, config)
                    : config.HoverThrottle;
                var command = PilotMapping.Map(throttle, hands.Roll, hands.Pitch, hands.Yaw, true);
                var motors = controller.Step(command.Throttle, command.Roll, command.Pitch, command.Yaw, attitude, rate, Dt, config);
                for (int i = 0; i < 4; i++) thrust[i] = MotorModel.Step(thrust[i], motors[i], Dt, config);
                var (force, torque) = QuadForceModel.Evaluate(thrust, config);
                rate += new Vector3(torque.x / inertia.x, torque.y / inertia.y, torque.z / inertia.z) * Dt;
                rate /= 1 + config.AngularDrag * Dt;
                attitude = (attitude * Quaternion.Euler(rate * Mathf.Rad2Deg * Dt)).normalized;
                climb += (force.y * (attitude * Vector3.up).y / config.TotalMass - DroneConfigMath.StandardGravityMps2) * Dt;
                climb /= 1 + config.LinearDrag * Dt;
                height += climb * Dt;
                f.Highest = Mathf.Max(f.Highest, height);
                f.Lowest = Mathf.Min(f.Lowest, height);
                f.Heading += rate.y * Mathf.Rad2Deg * Dt;
                f.YawRate = rate.y * Mathf.Rad2Deg;
            }
            f.End = height;
            f.Climb = climb;
            return f;
        }

        // Hover throttles of light to heavy builds.
        static readonly float[] Builds = { .25f, .46f, .6f, .7f };

        [Test]
        public void TurningLeftAndRightNeitherClimbsNorSinks([ValueSource(nameof(Builds))] float hover, [Values(true, false)] bool assist)
        {
            Hover(hover);
            var turn = Fly(4, t => (0, t < 2 ? 1 : 0, 0, 0), assist);
            Assert.That(Mathf.Max(turn.Highest - Start, Start - turn.Lowest), Is.LessThan(.1f), "holding D");
            Assert.That(turn.Heading, Is.InRange(90f, 180f), "and it does turn right");
            Assert.That(Mathf.Abs(turn.YawRate), Is.LessThan(5f), "and stops turning when the key is let go");
            var taps = Fly(6, t => (0, t < 4 ? (t % 1 < .5f ? 1 : -1) : 0, 0, 0), assist);
            Assert.That(Mathf.Max(taps.Highest - Start, Start - taps.Lowest), Is.LessThan(.1f), "tapping A and D");
        }

        [Test]
        public void LeaningKeepsTheHeightWithTheAssist([ValueSource(nameof(Builds))] float hover)
        {
            Hover(hover);
            foreach (var keys in new Func<float, (float, float, float, float)>[]
                     {
                         t => (0, 0, 0, t < 2 ? 1 : 0), t => (0, 0, t < 2 ? 1 : 0, 0),
                         t => (0, 0, 0, t < 4 ? (t % 1 < .5f ? 1 : -1) : 0), t => (0, t < 3 ? 1 : 0, t < 3 ? 1 : 0, t < 3 ? -1 : 0),
                     })
            {
                var f = Fly(6, keys);
                Assert.That(Mathf.Max(f.Highest - Start, Start - f.Lowest), Is.LessThan(.3f));
            }
        }

        [Test]
        public void WClimbsClearlyAndSComesDown([ValueSource(nameof(Builds))] float hover)
        {
            Hover(hover);
            var up = Fly(4, t => (t < 2 ? 1 : 0, 0, 0, 0));
            Assert.That(up.End - Start, Is.GreaterThan(5f), "two seconds of W");
            Assert.That(Mathf.Abs(up.Climb), Is.LessThan(.6f), "and it stops climbing");
            Assert.That(Fly(4, t => (t < 2 ? -1 : 0, 0, 0, 0)).End - Start, Is.LessThan(-2.5f), "two seconds of S");
            var both = Fly(4, t => (t < 2 ? 1 : 0, t < 2 ? 1 : 0, 0, 0));
            Assert.AreEqual(up.End, both.End, .3f, "turning at the same time changes nothing");
        }
    }
}
