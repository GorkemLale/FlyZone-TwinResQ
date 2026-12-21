using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Text;
using FlyZone.Drone.Input;
using FlyZone.EditorTools;
using FlyZone.UI.Missions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlyZone.Tests.EditMode
{
    /// <summary>Issue #173: controller binding overrides, axis inversion, default reset and UI page.</summary>
    public sealed class ControllerSettingsTests
    {
        readonly List<Object> created = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            SettingsInMemory.Fresh();
            Menus.Reset();
            Loc.Set(Language.English);
            Loc.Missing.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            Menus.Reset();
            SettingsInMemory.Fresh();
            Loc.Set(Language.English);
            Loc.Missing.Clear();
        }

        [Test]
        public void DefaultsMatchInputActionsBuilderAndFlightInput()
        {
            Assert.AreEqual(FlightInput.ActionMapName, ControllerSettings.ActionMapName);
            Assert.AreEqual(FlightInput.ThrottleActionName, ControllerSettings.ActionName(ControllerControl.Throttle));
            Assert.AreEqual(FlightInput.YawActionName, ControllerSettings.ActionName(ControllerControl.Yaw));
            Assert.AreEqual(FlightInput.PitchActionName, ControllerSettings.ActionName(ControllerControl.Pitch));
            Assert.AreEqual(FlightInput.RollActionName, ControllerSettings.ActionName(ControllerControl.Roll));
            Assert.AreEqual(FlightInput.ArmActionName, ControllerSettings.ActionName(ControllerControl.Arm));
            Assert.AreEqual(FlightInput.CameraToggleActionName, ControllerSettings.ActionName(ControllerControl.CameraToggle));
            Assert.AreEqual(FlightInput.ResetActionName, ControllerSettings.ActionName(ControllerControl.Reset));

            Assert.AreEqual(InputActionsBuilder.JoystickSchemeName, ControllerSettings.SchemeName(ControllerScheme.Joystick));
            Assert.AreEqual(InputActionsBuilder.GamepadSchemeName, ControllerSettings.SchemeName(ControllerScheme.Gamepad));

            Assert.AreEqual(InputActionsBuilder.JoystickThrottlePath, ControllerSettings.DefaultPath(ControllerControl.Throttle, ControllerScheme.Joystick));
            Assert.AreEqual(InputActionsBuilder.JoystickYawPath, ControllerSettings.DefaultPath(ControllerControl.Yaw, ControllerScheme.Joystick));
            Assert.AreEqual(InputActionsBuilder.JoystickPitchPath, ControllerSettings.DefaultPath(ControllerControl.Pitch, ControllerScheme.Joystick));
            Assert.AreEqual(InputActionsBuilder.JoystickRollPath, ControllerSettings.DefaultPath(ControllerControl.Roll, ControllerScheme.Joystick));
            Assert.AreEqual(InputActionsBuilder.JoystickArmPath, ControllerSettings.DefaultPath(ControllerControl.Arm, ControllerScheme.Joystick));
            Assert.AreEqual(InputActionsBuilder.JoystickCameraTogglePath, ControllerSettings.DefaultPath(ControllerControl.CameraToggle, ControllerScheme.Joystick));
            Assert.AreEqual(InputActionsBuilder.JoystickResetPath, ControllerSettings.DefaultPath(ControllerControl.Reset, ControllerScheme.Joystick));

            Assert.AreEqual(InputActionsBuilder.GamepadThrottlePath, ControllerSettings.DefaultPath(ControllerControl.Throttle, ControllerScheme.Gamepad));
            Assert.AreEqual(InputActionsBuilder.GamepadYawPath, ControllerSettings.DefaultPath(ControllerControl.Yaw, ControllerScheme.Gamepad));
            Assert.AreEqual(InputActionsBuilder.GamepadPitchPath, ControllerSettings.DefaultPath(ControllerControl.Pitch, ControllerScheme.Gamepad));
            Assert.AreEqual(InputActionsBuilder.GamepadRollPath, ControllerSettings.DefaultPath(ControllerControl.Roll, ControllerScheme.Gamepad));
            Assert.AreEqual(InputActionsBuilder.GamepadArmPath, ControllerSettings.DefaultPath(ControllerControl.Arm, ControllerScheme.Gamepad));
            Assert.AreEqual(InputActionsBuilder.GamepadCameraTogglePath, ControllerSettings.DefaultPath(ControllerControl.CameraToggle, ControllerScheme.Gamepad));
            Assert.AreEqual(InputActionsBuilder.GamepadResetPath, ControllerSettings.DefaultPath(ControllerControl.Reset, ControllerScheme.Gamepad));

            Assert.IsFalse(ControllerSettings.HasOverrides);
            foreach (ControllerControl control in ControllerSettings.All)
            {
                Assert.IsFalse(ControllerSettings.Inverted(control));
                foreach (ControllerScheme scheme in ControllerSettings.Schemes)
                    Assert.IsNull(ControllerSettings.BindingOverride(control, scheme));
            }
        }

        [Test]
        public void BindingOverridesAreSavedLoadedAcrossStoresAndAnnounced()
        {
            int changes = 0;
            void Count() => changes++;
            ControllerSettings.Changed += Count;
            try
            {
                var store = new MemorySettingsStore();
                GameSettings.UseStore(store);

                // A radio whose rudder is on another channel than the default (Rx, CH4 in AETR), here Rz.
                ControllerSettings.SetBinding(ControllerControl.Yaw, ControllerScheme.Joystick, "<Joystick>/rz");
                ControllerSettings.SetBinding(ControllerControl.Arm, ControllerScheme.Joystick, "<Joystick>/button4");
                ControllerSettings.SetBinding(ControllerControl.Yaw, ControllerScheme.Gamepad, "<Gamepad>/rightStick/x");
                Assert.AreEqual(3, changes);
                Assert.IsTrue(ControllerSettings.HasOverrides);

                // Setting the same path again is quiet.
                ControllerSettings.SetBinding(ControllerControl.Yaw, ControllerScheme.Joystick, "<Joystick>/rz");
                Assert.AreEqual(3, changes);

                // Swapping to an empty store restores defaults; swapping back reloads saved overrides.
                GameSettings.UseStore(new MemorySettingsStore());
                Assert.IsNull(ControllerSettings.BindingOverride(ControllerControl.Yaw, ControllerScheme.Joystick));
                Assert.AreEqual(InputActionsBuilder.JoystickYawPath, ControllerSettings.EffectivePath(ControllerControl.Yaw, ControllerScheme.Joystick));
                Assert.IsFalse(ControllerSettings.HasOverrides);

                GameSettings.UseStore(store);
                Assert.AreEqual("<Joystick>/rz", ControllerSettings.BindingOverride(ControllerControl.Yaw, ControllerScheme.Joystick));
                Assert.AreEqual("<Joystick>/rz", ControllerSettings.EffectivePath(ControllerControl.Yaw, ControllerScheme.Joystick));
                Assert.AreEqual("<Joystick>/button4", ControllerSettings.EffectivePath(ControllerControl.Arm, ControllerScheme.Joystick));
                Assert.AreEqual("<Gamepad>/rightStick/x", ControllerSettings.EffectivePath(ControllerControl.Yaw, ControllerScheme.Gamepad));

                // Rebinding back to the built-in default clears the override.
                ControllerSettings.SetBinding(ControllerControl.Yaw, ControllerScheme.Joystick, InputActionsBuilder.JoystickYawPath);
                Assert.IsNull(ControllerSettings.BindingOverride(ControllerControl.Yaw, ControllerScheme.Joystick));
                Assert.AreEqual(4, changes);

                // Whitespace/null also clears the override.
                ControllerSettings.SetBinding(ControllerControl.Arm, ControllerScheme.Joystick, "   ");
                Assert.IsNull(ControllerSettings.BindingOverride(ControllerControl.Arm, ControllerScheme.Joystick));
                Assert.AreEqual(5, changes);
            }
            finally
            {
                ControllerSettings.Changed -= Count;
            }
        }

        [Test]
        public void AxisInversionIsSavedLoadedAndIgnoredForButtons()
        {
            int changes = 0;
            void Count() => changes++;
            ControllerSettings.Changed += Count;
            try
            {
                var store = new MemorySettingsStore();
                GameSettings.UseStore(store);

                ControllerSettings.SetInverted(ControllerControl.Throttle, true);
                ControllerSettings.SetInverted(ControllerControl.Yaw, true);
                Assert.AreEqual(2, changes);
                Assert.IsTrue(ControllerSettings.HasOverrides);

                // Repeating the same state is quiet.
                ControllerSettings.SetInverted(ControllerControl.Yaw, true);
                Assert.AreEqual(2, changes);

                // Buttons cannot be inverted.
                foreach (ControllerControl button in ControllerSettings.Buttons)
                {
                    ControllerSettings.SetInverted(button, true);
                    Assert.IsFalse(ControllerSettings.Inverted(button));
                }
                Assert.AreEqual(2, changes);

                // Survives store reload.
                GameSettings.UseStore(new MemorySettingsStore());
                Assert.IsFalse(ControllerSettings.Inverted(ControllerControl.Throttle));
                Assert.IsFalse(ControllerSettings.Inverted(ControllerControl.Yaw));

                GameSettings.UseStore(store);
                Assert.IsTrue(ControllerSettings.Inverted(ControllerControl.Throttle));
                Assert.IsTrue(ControllerSettings.Inverted(ControllerControl.Yaw));
                Assert.IsFalse(ControllerSettings.Inverted(ControllerControl.Pitch));
                Assert.IsFalse(ControllerSettings.Inverted(ControllerControl.Roll));

                ControllerSettings.SetInverted(ControllerControl.Throttle, false);
                Assert.IsFalse(ControllerSettings.Inverted(ControllerControl.Throttle));
                Assert.AreEqual(3, changes);
            }
            finally
            {
                ControllerSettings.Changed -= Count;
            }
        }

        [Test]
        public void ResetToDefaultsRestoresBindingsAndClearsInversions()
        {
            ControllerSettings.SetBinding(ControllerControl.Throttle, ControllerScheme.Joystick, "<Joystick>/ry");
            ControllerSettings.SetBinding(ControllerControl.Yaw, ControllerScheme.Joystick, "<Joystick>/rz");
            ControllerSettings.SetBinding(ControllerControl.Reset, ControllerScheme.Gamepad, "<Gamepad>/buttonEast");
            ControllerSettings.SetInverted(ControllerControl.Throttle, true);
            ControllerSettings.SetInverted(ControllerControl.Pitch, true);
            Assert.IsTrue(ControllerSettings.HasOverrides);

            int changes = 0;
            void Count() => changes++;
            ControllerSettings.Changed += Count;
            try
            {
                ControllerSettings.ResetToDefaults();
                Assert.AreEqual(1, changes);
            }
            finally
            {
                ControllerSettings.Changed -= Count;
            }

            Assert.IsFalse(ControllerSettings.HasOverrides);
            foreach (ControllerControl control in ControllerSettings.All)
            {
                Assert.IsFalse(ControllerSettings.Inverted(control));
                foreach (ControllerScheme scheme in ControllerSettings.Schemes)
                {
                    Assert.IsNull(ControllerSettings.BindingOverride(control, scheme));
                    Assert.AreEqual(ControllerSettings.DefaultPath(control, scheme), ControllerSettings.EffectivePath(control, scheme));
                }
            }
        }

        [Test]
        public void PreviewAxisAndBarsReflectThrottleRangeAndInversion()
        {
            Assert.AreEqual(0f, ControllerSettings.PreviewAxis(ControllerControl.Throttle, -1f, false), 1e-6f);
            Assert.AreEqual(0.5f, ControllerSettings.PreviewAxis(ControllerControl.Throttle, 0f, false), 1e-6f);
            Assert.AreEqual(1f, ControllerSettings.PreviewAxis(ControllerControl.Throttle, 1f, false), 1e-6f);
            Assert.AreEqual(0f, ControllerSettings.PreviewAxis(ControllerControl.Throttle, 1f, true), 1e-6f);
            Assert.AreEqual(1f, ControllerSettings.PreviewAxis(ControllerControl.Throttle, -1f, true), 1e-6f);
            Assert.AreEqual(0f, ControllerSettings.PreviewAxis(ControllerControl.Throttle, float.NaN, false), 1e-6f);

            Assert.AreEqual(0.6f, ControllerSettings.PreviewAxis(ControllerControl.Yaw, 0.6f, false), 1e-6f);
            Assert.AreEqual(-0.6f, ControllerSettings.PreviewAxis(ControllerControl.Yaw, 0.6f, true), 1e-6f);
            Assert.AreEqual(-1f, ControllerSettings.PreviewAxis(ControllerControl.Roll, -2f, false), 1e-6f);
            Assert.AreEqual(0f, ControllerSettings.PreviewAxis(ControllerControl.Pitch, float.PositiveInfinity, true), 1e-6f);

            Assert.AreEqual(50f, SettingsViewModel.ThrottleBar(0.5f), 1e-5f);
            Assert.AreEqual(0f, SettingsViewModel.ThrottleBar(float.NaN), 1e-5f);
            Assert.AreEqual((50f, 0f), SettingsViewModel.CenteredBar(0f));
            Assert.AreEqual((50f, 50f), SettingsViewModel.CenteredBar(1f));
            Assert.AreEqual((0f, 50f), SettingsViewModel.CenteredBar(-1f));
            Assert.AreEqual((25f, 25f), SettingsViewModel.CenteredBar(-0.5f));
            Assert.AreEqual((50f, 25f), SettingsViewModel.CenteredBar(0.5f));
        }

        [Test]
        public void ApplyControllerOverridesUpdatesFlightMapWithoutTouchingKeyboardBindings()
        {
            string json = File.ReadAllText(InputActionsBuilder.DefaultAssetPath);
            InputActionAsset asset = InputActionAsset.FromJson(json);
            created.Add(asset);
            InputActionMap flight = asset.FindActionMap(FlightInput.ActionMapName, throwIfNotFound: true);

            ControllerSettings.SetBinding(ControllerControl.Yaw, ControllerScheme.Joystick, "<Joystick>/rz");
            ControllerSettings.SetBinding(ControllerControl.Arm, ControllerScheme.Joystick, "<Joystick>/button5");
            ControllerSettings.SetBinding(ControllerControl.Pitch, ControllerScheme.Gamepad, "<Gamepad>/leftStick/y");

            FlightInput.ApplyControllerOverrides(flight);

            AssertEffectiveBinding(flight, FlightInput.YawActionName, InputActionsBuilder.JoystickSchemeName, "<Joystick>/rz");
            Assert.IsTrue(flight.FindAction(FlightInput.YawActionName).bindings.Where(b => b.groups == InputActionsBuilder.JoystickSchemeName)
                .All(b => b.effectivePath == "<Joystick>/rz"), "the binding by the Linux name follows the override too");
            AssertEffectiveBinding(flight, FlightInput.YawActionName, InputActionsBuilder.GamepadSchemeName, InputActionsBuilder.GamepadYawPath);
            AssertEffectiveBinding(flight, FlightInput.ArmActionName, InputActionsBuilder.JoystickSchemeName, "<Joystick>/button5");
            AssertEffectiveBinding(flight, FlightInput.ArmActionName, InputActionsBuilder.GamepadSchemeName, InputActionsBuilder.GamepadArmPath);
            AssertEffectiveBinding(flight, FlightInput.ArmActionName, InputActionsBuilder.KeyboardSchemeName, InputActionsBuilder.KeyArmPath);
            AssertEffectiveBinding(flight, FlightInput.CameraToggleActionName, InputActionsBuilder.KeyboardSchemeName, InputActionsBuilder.KeyCameraTogglePath);
            AssertEffectiveBinding(flight, FlightInput.ResetActionName, InputActionsBuilder.KeyboardSchemeName, InputActionsBuilder.KeyResetPath);
            AssertEffectiveBinding(flight, FlightInput.PitchActionName, InputActionsBuilder.GamepadSchemeName, "<Gamepad>/leftStick/y");
            AssertEffectiveBinding(flight, FlightInput.PitchActionName, InputActionsBuilder.JoystickSchemeName, InputActionsBuilder.JoystickPitchPath);

            // Keyboard axis composites stay intact.
            InputAction keyYaw = flight.FindAction(FlightInput.KeyYawActionName, throwIfNotFound: true);
            Assert.IsTrue(keyYaw.bindings.Any(b => b.effectivePath == InputActionsBuilder.KeyYawLeftPath));
            Assert.IsTrue(keyYaw.bindings.Any(b => b.effectivePath == InputActionsBuilder.KeyYawRightPath));

            // Reset restores every controller binding to its built-in path.
            ControllerSettings.ResetToDefaults();
            FlightInput.ApplyControllerOverrides(flight);

            AssertEffectiveBinding(flight, FlightInput.YawActionName, InputActionsBuilder.JoystickSchemeName, InputActionsBuilder.JoystickYawPath);
            AssertEffectiveBinding(flight, FlightInput.ArmActionName, InputActionsBuilder.JoystickSchemeName, InputActionsBuilder.JoystickArmPath);
            AssertEffectiveBinding(flight, FlightInput.PitchActionName, InputActionsBuilder.GamepadSchemeName, InputActionsBuilder.GamepadPitchPath);
            AssertEffectiveBinding(flight, FlightInput.ArmActionName, InputActionsBuilder.KeyboardSchemeName, InputActionsBuilder.KeyArmPath);
        }

        [Test]
        public void FlightInputAppliesControllerInversionWithoutInvertingKeyboard()
        {
            var go = new GameObject("FlightInputInvertTest");
            created.Add(go);
            var input = go.AddComponent<FlightInput>();

            ControllerSettings.SetInverted(ControllerControl.Throttle, true);
            ControllerSettings.SetInverted(ControllerControl.Yaw, true);
            ControllerSettings.SetInverted(ControllerControl.Pitch, false);
            ControllerSettings.SetInverted(ControllerControl.Roll, true);

            // Raw +1 on inverted throttle is idle (0); raw +0.6 on inverted yaw is negative.
            input.ApplyRawAxes(rawThrottle: 1f, rawYaw: 0.6f, rawPitch: 0.6f, rawRoll: 0.6f);
            Assert.AreEqual(0f, input.Throttle, 1e-5f);
            Assert.Less(input.Yaw, -0.5f);
            Assert.Greater(input.Pitch, 0.5f);
            Assert.Less(input.Roll, -0.5f);

            // Raw -1 on inverted throttle is full (1).
            input.ApplyRawAxes(rawThrottle: -1f, rawYaw: 0f, rawPitch: 0f, rawRoll: 0f);
            Assert.AreEqual(1f, input.Throttle, 1e-5f);

            // Keyboard yaw/roll still moves in the positive direction when pressing right/D.
            for (int i = 0; i < 50; i++)
            {
                input.ApplyRawAxes(0f, 0f, 0f, 0f);
                input.ApplyKeyboard(0f, false, 0f, 1f, 0f, 1f, 0.02f);
            }
            Assert.Greater(input.Yaw, 0.4f);
            Assert.Greater(input.Roll, 0.4f);
        }

        [Test]
        public void ControllerPageWorksWithKeyboardAndTranslatesInAllLanguages()
        {
            var go = new GameObject("Settings");
            created.Add(go);
            go.AddComponent<UIDocument>();
            var menu = go.AddComponent<SettingsPresenter>();
            menu.Configure(null);
            menu.Init();
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/Art/UI/Settings.uxml").CloneTree();
            menu.BindUi(tree);

            menu.Open();
            menu.Show(SettingsGroup.Controller);
            Assert.IsTrue(tree.Q("page-controller").ClassListContains("is-shown"));

            // Row 0: Throttle -> Right turns invert ON, Left turns invert OFF.
            menu.MoveRow(1);
            Assert.IsTrue(tree.Q("row-ctrl-throttle").ClassListContains("is-current"));
            menu.ChangeRow(1);
            Assert.IsTrue(ControllerSettings.Inverted(ControllerControl.Throttle));
            Assert.IsTrue(tree.Q<Button>("inv-ctrl-throttle").ClassListContains("is-selected"));
            menu.ChangeRow(-1);
            Assert.IsFalse(ControllerSettings.Inverted(ControllerControl.Throttle));

            // Row 1: Yaw -> Right turns invert ON; Enter starts rebind and Esc cancels without closing menu.
            menu.MoveRow(1);
            Assert.IsTrue(tree.Q("row-ctrl-yaw").ClassListContains("is-current"));
            menu.ChangeRow(1);
            Assert.IsTrue(ControllerSettings.Inverted(ControllerControl.Yaw));
            menu.ChangeRow(0);
            Assert.IsTrue(tree.Q<Button>("set-ctrl-yaw").ClassListContains("is-listening"));
            menu.OnEscape();
            Assert.IsFalse(tree.Q<Button>("set-ctrl-yaw").ClassListContains("is-listening"));
            Assert.IsTrue(menu.IsOpen, "Esc cancels rebinding before closing the settings menu");

            // Walk down to the Reset to default button (rows 2..7 = 6 steps) and press Enter.
            ControllerSettings.SetBinding(ControllerControl.Yaw, ControllerScheme.Joystick, "<Joystick>/rz");
            for (int i = 0; i < 6; i++) menu.MoveRow(1);
            Assert.IsTrue(tree.Q<Button>("ctrl-defaults").ClassListContains("is-current"));
            menu.ChangeRow(0);
            Assert.IsFalse(ControllerSettings.HasOverrides);
            Assert.IsFalse(ControllerSettings.Inverted(ControllerControl.Yaw));

            // Switch languages and verify nothing is untranslated.
            foreach (Language language in new[] { Language.English, Language.Turkish, Language.Arabic })
            {
                Loc.Set(language);
                menu.Show(SettingsGroup.Controller);
                Assert.IsNotEmpty(tree.Q<Button>("group-controller").text);
                Assert.IsNotEmpty(tree.Q<Label>("controller-status").text);
                Assert.IsNotEmpty(tree.Q<Button>("ctrl-defaults").text);
            }
            menu.Close();
            Assert.IsEmpty(Loc.Missing, "untranslated: " + string.Join(" | ", Loc.Missing));
        }

        static void AssertEffectiveBinding(InputActionMap map, string actionName, string group, string expectedPath)
        {
            InputAction action = map.FindAction(actionName, throwIfNotFound: true);
            // The first binding of a group is the built-in path; a joystick may also have its Linux name after it.
            InputBinding binding = action.bindings.First(b => b.groups == group);
            Assert.AreEqual(expectedPath, binding.effectivePath, $"{actionName} [{group}]");
        }
    
        // Issue #188: a transmitter's roll comes in the other way round; out of the box it is turned for the joystick only.
        [Test]
        public void TheJoysticksRollIsInvertedOutOfTheBoxAndNothingElse()
        {
            foreach (ControllerControl control in ControllerSettings.All)
                foreach (ControllerScheme scheme in ControllerSettings.Schemes)
                    Assert.AreEqual(control == ControllerControl.Roll && scheme == ControllerScheme.Joystick ? "invert" : null,
                        ControllerSettings.DefaultProcessors(control, scheme), $"{control} {scheme}");

            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(InputActionsBuilder.DefaultAssetPath);
            Assert.IsNotNull(asset);
            var roll = asset.FindAction(FlightInput.ActionMapName + "/" + ControllerSettings.ActionName(ControllerControl.Roll), true);
            foreach (var binding in roll.bindings)
                Assert.AreEqual(binding.groups == InputActionsBuilder.JoystickSchemeName ? "invert" : null,
                    string.IsNullOrEmpty(binding.processors) ? null : binding.processors, binding.path);
            var pitch = asset.FindAction(FlightInput.ActionMapName + "/" + ControllerSettings.ActionName(ControllerControl.Pitch), true);
            foreach (var binding in pitch.bindings)
                Assert.IsTrue(string.IsNullOrEmpty(binding.processors), binding.path);
        }
}
}
