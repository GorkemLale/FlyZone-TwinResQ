using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using FlyZone.Hangar.Bench;
using FlyZone.Missions;
using FlyZone.UI.Missions;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    /// <summary>The pre-flight check (brief §2 step 3): propellers, battery, then arm, with the arm switch held until then.</summary>
    public sealed class PreflightTests
    {
        readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            LoadoutSession.Clear();
            Loc.Set(Language.English);
        }

        T Make<T>(T o) where T : Object
        {
            created.Add(o);
            return o;
        }

        // A keyboard-flown FlightInput at zero throttle, as the drone sits on the pad when Gameplay loads.
        FlightInput PadInput()
        {
            var input = Make(new GameObject("Drone")).AddComponent<FlightInput>();
            input.ApplyRawAxes(0f, 0f, 0f, 0f);
            input.ApplyKeyboard(0f, false, 0f, 0f, 0f, 0f, .02f);
            return input;
        }

        PreflightPresenter Presenter(FlightInput input, MissionDirector director = null)
        {
            var presenter = Make(new GameObject("Preflight")).AddComponent<PreflightPresenter>();
            presenter.Configure(input, director);
            presenter.Init();
            return presenter;
        }

        [Test]
        public void TheChecklistGoesPropellersThenBatteryThenArm()
        {
            var checklist = new PreflightChecklist();
            var seen = new List<PreflightStep>();
            checklist.StepChanged += seen.Add;

            Assert.AreEqual(PreflightStep.Propellers, checklist.Step);
            Assert.IsFalse(checklist.ArmingAllowed);
            Assert.IsFalse(checklist.Armed(), "arming before the checks does not count");
            Assert.IsTrue(checklist.Confirm());
            Assert.AreEqual(PreflightStep.Battery, checklist.Step);
            Assert.IsFalse(checklist.ArmingAllowed);
            Assert.IsTrue(checklist.Confirm());
            Assert.AreEqual(PreflightStep.Arm, checklist.Step);
            Assert.IsTrue(checklist.ArmingAllowed);
            Assert.IsFalse(checklist.Confirm(), "the Arm step is finished by arming, not by a click");
            Assert.IsFalse(checklist.Finished);
            Assert.IsTrue(checklist.Armed());
            Assert.IsTrue(checklist.Finished);
            Assert.IsFalse(checklist.Confirm());
            Assert.IsFalse(checklist.Armed());
            CollectionAssert.AreEqual(new[] { PreflightStep.Battery, PreflightStep.Arm, PreflightStep.Done }, seen);
            Assert.AreEqual(3, PreflightChecklist.StepCount);
        }

        [Test]
        public void ALockedArmGuardRefusesToArmButStillDisarms()
        {
            var guard = new ArmGuard { Locked = true };
            Assert.IsFalse(guard.TryArm(0f, .05f));
            Assert.IsFalse(guard.TryToggle(0f, .05f));
            Assert.IsFalse(guard.IsArmed);

            guard.Locked = false;
            Assert.IsTrue(guard.TryArm(0f, .05f));
            guard.Locked = true;
            Assert.IsTrue(guard.IsArmed, "locking never disarms in flight");
            Assert.IsTrue(guard.TryToggle(0f, .05f), "disarming works while locked");
            Assert.IsFalse(guard.IsArmed);
        }

        [Test]
        public void TheFlightInputIsTheDronesArmSwitchAndHonoursTheLock()
        {
            FlightInput input = PadInput();
            IDroneArming arming = input;
            var changes = new List<bool>();
            arming.ArmedChanged += changes.Add;

            arming.ArmingLocked = true;
            Assert.IsFalse(input.TryToggleArm(0f), "Space does nothing while the check runs");
            Assert.IsFalse(arming.TryArm());
            Assert.IsFalse(arming.Armed);

            arming.ArmingLocked = false;
            Assert.IsTrue(arming.TryArm());
            Assert.IsTrue(arming.Armed);
            Assert.IsTrue(arming.TryArm(), "already armed stays armed");
            CollectionAssert.AreEqual(new[] { true }, changes);

            // A gamepad stick held up blocks arming, as the arm key does.
            input.Disarm();
            input.ApplyKeyboard(0f, true, 0f, 0f, 0f, 0f, .02f);
            input.ApplyRawAxes(1f, 0f, 0f, 0f);
            input.ApplyKeyboard(1f, true, 0f, 0f, 0f, 0f, .02f);
            Assert.IsFalse(input.UsingKeyboardThrottle);
            Assert.IsFalse(input.TryToggleArm(.6f));
        }

        // Play-test of 2026-12-25: after a won mission Space started the motors again.
        [Test]
        public void ADroneThatIsKeptDownSwitchesOffAndNothingStartsItsMotors()
        {
            FlightInput input = PadInput();
            Assert.IsTrue(input.TryArm());
            input.ApplyKeyboard(0f, false, 1f, 0f, 0f, 0f, .5f);
            Assume.That(input.Throttle, Is.GreaterThan(input.ArmThrottleThreshold));
            var changes = new List<bool>();
            input.ArmedChanged += changes.Add;

            input.Grounded = true;
            Assert.IsFalse(input.Armed, "also with the throttle up");
            for (int i = 0; i < 100; i++)
            {
                input.ApplyRawAxes(0f, 0f, 0f, 0f);
                input.ApplyKeyboard(0f, false, 1f, 1f, 1f, 1f, .02f); // W, a turn and two arrows held for two seconds
                Assert.IsFalse(input.TryToggleArm(0f), "Space");
                Assert.IsFalse(input.TryArm(), "the pre-flight button");
                Assert.AreEqual(0f, input.Throttle);
            }

            // Two others hold the same lock: when they let go, this one stays.
            input.ArmingPaused = true;
            input.ArmingPaused = false;
            input.ArmingLocked = true;
            input.ArmingLocked = false;
            Assert.IsFalse(input.TryArm());
            CollectionAssert.AreEqual(new[] { false }, changes);

            input.Grounded = false;
            Assert.IsFalse(input.Armed, "the next attempt starts with the motors off");
            Assert.IsTrue(input.TryArm());
        }

        [Test]
        public void ThePresenterHoldsTheArmSwitchUntilBothChecksAreDoneThenArmsAndCloses()
        {
            FlightInput input = PadInput();
            PreflightPresenter presenter = Presenter(input);

            Assert.IsTrue(input.ArmingLocked, "Gameplay starts locked");
            Assert.IsFalse(input.TryToggleArm(0f));
            presenter.Advance();
            Assert.AreEqual(PreflightStep.Battery, presenter.Checklist.Step);
            Assert.IsTrue(input.ArmingLocked);
            presenter.Advance();
            Assert.AreEqual(PreflightStep.Arm, presenter.Checklist.Step);
            Assert.IsFalse(input.ArmingLocked, "the Arm step unlocks the switch");
            Assert.IsFalse(input.Armed, "unlocking does not arm by itself");

            presenter.Advance();
            Assert.IsTrue(input.Armed);
            Assert.IsTrue(presenter.Checklist.Finished);

            // Reset (R) disarms; the check stays done and Space arms straight away.
            input.Disarm();
            Assert.IsFalse(input.ArmingLocked);
            Assert.IsTrue(input.TryToggleArm(0f));
            presenter.Advance();
            Assert.IsTrue(input.Armed, "a stray Enter after the check changes nothing");
        }

        // Issue #141: after a crash and R the drone stayed on the pad, and nothing large said the motors were off.
        [Test]
        public void AfterAResetThePanelAsksToArmAgainWithoutRepeatingTheChecks()
        {
            FlightInput input = PadInput();
            var director = Make(new GameObject("Mission")).AddComponent<MissionDirector>();
            PreflightPresenter presenter = Presenter(input, director);

            presenter.OnRestarted();
            Assert.AreEqual(PreflightStep.Propellers, presenter.Checklist.Step, "a reset before the checks skips nothing");
            for (int i = 0; i < 3; i++) presenter.Advance();
            Assert.IsTrue(presenter.Checklist.Finished);

            input.Disarm(); // the crash
            Assert.IsTrue(presenter.Checklist.Finished, "the crash itself leaves the screen to the result");
            presenter.OnRestarted();
            Assert.AreEqual(PreflightStep.Arm, presenter.Checklist.Step);
            Assert.IsFalse(input.ArmingLocked);
            Assert.IsTrue(input.TryToggleArm(0f), "Space starts the motors");
            Assert.IsTrue(presenter.Checklist.Finished, "and closes the panel");

            input.Disarm();
            presenter.OnRestarted();
            presenter.Advance();
            Assert.IsTrue(input.Armed, "so does the button or Enter");
        }

        [Test]
        public void TheDronesOwnArmKeyFinishesTheLastStep()
        {
            FlightInput input = PadInput();
            PreflightPresenter presenter = Presenter(input);
            presenter.Advance();
            presenter.Advance();
            Assert.IsTrue(input.TryToggleArm(0f), "Space on the Arm step");
            Assert.IsTrue(presenter.Checklist.Finished);
        }

        [Test]
        public void TheCheckIsSkippedForTheMockDroneAndWithoutAnArmSwitch()
        {
            FlightInput input = PadInput();
            var director = Make(new GameObject("Mission")).AddComponent<MissionDirector>();
            director.Configure(null, null, null, useMock: true);
            Assert.IsTrue(Presenter(input, director).Checklist.Finished);
            Assert.IsFalse(input.ArmingLocked);

            Assert.IsTrue(Presenter(null).Checklist.Finished);
        }

        // The diagram must teach what the flight model does: a rotor spinning anticlockwise seen from above twists
        // the body clockwise, which is +Y in Unity's left-handed, Y-up frame.
        [Test]
        public void TheDiagramShowsEachRotorWhereTheFlightModelHasItAndSpinningTheSameWay()
        {
            var config = Make(ScriptableObject.CreateInstance<DroneConfig>());
            config.ApplyDefaults();
            Assert.Greater(config.YawTorqueCoefficient, 0f);
            var index = new Dictionary<RotorCorner, int>
            {
                [RotorCorner.FrontRight] = QuadForceModel.FrontRightCcw,
                [RotorCorner.RearLeft] = QuadForceModel.RearLeftCcw,
                [RotorCorner.FrontLeft] = QuadForceModel.FrontLeftCw,
                [RotorCorner.RearRight] = QuadForceModel.RearRightCw,
            };

            Assert.AreEqual(4, PreflightViewModel.Rotors.Select(r => r.Corner).Distinct().Count());
            foreach (RotorSpin rotor in PreflightViewModel.Rotors)
            {
                var thrust = Vector4.zero;
                thrust[index[rotor.Corner]] = 1f;
                Vector3 torque = QuadForceModel.Evaluate(thrust, config).torque;
                bool front = rotor.Corner == RotorCorner.FrontRight || rotor.Corner == RotorCorner.FrontLeft;
                bool right = rotor.Corner == RotorCorner.FrontRight || rotor.Corner == RotorCorner.RearRight;
                Assert.AreEqual(front, torque.x < 0f, $"{rotor.Corner}: a front rotor pitches the nose up");
                Assert.AreEqual(right, torque.z > 0f, $"{rotor.Corner}: a right rotor rolls to the left");
                Assert.AreEqual(rotor.Clockwise, torque.y < 0f, $"{rotor.Corner}: spin direction");
            }

            // Diagonal pairs share a direction, so their twists cancel.
            bool Spin(RotorCorner c) => PreflightViewModel.Rotors.Single(r => r.Corner == c).Clockwise;
            Assert.AreEqual(Spin(RotorCorner.FrontRight), Spin(RotorCorner.RearLeft));
            Assert.AreEqual(Spin(RotorCorner.FrontLeft), Spin(RotorCorner.RearRight));
            Assert.AreNotEqual(Spin(RotorCorner.FrontRight), Spin(RotorCorner.FrontLeft));
        }

        // Issue #193: propellers put on "props out" turn every motor the other way, and the check says so.
        [Test]
        public void PropsOutTurnsEveryRotorTheOtherWayAndTheCheckSaysSo()
        {
            var usual = PreflightViewModel.RotorsFor(false);
            var outward = PreflightViewModel.RotorsFor(true);
            CollectionAssert.AreEqual(PreflightViewModel.Rotors, usual);
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(usual[i].Corner, outward[i].Corner);
                Assert.AreNotEqual(usual[i].Clockwise, outward[i].Clockwise);
                Assert.AreEqual(outward[i].Clockwise, PropVisual.SpinSign((int)outward[i].Corner, true) > 0, $"{outward[i].Corner} turns as the propeller does");
            }
            string inBody = PreflightViewModel.Body(PreflightStep.Propellers);
            string outBody = PreflightViewModel.Body(PreflightStep.Propellers, propsOut: true);
            Assert.AreNotEqual(inBody, outBody);
            StringAssert.Contains("front right and rear left clockwise", outBody);
            Loc.Missing.Clear();
            Loc.Set(Language.Turkish);
            Assert.AreNotEqual(outBody, PreflightViewModel.Body(PreflightStep.Propellers, propsOut: true));
            Loc.Set(Language.Arabic);
            Assert.AreNotEqual(outBody, PreflightViewModel.Body(PreflightStep.Propellers, propsOut: true));
            Loc.Set(Language.English);
            CollectionAssert.IsEmpty(Loc.Missing);
        }

        [Test]
        public void TheBatteryStepShowsTheBuildsCellsCapacityAndFullVoltage()
        {
            StringAssert.Contains("6S battery of 10000 mAh", PreflightViewModel.Body(PreflightStep.Battery, 6, 10000));
            StringAssert.Contains("the full pack shows 25.2 V", PreflightViewModel.Body(PreflightStep.Battery, 6, 10000));
            StringAssert.Contains("4S battery.", PreflightViewModel.Body(PreflightStep.Battery, 4));
            StringAssert.Contains("16.8 V", PreflightViewModel.Body(PreflightStep.Battery, 4));
            Assert.AreEqual("Plug the battery in, check that it is charged and strap it down tight.",
                PreflightViewModel.Body(PreflightStep.Battery));
            Assert.AreEqual("6S · 25.2 V", PreflightViewModel.BatteryTag(6));
            Assert.AreEqual("", PreflightViewModel.BatteryTag(null));

            Loc.Set(Language.Turkish);
            Assert.AreEqual("6S · 25,2 V", PreflightViewModel.BatteryTag(6));
            StringAssert.Contains("25,2 V", PreflightViewModel.Body(PreflightStep.Battery, 6, 10000));
        }

        [Test]
        public void ABenchBuildCarriesItsBatteryToTheCheck()
        {
            var catalog = Catalog.Parse(File.ReadAllText("data/parts/catalog.json"));
            var build = new DroneBuild(catalog);
            foreach (var pair in catalog.ReferenceBuilds["starter-compatible"].Where(p => p.Value != null))
                build.Install(pair.Key, pair.Value);
            Part battery = build.Part("battery");
            Assume.That(battery?.Cells, Is.Not.Null);

            DroneLoadout loadout = LoadoutFromBuild.Create(build).loadout;
            Assert.AreEqual((int)battery.Cells.Value, loadout.BatteryCells);
            Assert.AreEqual((float)battery.CapacityMah.Value, loadout.BatteryCapacityMah);

            var unknown = new DroneLoadout(1, 5, .2f, null, 0, -3);
            Assert.IsNull(unknown.BatteryCells);
            Assert.IsNull(unknown.BatteryCapacityMah);
            Assert.IsNull(new DroneLoadout(1, 5, .2f, null).BatteryCells);
        }

        [Test]
        public void TheStepStripTicksDoneStepsAndTheFlightHelpSaysWhyArmingWaits()
        {
            Assert.AreEqual("✓  Propellers", PreflightViewModel.StepLabel(PreflightStep.Propellers, PreflightStep.Arm));
            Assert.AreEqual("3  Arm", PreflightViewModel.StepLabel(PreflightStep.Arm, PreflightStep.Battery));
            Assert.AreEqual(PreflightStepState.Current, PreflightViewModel.StepState(PreflightStep.Battery, PreflightStep.Battery));

            string locked = FlightHelpText.Status(false, 0f, true, 0f, .05f, .6f, armingLocked: true);
            StringAssert.Contains("Finish the pre-flight check to arm.", locked);
            StringAssert.DoesNotContain("Press Space", locked);
            StringAssert.Contains("Press Space", FlightHelpText.Status(false, 0f, true, 0f, .05f, .6f));
        }

        [Test]
        public void EnterAndGamepadSouthConfirmButSpaceStaysTheArmKey()
        {
            CollectionAssert.Contains(PreflightPresenter.ConfirmBindings, "<Keyboard>/enter");
            CollectionAssert.Contains(PreflightPresenter.ConfirmBindings, "<Gamepad>/buttonSouth");
            CollectionAssert.DoesNotContain(PreflightPresenter.ConfirmBindings, FlyZone.EditorTools.InputActionsBuilder.KeyArmPath);
            CollectionAssert.DoesNotContain(PreflightPresenter.ConfirmBindings, FlyZone.EditorTools.InputActionsBuilder.GamepadArmPath);
        }
    }
}
