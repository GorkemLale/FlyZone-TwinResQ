using System.Collections.Generic;
using System.Reflection;
using FlyZone.Core;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    /// <summary>Issue #91: the hover assist, its hold on the height first of all.</summary>
    public sealed class AltitudeHoldTests
    {
        const float Dt = .02f;
        const float Rest = .222f; // centre height when the skids touch the ground (DroneModelSpec)

        readonly List<Object> created = new List<Object>();

        [SetUp]
        public void SetUp() => SettingsInMemory.Fresh();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        DroneConfig Config(float hoverThrottle = DroneConfig.DefaultHoverThrottle)
        {
            var c = ScriptableObject.CreateInstance<DroneConfig>();
            created.Add(c);
            c.ApplyDefaults();
            c.MotorMaxThrust = c.TotalMass * DroneConfigMath.StandardGravityMps2 / (4 * hoverThrottle);
            return c;
        }

        // A vertical-only drone: motor lag, linear damping, gravity and a ground it cannot sink into.
        sealed class Sim
        {
            readonly DroneConfig config;
            readonly AltitudeHold hold = new AltitudeHold();
            float thrust;
            public float Altitude, Speed, Throttle;
            public bool OnGround => Altitude <= Rest + 1e-4f;

            public Sim(DroneConfig config, float altitude)
            {
                this.config = config;
                Altitude = altitude;
                thrust = config.TotalMass * DroneConfigMath.StandardGravityMps2; // start at hover thrust
            }

            public void Run(float seconds, float climb, float kick = 0f)
            {
                Speed += kick;
                for (float t = 0; t < seconds - 1e-4f; t += Dt)
                {
                    Throttle = hold.Step(climb, Altitude, Speed, 1f, Dt, config, Altitude - Rest, OnGround);
                    float target = Throttle * 4 * config.MotorMaxThrust;
                    thrust += (target - thrust) * Mathf.Clamp01(Dt / config.MotorTimeConstant);
                    float accel = thrust / config.TotalMass - DroneConfigMath.StandardGravityMps2;
                    Speed = (Speed + accel * Dt) / (1 + config.LinearDrag * Dt);
                    Altitude += Speed * Dt;
                    if (Altitude <= Rest)
                    {
                        Altitude = Rest;
                        Speed = Mathf.Max(0f, Speed);
                    }
                }
            }
        }

        [Test]
        public void WithNoInputItHoldsItsHeightAndRecoversFromABump(
            [Values(.35f, DroneConfig.DefaultHoverThrottle, .8f)] float hover)
        {
            var sim = new Sim(Config(hover), 2f);
            sim.Run(3f, 0f);
            Assert.AreEqual(2f, sim.Altitude, .15f, "holds where it was let go");
            sim.Run(6f, 0f, kick: 1.2f);
            Assert.AreEqual(2f, sim.Altitude, .15f, $"back after a gust (hover {hover})");
            Assert.AreEqual(0f, sim.Speed, .05f);
        }

        [Test]
        public void UpAndDownFollowTheConfiguredRatesAndLettingGoHoldsNearThatHeight()
        {
            var config = Config();
            var sim = new Sim(config, Rest);
            sim.Run(3f, 1f);
            Assert.AreEqual(config.AltHoldMaxClimbRate, sim.Speed, .15f, "climbs at the climb rate");
            float letGo = sim.Altitude;
            sim.Run(4f, 0f);
            Assert.AreEqual(letGo, sim.Altitude, 1.2f, "settles close to where the key was released");
            Assert.AreEqual(0f, sim.Speed, .05f);

            sim.Run(1.5f, -1f);
            Assert.AreEqual(-config.AltHoldMaxDescentRate, sim.Speed, .15f, "descends at the descent rate");
            sim.Run(10f, -1f);
            Assert.AreEqual(Rest, sim.Altitude, 1e-4f, "reaches the ground");
            Assert.Less(sim.Throttle, config.HoverThrottle, "and stays down while S is held");
        }

        // Issue #188: with the throttle right down the drone lands and its motors idle; before, the assist held them
        // near hover on the ground and the drone never quite settled.
        [Test]
        public void WithTheThrottleRightDownItLandsAndTheMotorsIdle()
        {
            var config = Config();
            var sim = new Sim(config, 3f);
            sim.Run(12f, -1f);
            Assert.IsTrue(sim.OnGround, "it comes all the way down");
            float idle = AltitudeHold.IdleShare * config.HoverThrottle;
            Assert.AreEqual(idle, sim.Throttle, "on the ground with the stick down the motors idle");

            sim.Run(1f, 0f);
            Assert.AreEqual(idle, sim.Throttle, "and they still do when S is let go: near hover the wind would push it along");
            sim.Run(1f, -.5f);
            Assert.AreEqual(idle, sim.Throttle);

            sim.Run(2f, 1f);
            Assert.IsFalse(sim.OnGround, "and it takes off again straight away");
            Assert.Greater(sim.Speed, 1f);

            var hold = new AltitudeHold();
            Assert.Greater(hold.Step(-1f, Rest, -1.5f, 1f, Dt, config, 0f, onGround: true), config.HoverThrottle,
                "still sinking fast as it touches: the motors catch it");
        }

        [Test]
        public void ItStandsStillOnThePadUntilItIsToldToClimb()
        {
            var config = Config();
            var hold = new AltitudeHold();
            float Step(float climb, bool onGround, float clearance = Rest) => hold.Step(climb, clearance, 0f, 1f, Dt, config, clearance, onGround);
            Assert.Less(Step(0f, true), .5f * config.HoverThrottle, "armed on the pad, nothing pressed");
            Assert.IsTrue(hold.Landed);
            Assert.Greater(Step(.3f, true), config.HoverThrottle, "W");
            Assert.IsFalse(hold.Landed);

            Step(0f, false);
            for (float t = 0; t < 1f; t += Dt) Step(0f, true, clearance: 3f);
            Assert.IsFalse(hold.Landed, "touching a wall three metres up is not a landing");
            Step(-.5f, true);
            Assert.IsFalse(hold.Landed, "brushing the ground is not one either");
            for (float t = 0; t < 1f; t += Dt) Step(0f, true);
            Assert.IsTrue(hold.Landed, "resting on it is");
        }

        [Test]
        public void NearTheGroundItComesDownSlowly()
        {
            var config = Config();
            float Throttle(float clearance) => new AltitudeHold().Step(-1f, 20f, 0f, 1f, Dt, config, clearance);
            Assert.AreEqual(new AltitudeHold().Step(-1f, 20f, 0f, 1f, Dt, config), Throttle(10f), "full descent rate high up");
            Assert.Greater(Throttle(.3f), Throttle(1.5f));
            Assert.Greater(Throttle(1.5f), Throttle(10f));
            Assert.Less(Throttle(0f), config.HoverThrottle, "but it does come down");
        }

        [Test]
        public void ATiltedDroneGetsMoreThrottleToKeepItsLift()
        {
            var config = Config();
            float level = new AltitudeHold().Step(0f, 2f, 0f, 1f, Dt, config);
            float tilted = new AltitudeHold().Step(0f, 2f, 0f, .8f, Dt, config);
            Assert.AreEqual(config.HoverThrottle, level, 1e-4f);
            Assert.AreEqual(config.HoverThrottle / .8f, tilted, 1e-4f);
            var light = Config(.4f);
            Assert.AreEqual(.4f / .5f, new AltitudeHold().Step(0f, 2f, 0f, .1f, Dt, light), 1e-4f,
                "a hard bank is not compensated past 60°");
        }

        [Test]
        public void KeysOrTheStickAroundItsMiddleGiveTheClimbCommand()
        {
            Assert.AreEqual(1f, AltitudeHoldInput.Climb(true, 1f, 0f, .1f));
            Assert.AreEqual(-1f, AltitudeHoldInput.Climb(true, -1f, 1f, .1f));
            Assert.AreEqual(0f, AltitudeHoldInput.Climb(true, float.NaN, 1f, .1f));
            Assert.AreEqual(0f, AltitudeHoldInput.Climb(false, 0f, .5f, .1f), "the middle holds");
            Assert.AreEqual(0f, AltitudeHoldInput.Climb(false, 0f, .54f, .1f), "inside the band");
            Assert.AreEqual(1f, AltitudeHoldInput.Climb(false, 0f, 1f, .1f));
            Assert.AreEqual(-1f, AltitudeHoldInput.Climb(false, 0f, 0f, .1f));
            Assert.AreEqual((.5f - .1f) / .9f, AltitudeHoldInput.Climb(false, 0f, .75f, .1f), 1e-5f);
        }

        [Test]
        public void AHeldKeyGrowsToTheFullClimbRate()
        {
            var config = Config(.3f); // strong motors, so nothing runs into full throttle
            var assist = new HoverAssist();
            var still = PilotMapping.Map(0f, 0f, 0f, 0f, true);
            float Accel(float key, bool keys = true)
            {
                // At rest and level, the throttle above hover is the climb rate that is asked for times the gain.
                float throttle = assist.Step(still, key, keys, Vector3.up * 10f, Vector3.zero, Quaternion.identity, 10f, false, Dt, config).Throttle;
                return throttle / config.HoverThrottle - 1f;
            }

            float tap = Accel(1f), later = 0f;
            for (float t = 0; t < .3f; t += Dt) later = Accel(1f);
            Assert.Greater(tap, 0f);
            Assert.Greater(later, tap, "it grows while W is held");
            Assert.AreEqual(0f, Accel(0f), 1e-4f, "and is gone when it is let go");
            Assert.AreEqual(tap, Accel(1f), 1e-4f, "the next press starts gently again");
            Assert.Less(Accel(-1f), 0f);
            Assert.Greater(Accel(1f, keys: false), later, "a stick has positions of its own and counts in full at once");
        }

        [Test]
        public void OnTheGroundTheArrowsDoNotTipItOver()
        {
            var config = Config();
            var assist = new HoverAssist();
            var arrows = PilotMapping.Map(0f, 1f, 1f, 1f, true);
            var on = assist.Step(arrows, 0f, true, Vector3.up * Rest, Vector3.zero, Quaternion.identity, Rest, true, Dt, config);
            Assert.AreEqual((0f, 0f, 0f), (on.Roll, on.Pitch, on.Yaw));
            Assert.IsTrue(on.Armed);
            var up = assist.Step(arrows, 0f, true, Vector3.up * 3f, Vector3.zero, Quaternion.identity, 3f, false, Dt, config);
            Assert.AreEqual((arrows.Roll, arrows.Pitch, arrows.Yaw), (up.Roll, up.Pitch, up.Yaw), "in the air they fly");
            Assert.IsNull(assist.TargetPlace);
        }

        [Test]
        public void ItLeansAgainstTheDriftWhicheverWayTheNosePoints([Values(0f, 90f, 200f, 315f)] float heading, [Values(0f, 45f, 180f)] float driftTo)
        {
            var config = Config();
            var attitude = Quaternion.Euler(0f, heading, 0f);
            var drift = Quaternion.Euler(0f, driftTo, 0f) * Vector3.forward * 2f;
            var (roll, pitch) = new PositionHold().Step(Vector3.up * 5f, drift, attitude, Dt, config);
            // The controller's signs: roll turns about the nose, pitch about the right wing.
            var lifts = attitude * Quaternion.Euler(pitch * config.MaxTiltAngle, 0f, 0f) * Quaternion.Euler(0f, 0f, roll * config.MaxTiltAngle) * Vector3.up;
            Assert.That(Vector3.Angle(new Vector3(lifts.x, 0f, lifts.z), -drift), Is.LessThan(5f));
            Assert.That(Vector3.Angle(lifts, Vector3.up), Is.LessThan(config.PosHoldMaxTilt + 1f), "and never further than the limit");
        }

        [Test]
        public void GTogglesTheAssistAndSwitchingOffHandsOverTheThrottle()
        {
            var config = Config();
            var go = new GameObject("Drone");
            created.Add(go);
            go.AddComponent<Rigidbody>();
            var quad = go.AddComponent<QuadBody>();
            typeof(QuadBody).GetField("config", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(quad, config);
            var input = go.AddComponent<FlightInput>();
            go.AddComponent<FlightController>();
            var pilot = go.AddComponent<DronePilot>();
            pilot.Init();
            Assert.AreEqual(config.AltHoldOnByDefault, pilot.AltitudeHoldOn);

            input.ApplyRawAxes(0f, 0f, 0f, 0f);
            input.ApplyKeyboard(0f, false, 0f, 0f, 0f, 0f, Dt);
            Assert.IsTrue(input.TryArm());
            typeof(DronePilot).GetField("lastThrottle", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(pilot, .57f);

            if (!pilot.AltitudeHoldOn) pilot.ToggleAltitudeHold();
            pilot.ToggleAltitudeHold();
            Assert.IsFalse(pilot.AltitudeHoldOn);
            Assert.AreEqual(.57f, input.Throttle, 1e-5f, "the keyboard throttle carries on from the assist's");
            pilot.ToggleAltitudeHold();
            Assert.IsTrue(pilot.AltitudeHoldOn);
        }

        // The QA plan's UI-03: after "Defaults" the menu said ON while the drone still flew without the assist.
        [Test]
        public void DefaultsPutTheFlyingDroneBackToo([Values] bool byDefault)
        {
            var before = GameSettings.UseStore(new MemorySettingsStore());
            try
            {
                var config = Config();
                config.AltHoldOnByDefault = byDefault;
                var go = new GameObject("Drone");
                created.Add(go);
                go.AddComponent<Rigidbody>();
                var quad = go.AddComponent<QuadBody>();
                typeof(QuadBody).GetField("config", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(quad, config);
                go.AddComponent<FlightInput>();
                go.AddComponent<FlightController>();
                var pilot = go.AddComponent<DronePilot>();
                pilot.Init();
                pilot.ToggleAltitudeHold();
                Assert.AreEqual(!byDefault, pilot.AltitudeHoldOn);
                Assert.AreEqual(!byDefault, GameSettings.AltitudeHoldOn);

                GameSettings.ResetToDefaults();
                Assert.AreEqual(byDefault, GameSettings.AltitudeHoldOn);
                Assert.AreEqual(byDefault, pilot.AltitudeHoldOn, "the drone does what the menu shows");
                Assert.IsNull(GameSettings.AltitudeHoldChoice, "going back to the default is not a choice of its own");
            }
            finally
            {
                GameSettings.UseStore(before);
            }
        }

        [Test]
        public void TheKeysReportWOrSAndTheHelpSaysWhetherTheAssistIsOn()
        {
            var keys = new KeyboardFlightKeys();
            var tuning = KeyboardTuning.Default();
            keys.Step(1f, 0f, 0f, 0f, Dt, in tuning);
            Assert.AreEqual(1f, keys.ThrottleKeys);
            keys.Step(0f, 0f, 0f, 0f, Dt, in tuning);
            Assert.AreEqual(0f, keys.ThrottleKeys);

            StringAssert.Contains("Hover assist ON (G)", FlightHelpText.Assist(on: true, acro: false));
            StringAssert.StartsWith("Hover assist is OFF: press G to switch it on.", FlightHelpText.Assist(on: false, acro: false));

            // The throttle is the pilot's only without the assist.
            string flying = FlightHelpText.Status(true, 1f, true, 1f, .05f, motorPower: .47f);
            StringAssert.Contains("Motor power 47%", flying);
            StringAssert.DoesNotContain("Throttle", flying);
            StringAssert.Contains("Throttle 60% (W/S)", FlightHelpText.Status(true, .6f, true, 1f, .05f));
            StringAssert.DoesNotContain("Hover is near", FlightHelpText.Status(false, 0f, true, 0f, .05f, .6f, motorPower: 0f));
            StringAssert.Contains("too heavy", FlightHelpText.Status(false, 0f, true, 0f, .05f, 1.2f, motorPower: 0f));
            CollectionAssert.Contains(FlyZone.Core.Text.KeyList.Flight, ("G", "hover assist on / off"));
        }
    }
}
