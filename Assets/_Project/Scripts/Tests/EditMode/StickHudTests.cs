using System.Collections.Generic;
using System.Reflection;
using FlyZone.Core;
using FlyZone.Core.Text;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using FlyZone.UI.Flight;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    /// <summary>Issue #106: on-screen sticks and throttle bar.</summary>
    public sealed class StickHudTests
    {
        sealed class FakeSticks : IPilotSticks
        {
            public float Throttle { get; set; }
            public float Roll { get; set; }
            public float Pitch { get; set; }
            public float Yaw { get; set; }
            public float HoverThrottle { get; set; } = .6f;
            public bool Armed { get; set; } = true;
            public bool AssistFliesThrottle { get; set; }
        }

        readonly List<Object> created = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            SettingsInMemory.Fresh();
            Loc.Set(Language.English);
        }

        [TearDown]
        public void TearDown()
        {
            Loc.Set(Language.English);
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void ADotSitsInTheBoxAndNeverLeavesIt()
        {
            Assert.AreEqual(new Vector2(50f, 50f), StickHudViewModel.Dot(0f, 0f), "centred");
            Assert.AreEqual(new Vector2(100f, 0f), StickHudViewModel.Dot(1f, 1f), "right and up: top-right corner");
            Assert.AreEqual(new Vector2(0f, 100f), StickHudViewModel.Dot(-1f, -1f), "left and down: bottom-left corner");
            Assert.AreEqual(new Vector2(100f, 100f), StickHudViewModel.Dot(7f, -3f), "clamped");
            Assert.AreEqual(new Vector2(50f, 50f), StickHudViewModel.Dot(float.NaN, float.PositiveInfinity), "garbage reads as centred");
        }

        [Test]
        public void TheLeftStickIsThrottleAndTurnAndTheRightStickIsTilt()
        {
            var s = new FakeSticks { Throttle = 0f, Yaw = -1f };
            Assert.AreEqual(new Vector2(0f, 100f), StickHudViewModel.LeftDot(s), "no throttle sits at the bottom, turning left at the left");
            s.Throttle = 1f;
            s.Yaw = 0f;
            Assert.AreEqual(new Vector2(50f, 0f), StickHudViewModel.LeftDot(s), "full throttle at the top");
            s.Throttle = .5f;
            Assert.AreEqual(50f, StickHudViewModel.LeftDot(s).y, 1e-4f, "half throttle in the middle");

            s.Roll = 1f;
            s.Pitch = 1f;
            Assert.AreEqual(new Vector2(100f, 0f), StickHudViewModel.RightDot(s), "forward is up, right is right");
            s.Roll = -.5f;
            s.Pitch = -.5f;
            Assert.AreEqual(new Vector2(25f, 75f), StickHudViewModel.RightDot(s));
        }

        [Test]
        public void TheBarFillsWithTheThrottleAndMarksTheHover()
        {
            Assert.AreEqual(0f, StickHudViewModel.ThrottleFill(-.2f));
            Assert.AreEqual(62f, StickHudViewModel.ThrottleFill(.62f), 1e-4f);
            Assert.AreEqual(100f, StickHudViewModel.ThrottleFill(1.4f));
            Assert.AreEqual(0f, StickHudViewModel.ThrottleFill(float.NaN));
            Assert.AreEqual("Throttle 62%", StickHudViewModel.ThrottleText(.62f));

            Assert.AreEqual(58f, StickHudViewModel.HoverLine(.58f).Value, 1e-4f);
            Assert.IsNull(StickHudViewModel.HoverLine(float.NaN), "unknown hover: no line");
            Assert.IsNull(StickHudViewModel.HoverLine(0f));
            Assert.IsNull(StickHudViewModel.HoverLine(1.3f), "a drone that cannot hover gets no line");
        }

        [Test]
        public void TheTagShowsDisarmedOrTheAssist()
        {
            var s = new FakeSticks { Armed = false, AssistFliesThrottle = false };
            Assert.AreEqual("DISARMED", StickHudViewModel.Tag(s));
            s.Armed = true;
            Assert.AreEqual("", StickHudViewModel.Tag(s));
            s.AssistFliesThrottle = true;
            Assert.AreEqual("ALT HOLD", StickHudViewModel.Tag(s));

            Loc.Set(Language.Turkish);
            Assert.AreEqual("YÜKSEKLİK SABİT", StickHudViewModel.Tag(s));
            Assert.AreEqual("Gaz · Dönüş  (W/S, A/D)", StickHudViewModel.LeftLabel);
            Assert.AreEqual("Eğim  (oklar)", StickHudViewModel.RightLabel);
            Assert.AreEqual("Gaz %62", StickHudViewModel.ThrottleText(.62f));
        }

        (DronePilot pilot, FlightInput input, DroneConfig config) Drone()
        {
            var config = ScriptableObject.CreateInstance<DroneConfig>();
            created.Add(config);
            config.ApplyDefaults();
            var go = new GameObject("Drone");
            created.Add(go);
            go.AddComponent<Rigidbody>();
            var quad = go.AddComponent<QuadBody>();
            typeof(QuadBody).GetField("config", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(quad, config);
            var input = go.AddComponent<FlightInput>();
            go.AddComponent<FlightController>();
            var pilot = go.AddComponent<DronePilot>();
            pilot.Init();
            return (pilot, input, config);
        }

        static void Step(DronePilot pilot) =>
            typeof(DronePilot).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pilot, null);

        [Test]
        public void ThePilotReportsWhatItCommandsAndZeroWhenDisarmed()
        {
            var (pilot, input, config) = Drone();
            if (pilot.AltitudeHoldOn) pilot.ToggleAltitudeHold();
            IPilotSticks sticks = pilot;
            Assert.AreEqual(config.HoverThrottle, sticks.HoverThrottle, 1e-4f, "hover throttle comes from the config");

            input.ApplyRawAxes(0f, 0f, 0f, 0f);
            Assert.IsTrue(input.TryArm());
            input.ApplyRawAxes(.7f, .4f, .6f, .8f);
            Assume.That(input.Roll, Is.Not.EqualTo(0f));
            Assume.That(input.Throttle, Is.GreaterThan(0f));
            Step(pilot);
            Assert.IsTrue(sticks.Armed);
            Assert.IsFalse(sticks.AssistFliesThrottle);
            Assert.AreEqual(input.Throttle, sticks.Throttle, 1e-5f);
            Assert.AreEqual(input.Roll, sticks.Roll, 1e-5f, "stick right reads as right, not the controller's flipped sign");
            Assert.AreEqual(input.Pitch, sticks.Pitch, 1e-5f);
            Assert.AreEqual(input.Yaw, sticks.Yaw, 1e-5f);

            pilot.ToggleAltitudeHold();
            Step(pilot);
            Assert.IsTrue(sticks.AssistFliesThrottle, "the assist flies the throttle in angle mode");

            input.Disarm();
            Step(pilot);
            Assert.IsFalse(sticks.Armed);
            Assert.IsFalse(sticks.AssistFliesThrottle);
            Assert.AreEqual(0f, sticks.Throttle);
            Assert.AreEqual(0f, sticks.Roll);
            Assert.AreEqual(0f, sticks.Pitch);
            Assert.AreEqual(0f, sticks.Yaw);
        }

        [Test]
        public void ADroneThatCannotHoverReportsNoHoverThrottle()
        {
            var (pilot, _, config) = Drone();
            config.MotorMaxThrust = 0f;
            Assert.IsNaN(((IPilotSticks)pilot).HoverThrottle);
        }
    }
}
