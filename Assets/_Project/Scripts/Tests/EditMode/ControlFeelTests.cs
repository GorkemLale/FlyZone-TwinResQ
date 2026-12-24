using System;
using System.Collections.Generic;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    /// <summary>
    /// What a pilot on the keyboard feels: W climbs, turning or leaning does not, and with every key let go the drone stays
    /// where it is. Flies the whole chain (keys, hover assist, attitude controller, mixer, motor lag, rigid body, wind) at the
    /// project's 50 Hz step, from 10 m up.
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
            /// <summary>World x and z over the ground, one per step.</summary>
            public List<Vector2> Path;

            /// <summary>How far the drone gets from where it is at <paramref name="from"/> until <paramref name="to"/> (s).</summary>
            public float Wandered(float from, float to = float.PositiveInfinity)
            {
                int first = Mathf.RoundToInt(from / Dt), last = to < Path.Count * Dt ? Mathf.RoundToInt(to / Dt) : Path.Count - 1;
                float most = 0;
                for (int i = first; i <= last; i++) most = Mathf.Max(most, Vector2.Distance(Path[first], Path[i]));
                return most;
            }
        }

        /// <param name="keys">(throttle, yaw, pitch, roll) keys at a time, each -1, 0 or 1.</param>
        /// <param name="wind">How strong the wind is, as in the settings: 0 none, 1 light, 2.5 strong.</param>
        Flight Fly(float seconds, Func<float, (float w, float yaw, float pitch, float roll)> keys, bool assist = true, float wind = 0)
        {
            var hands = new KeyboardFlightKeys();
            var tuning = KeyboardTuning.Default();
            var hover = new HoverAssist();
            var air = new WindModel();
            Vector3 position = Vector3.up * Start, velocity = Vector3.zero;
            var controller = new AngleModeController();
            var attitude = Quaternion.identity;
            var rate = Vector3.zero;
            var thrust = Vector4.one * (config.HoverThrottle * config.MotorMaxThrust);
            var inertia = QuadForceModel.InertiaTensor(config);
            var f = new Flight { Highest = Start, Lowest = Start, Path = new List<Vector2> { Vector2.zero } };
            for (float t = 0; t < seconds; t += Dt)
            {
                var (w, yaw, pitch, roll) = keys(t);
                hands.Step(w, yaw, pitch, roll, Dt, in tuning);
                var command = PilotMapping.Map(config.HoverThrottle, hands.Roll, hands.Pitch, hands.Yaw, true);
                if (assist)
                    command = hover.Step(command, AltitudeHoldInput.Climb(true, hands.ThrottleKeys, 0, 0), true, position, velocity,
                        attitude, position.y, false, Dt, config);
                var motors = controller.Step(command.Throttle, command.Roll, command.Pitch, command.Yaw, attitude, rate, Dt, config);
                for (int i = 0; i < 4; i++) thrust[i] = MotorModel.Step(thrust[i], motors[i], Dt, config);
                var (force, torque) = QuadForceModel.Evaluate(thrust, config);
                rate += new Vector3(torque.x / inertia.x, torque.y / inertia.y, torque.z / inertia.z) * Dt;
                rate /= 1 + config.AngularDrag * Dt;
                attitude = (attitude * Quaternion.Euler(rate * Mathf.Rad2Deg * Dt)).normalized;
                var push = attitude * force + WindModel.DragForce(air.Sample(t, config.Wind.Scaled(wind)), config.TotalMass, config.LinearDrag);
                velocity += (push / config.TotalMass + Vector3.down * DroneConfigMath.StandardGravityMps2) * Dt;
                velocity /= 1 + config.LinearDrag * Dt;
                position += velocity * Dt;
                f.Path.Add(new Vector2(position.x, position.z));
                f.Highest = Mathf.Max(f.Highest, position.y);
                f.Lowest = Mathf.Min(f.Lowest, position.y);
                f.Heading += rate.y * Mathf.Rad2Deg * Dt;
                f.YawRate = rate.y * Mathf.Rad2Deg;
            }
            f.End = position.y;
            f.Climb = velocity.y;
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

        // The play-test of 2026-12-24: W and S had to be tapped all the time, because the drone shot up and then sank back.
        [Test]
        public void ATapOnWMovesItALittleAndItStaysThere([ValueSource(nameof(Builds))] float hover, [Values(1, -1)] int key)
        {
            Hover(hover);
            var tap = Fly(3, t => (t < .15f ? key : 0, 0, 0, 0));
            Assert.That((tap.End - Start) * key, Is.InRange(.08f, .35f), "a tap");
            var press = Fly(4, t => (t < 1 ? key : 0, 0, 0, 0));
            Assert.That((press.End - Start) * key, Is.InRange(.8f, 2.2f), "a second");
            foreach (var f in new[] { tap, press })
                Assert.That(key > 0 ? f.Highest - f.End : f.End - f.Lowest, Is.LessThan(.05f), "it does not go back after the key is let go");
        }

        // The same play-test: "I cannot stay in one place for three seconds." The wind comes from the right, so it went left.
        [Test]
        public void WithNothingPressedItStaysInItsPlaceInTheWind([ValueSource(nameof(Builds))] float hover)
        {
            Hover(hover);
            foreach (var (wind, most) in new[] { (0f, .01f), (1f, .15f), (2.5f, .35f) })
            {
                var f = Fly(20, t => (0, 0, 0, 0), wind: wind);
                Assert.That(f.Wandered(0), Is.LessThan(most), $"wind {wind}");
                Assert.That(Mathf.Max(f.Highest - Start, Start - f.Lowest), Is.LessThan(.1f), $"wind {wind}");
            }
            Assert.That(Fly(8, t => (0, 0, 0, 0), assist: false, wind: 1).Wandered(0), Is.GreaterThan(2f), "without the assist the wind takes it along");
        }

        [Test]
        public void LettingGoOfTheArrowsStopsItAndItStaysThere([ValueSource(nameof(Builds))] float hover, [Values(0, 1, 2.5f)] float wind)
        {
            Hover(hover);
            foreach (float held in new[] { .1f, .2f, 1, 3 })
            {
                var f = Fly(held + 12, t => (0, 0, t < held ? 1 : 0, t < held ? 1 : 0), wind: wind);
                var at = f.Path[Mathf.RoundToInt(held / Dt)];
                if (held >= 1) Assert.That(Mathf.Min(at.x, at.y), Is.GreaterThan(.5f), "it flies forward and to the right");
                Assert.That(f.Wandered(held + 4), Is.LessThan(.35f), $"arrows held for {held} s: it stands still four seconds later");
                if (wind == 0) Assert.That(f.Wandered(held) - Vector2.Distance(at, f.Path[f.Path.Count - 1]), Is.LessThan(.05f), $"{held} s: and it does not come back");
            }
        }

        [Test]
        public void ItKeepsItsPlaceWhileItTurnsAndClimbs([ValueSource(nameof(Builds))] float hover)
        {
            Hover(hover);
            Assert.That(Fly(12, t => (0, t < 6 ? 1 : 0, 0, 0), wind: 1).Wandered(0), Is.LessThan(.3f), "holding D");
            Assert.That(Fly(8, t => (t < 3 ? 1 : 0, 0, 0, 0), wind: 1).Wandered(0), Is.LessThan(.2f), "holding W");
        }
    }
}
