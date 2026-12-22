using System.Linq;
using FlyZone.Drone.Input;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public class KeyboardFlightTests
    {
        private static readonly KeyboardTuning Tuning = KeyboardTuning.Default();

        [Test]
        public void Throttle_IntegratesWhileHeld_HoldsOnRelease_AndClamps()
        {
            var keys = new KeyboardFlightKeys();
            keys.ObservePadThrottle(0f, present: false);

            keys.Step(1f, 0f, 0f, 0f, 1f, in Tuning);
            Assert.That(keys.Throttle, Is.EqualTo(Tuning.throttleRate).Within(1e-5f));
            keys.Step(0f, 0f, 0f, 0f, 1f, in Tuning);
            Assert.That(keys.Throttle, Is.EqualTo(Tuning.throttleRate).Within(1e-5f), "Throttle holds when W is released.");

            for (int i = 0; i < 10; i++) keys.Step(1f, 0f, 0f, 0f, 1f, in Tuning);
            Assert.That(keys.Throttle, Is.EqualTo(1f));
            for (int i = 0; i < 10; i++) keys.Step(-1f, 0f, 0f, 0f, 1f, in Tuning);
            Assert.That(keys.Throttle, Is.EqualTo(0f));
        }

        [Test]
        public void Step_IgnoresBadDeltaTimeAndNaNKeys()
        {
            var keys = new KeyboardFlightKeys();
            keys.Step(1f, 1f, 1f, 1f, float.NaN, in Tuning);
            keys.Step(1f, 1f, 1f, 1f, -1f, in Tuning);
            keys.Step(float.NaN, float.PositiveInfinity, float.NaN, float.NaN, 0.1f, in Tuning);
            Assert.That(keys.Throttle, Is.EqualTo(0f));
            Assert.That(keys.Yaw, Is.EqualTo(0f));
            Assert.That(keys.Pitch, Is.EqualTo(0f));
        }

        [Test]
        public void Axes_RampTowardsScaledTarget_AndBackToCentre()
        {
            var keys = new KeyboardFlightKeys();
            float dt = 0.02f;
            keys.Step(0f, 0f, 1f, -1f, dt, in Tuning);
            Assert.That(keys.Pitch, Is.EqualTo(Tuning.axisSlewRate * dt).Within(1e-5f), "A tap must not jump to full deflection.");
            Assert.That(keys.Roll, Is.EqualTo(-Tuning.axisSlewRate * dt).Within(1e-5f));

            for (int i = 0; i < 100; i++) keys.Step(0f, 1f, 1f, -1f, dt, in Tuning);
            Assert.That(keys.Pitch, Is.EqualTo(Tuning.axisScale).Within(1e-5f));
            Assert.That(keys.Roll, Is.EqualTo(-Tuning.axisScale).Within(1e-5f));
            Assert.That(keys.Yaw, Is.EqualTo(Tuning.axisScale).Within(1e-5f));

            for (int i = 0; i < 100; i++) keys.Step(0f, 0f, 0f, 0f, dt, in Tuning);
            Assert.That(keys.Pitch, Is.EqualTo(0f));
            Assert.That(keys.Roll, Is.EqualTo(0f));
        }

        [Test]
        public void ThrottleSource_KeyboardWithoutPad_PadTakesOverWhenMoved()
        {
            var keys = new KeyboardFlightKeys();
            keys.ObservePadThrottle(0f, present: false);
            Assert.That(keys.UsesKeyboardThrottle, Is.True, "No gamepad: the keyboard owns the throttle.");

            keys.ObservePadThrottle(0f, present: true);
            Assert.That(keys.UsesKeyboardThrottle, Is.False, "Gamepad present and W/S unused: the pad owns it.");

            keys.Step(1f, 0f, 0f, 0f, 0.1f, in Tuning);
            keys.ObservePadThrottle(0.02f, present: true);
            Assert.That(keys.UsesKeyboardThrottle, Is.True, "W pressed and the stick barely moved: keyboard keeps it.");

            keys.ObservePadThrottle(0.5f, present: true);
            Assert.That(keys.UsesKeyboardThrottle, Is.False, "Moving the stick hands the throttle back.");
        }

        // The QA plan's UC-07: a stick moved slowly never gave the pad its throttle back.
        [Test]
        public void ThrottleSource_ASlowStickTakesOverToo()
        {
            var keys = new KeyboardFlightKeys();
            keys.ObservePadThrottle(0.3f, present: true);
            keys.Step(1f, 0f, 0f, 0f, 0.1f, in Tuning);
            for (int i = 0; i < 200; i++) keys.ObservePadThrottle(0.3f + 0.02f * (i % 2), present: true);
            Assert.That(keys.UsesKeyboardThrottle, Is.True, "a trembling stick is not a move");
            for (int i = 1; i <= 10; i++) keys.ObservePadThrottle(0.3f + 0.01f * i, present: true);
            Assert.That(keys.UsesKeyboardThrottle, Is.False, "ten small steps are one move");
        }

        [TestCase(0.2f, 0.5f, 0.5f)]
        [TestCase(-0.7f, 0.5f, -0.7f)]
        [TestCase(0f, -0.3f, -0.3f)]
        [TestCase(0.4f, 0f, 0.4f)]
        public void Merge_LargerDeflectionWins(float pad, float key, float expected)
        {
            Assert.That(KeyboardFlightKeys.Merge(pad, key), Is.EqualTo(expected));
        }

        [Test]
        public void Tuning_ClampsBadValues()
        {
            var t = new KeyboardTuning { throttleRate = float.NaN, axisSlewRate = -5f, axisScale = 3f };
            t.ClampValues();
            Assert.That(t.throttleRate, Is.EqualTo(KeyboardTuning.DefaultThrottleRate));
            Assert.That(t.axisSlewRate, Is.GreaterThan(0f));
            Assert.That(t.axisScale, Is.EqualTo(1f));
        }

        [Test]
        public void FlightInput_KeyboardArming_RespectsGuard_AndDisarmOrResetCutsThrottle()
        {
            var go = new GameObject("KeyboardInputTest");
            try
            {
                var input = go.AddComponent<FlightInput>();

                // No gamepad: keyboard throttle starts at 0, so Space arms.
                input.ApplyRawAxes(0f, 0f, 0f, 0f);
                input.ApplyKeyboard(0f, false, 0f, 0f, 0f, 0f, 0.02f);
                Assert.That(input.UsingKeyboardThrottle, Is.True);
                Assert.That(input.Throttle, Is.EqualTo(0f));
                Assert.That(input.TryToggleArm(padThrottle: 0.5f), Is.True);
                Assert.That(input.Armed, Is.True);

                // Climb with W for 1.2 s.
                for (int i = 0; i < 60; i++)
                {
                    input.ApplyRawAxes(0f, 0f, 0f, 0f);
                    input.ApplyKeyboard(0f, false, 1f, 0f, 0f, 0f, 0.02f);
                }

                Assert.That(input.Throttle, Is.EqualTo(KeyboardTuning.DefaultThrottleRate * 1.2f).Within(1e-3f));

                // Space disarms and cuts the keyboard throttle, so Space arms again straight away.
                Assert.That(input.TryToggleArm(padThrottle: 0.5f), Is.True);
                Assert.That(input.Armed, Is.False);
                Assert.That(input.Throttle, Is.EqualTo(0f));
                Assert.That(input.TryToggleArm(padThrottle: 0.5f), Is.True);
                Assert.That(input.Armed, Is.True);

                // Disarmed with throttle up from a gamepad: the guard still blocks arming.
                input.Disarm();
                input.ApplyRawAxes(0f, 0f, 0f, 0f);
                input.ApplyKeyboard(0f, true, 0f, 0f, 0f, 0f, 0.02f);
                input.ApplyKeyboard(0.6f, true, 0f, 0f, 0f, 0f, 0.02f);
                Assert.That(input.UsingKeyboardThrottle, Is.False);
                Assert.That(input.TryToggleArm(padThrottle: 0.5f), Is.False);
                Assert.That(input.Armed, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // Issue #141: W held on the pad wound the throttle up out of sight, and Space then refused to arm.
        [Test]
        public void FlightInput_ThrottleKeysDoNothingWhileTheMotorsAreOff_SoSpaceStillArms()
        {
            var go = new GameObject("KeyboardDisarmedTest");
            try
            {
                var input = go.AddComponent<FlightInput>();
                void HoldW()
                {
                    for (int i = 0; i < 100; i++)
                    {
                        input.ApplyRawAxes(0f, 0f, 0f, 0f);
                        input.ApplyKeyboard(0f, false, 1f, 0f, 0f, 0f, 0.02f);
                    }
                }

                HoldW();
                Assert.That(input.Throttle, Is.EqualTo(0f));
                Assert.That(input.TryToggleArm(padThrottle: 0f), Is.True);
                HoldW();
                Assert.That(input.Throttle, Is.EqualTo(1f).Within(1e-3f));

                input.Disarm(); // a crash, with W still held
                HoldW();
                Assert.That(input.Throttle, Is.EqualTo(0f));
                Assert.That(input.TryToggleArm(padThrottle: 0f), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void FlightInput_KeyAxesMergeWithShapedPadAxes()
        {
            var go = new GameObject("KeyboardMergeTest");
            try
            {
                var input = go.AddComponent<FlightInput>();
                for (int i = 0; i < 50; i++)
                {
                    input.ApplyRawAxes(0f, 0f, 0f, 0f);
                    input.ApplyKeyboard(0f, false, 0f, -1f, 1f, 0f, 0.02f);
                }

                Assert.That(input.Yaw, Is.EqualTo(-KeyboardTuning.DefaultAxisScale).Within(1e-4f));
                Assert.That(input.Pitch, Is.EqualTo(KeyboardTuning.DefaultAxisScale).Within(1e-4f));
                Assert.That(input.Roll, Is.EqualTo(0f));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}

namespace FlyZone.Tests.EditMode
{
    public class PlayStartupTests
    {
        [TestCase(true, false, false, "Gameplay")]
        [TestCase(false, true, false, "TrainingField")]
        [TestCase(true, true, false, null)]
        [TestCase(false, false, false, null)]
        [TestCase(true, false, true, null)]
        [TestCase(false, false, true, null)]
        public void CompanionScenes_LoadsOnlyTheMissingHalf(bool field, bool gameplay, bool bootstrap, string expected)
        {
            Assert.That(FlyZone.Core.CompanionScenes.Missing(field, gameplay, bootstrap), Is.EqualTo(expected));
        }

        [Test]
        public void CompanionScenes_NamesMatchTheBuiltScenes()
        {
            Assert.That(FlyZone.Core.CompanionScenes.BootstrapSceneName, Is.EqualTo(FlyZone.EditorTools.SceneBuilderUtility.BootstrapSceneName));
            Assert.That(FlyZone.Core.CompanionScenes.TrainingFieldSceneName, Is.EqualTo(FlyZone.EditorTools.SceneBuilderUtility.TrainingFieldSceneName));
            Assert.That(FlyZone.Core.CompanionScenes.GameplaySceneName, Is.EqualTo(FlyZone.EditorTools.SceneBuilderUtility.GameplaySceneName));
        }

        [TestCase(1, "", false, true)]
        [TestCase(1, "", true, false)]
        [TestCase(1, "Assets/_Project/Scenes/Bootstrap.unity", false, false)]
        [TestCase(2, "", false, false)]
        public void EmptyUntitledDetection(int count, string path, bool dirty, bool expected)
        {
            Assert.That(FlyZone.EditorTools.TrainingFieldStartup.IsEmptyUntitled(count, path, dirty), Is.EqualTo(expected));
        }

        [Test]
        public void HelpText_ShowsStateAndTheRightArmingHint()
        {
            string blocked = FlyZone.Drone.FlightHelpText.Status(false, 0.5f, true, 0.1f, 0.05f);
            Assert.That(blocked, Does.Contain("DISARMED").And.Contain("50%").And.Contain("(W/S)").And.Contain("Lower the throttle"));

            string ready = FlyZone.Drone.FlightHelpText.Status(false, 0f, true, 0.1f, 0.05f);
            Assert.That(ready, Does.Contain("Press Space"));

            string flying = FlyZone.Drone.FlightHelpText.Status(true, 0.61f, false, 1.54f, 0.05f);
            Assert.That(flying, Does.StartWith("ARMED").And.Contain("61%").And.Contain("(stick)").And.Contain("1.5 m"));
            Assert.That(flying, Does.Not.Contain("Press Space"));

            Assert.That(FlyZone.Drone.FlightHelpText.Status(true, 0.5f, true, float.NaN, 0.05f), Does.Not.Contain("Height"));
            Assert.That(FlyZone.Core.Text.KeyList.Flight.Select(r => r.keys), Does.Contain("Space").And.Contain("W / S").And.Contain("Arrows"));
        }
    }
}
