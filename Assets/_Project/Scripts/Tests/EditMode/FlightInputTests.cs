using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FlyZone.Drone.Input;
using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.Tests.EditMode
{
    /// <summary>
    /// Unit tests for <see cref="InputShaping"/>, <see cref="ArmGuard"/>, <see cref="AxisCalibration"/>,
    /// <see cref="InputCalibration"/>, <see cref="DefaultInputCalibrationBuilder"/> and
    /// <see cref="InputActionsBuilder"/>.
    /// </summary>
    public class FlightInputTests
    {
        private InputCalibration _calibration;

        [SetUp]
        public void SetUp()
        {
            _calibration = ScriptableObject.CreateInstance<InputCalibration>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_calibration != null)
            {
                UnityEngine.Object.DestroyImmediate(_calibration);
                _calibration = null;
            }
        }

        [TestCase(0f, 0.1f)]
        [TestCase(0.05f, 0.1f)]
        [TestCase(-0.05f, 0.1f)]
        [TestCase(0.1f, 0.1f)]
        [TestCase(-0.1f, 0.1f)]
        public void Deadzone_ReturnsZeroInsideAndAtBoundary(float input, float deadzone)
        {
            Assert.That(InputShaping.ApplyDeadzone(input, deadzone), Is.EqualTo(0f));
        }

        [Test]
        public void Deadzone_RescalesContinuouslyToUnitEndpoints()
        {
            const float dz = 0.2f;
            Assert.That(InputShaping.ApplyDeadzone(1f, dz), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(InputShaping.ApplyDeadzone(-1f, dz), Is.EqualTo(-1f).Within(1e-5f));
            Assert.That(InputShaping.ApplyDeadzone(0.6f, dz), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(InputShaping.ApplyDeadzone(-0.6f, dz), Is.EqualTo(-0.5f).Within(1e-5f));

            float justAbove = InputShaping.ApplyDeadzone(dz + 1e-4f, dz);
            Assert.That(justAbove, Is.GreaterThan(0f).And.LessThan(0.001f));
        }

        [TestCase(-1f)]
        [TestCase(-0.37f)]
        [TestCase(0f)]
        [TestCase(0.42f)]
        [TestCase(1f)]
        public void Deadzone_ZeroIsIdentity(float input)
        {
            Assert.That(InputShaping.ApplyDeadzone(input, 0f), Is.EqualTo(input).Within(1e-6f));
        }

        [Test]
        public void Deadzone_IsOddSymmetricAndHandlesInvalidInputs()
        {
            Assert.That(InputShaping.ApplyDeadzone(-0.73f, 0.15f),
                Is.EqualTo(-InputShaping.ApplyDeadzone(0.73f, 0.15f)).Within(1e-6f));
            Assert.That(InputShaping.ApplyDeadzone(1.8f, 0.1f), Is.EqualTo(1f).Within(1e-6f));
            Assert.That(InputShaping.ApplyDeadzone(-1.8f, 0.1f), Is.EqualTo(-1f).Within(1e-6f));
            Assert.That(InputShaping.ApplyDeadzone(float.NaN, 0.1f), Is.EqualTo(0f));
            Assert.That(InputShaping.ApplyDeadzone(float.PositiveInfinity, 0.1f), Is.EqualTo(0f));
        }

        [TestCase(0f)]
        [TestCase(0.25f)]
        [TestCase(0.5f)]
        [TestCase(0.75f)]
        [TestCase(1f)]
        public void Expo_PreservesEndpoints(float expo)
        {
            Assert.That(InputShaping.ApplyExpo(-1f, expo), Is.EqualTo(-1f).Within(1e-6f));
            Assert.That(InputShaping.ApplyExpo(0f, expo), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(InputShaping.ApplyExpo(1f, expo), Is.EqualTo(1f).Within(1e-6f));
        }

        [TestCase(0f)]
        [TestCase(0.3f)]
        [TestCase(0.6f)]
        [TestCase(1f)]
        public void Expo_IsStrictlyMonotonicOnUnitInterval(float expo)
        {
            const int steps = 200;
            float previous = InputShaping.ApplyExpo(-1f, expo);
            for (int i = 1; i <= steps; i++)
            {
                float x = -1f + (2f * i / steps);
                float current = InputShaping.ApplyExpo(x, expo);
                Assert.That(current, Is.GreaterThan(previous),
                    $"Expo({x}, {expo}) = {current} was not greater than previous {previous}.");
                previous = current;
            }
        }

        [Test]
        public void Expo_MatchesFormulaAndHandlesInvalidInputs()
        {
            Assert.That(InputShaping.ApplyExpo(0.5f, 0f), Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(InputShaping.ApplyExpo(0.5f, 1f), Is.EqualTo(0.125f).Within(1e-6f));
            Assert.That(InputShaping.ApplyExpo(0.5f, 0.4f), Is.EqualTo(0.5f * 0.6f + 0.125f * 0.4f).Within(1e-6f));
            Assert.That(InputShaping.ApplyExpo(-0.6f, 0.5f),
                Is.EqualTo(-InputShaping.ApplyExpo(0.6f, 0.5f)).Within(1e-6f));
            Assert.That(InputShaping.ApplyExpo(2f, 0.5f), Is.EqualTo(1f).Within(1e-6f));
            Assert.That(InputShaping.ApplyExpo(float.NaN, 0.5f), Is.EqualTo(0f));
        }

        [Test]
        public void Invert_FlipsSignOnlyWhenEnabled()
        {
            Assert.That(InputShaping.ApplyInvert(0.4f, false), Is.EqualTo(0.4f));
            Assert.That(InputShaping.ApplyInvert(0.4f, true), Is.EqualTo(-0.4f));
            Assert.That(InputShaping.ApplyInvert(-0.4f, true), Is.EqualTo(0.4f));
            Assert.That(InputShaping.ApplyInvert(0f, true), Is.EqualTo(0f));
            Assert.That(InputShaping.ApplyInvert(float.NaN, true), Is.EqualTo(0f));
        }

        [Test]
        public void ShapeAxisAndThrottle_RespectInversion()
        {
            var invertedAxis = new AxisCalibration(-1f, 0f, 1f, deadzone: 0f, expo: 0f, invert: true);
            Assert.That(InputShaping.ShapeAxis(0.6f, in invertedAxis), Is.EqualTo(-0.6f).Within(1e-6f));
            Assert.That(InputShaping.ShapeThrottle(1f, in invertedAxis), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(InputShaping.ShapeThrottle(-1f, in invertedAxis), Is.EqualTo(1f).Within(1e-6f));
            Assert.That(InputShaping.ShapeThrottle(0f, in invertedAxis), Is.EqualTo(0.5f).Within(1e-6f));
        }

        [TestCase(-1f, 0f)]
        [TestCase(-0.5f, 0.25f)]
        [TestCase(0f, 0.5f)]
        [TestCase(0.5f, 0.75f)]
        [TestCase(1f, 1f)]
        [TestCase(-2f, 0f)]
        [TestCase(2f, 1f)]
        public void RemapThrottle_MapsBipolarRangeToUnitRange(float input, float expected)
        {
            Assert.That(InputShaping.RemapThrottle(input), Is.EqualTo(expected).Within(1e-6f));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void RemapThrottle_ReturnsZeroForNonFiniteInputs(float invalid)
        {
            Assert.That(InputShaping.RemapThrottle(invalid), Is.EqualTo(0f));
        }

        [Test]
        public void Normalize_MapsAsymmetricAndArbitraryRanges()
        {
            Assert.That(InputShaping.Normalize(-0.8f, -0.8f, 0.1f, 0.9f), Is.EqualTo(-1f).Within(1e-6f));
            Assert.That(InputShaping.Normalize(0.1f, -0.8f, 0.1f, 0.9f), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(InputShaping.Normalize(0.9f, -0.8f, 0.1f, 0.9f), Is.EqualTo(1f).Within(1e-6f));
            Assert.That(InputShaping.Normalize(0.5f, -0.8f, 0.1f, 0.9f), Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(InputShaping.Normalize(-0.35f, -0.8f, 0.1f, 0.9f), Is.EqualTo(-0.5f).Within(1e-6f));
            Assert.That(InputShaping.Normalize(-2f, -0.8f, 0.1f, 0.9f), Is.EqualTo(-1f).Within(1e-6f));
            Assert.That(InputShaping.Normalize(2f, -0.8f, 0.1f, 0.9f), Is.EqualTo(1f).Within(1e-6f));

            Assert.That(InputShaping.Normalize(1000f, 1000f, 1500f, 2000f), Is.EqualTo(-1f).Within(1e-6f));
            Assert.That(InputShaping.Normalize(1500f, 1000f, 1500f, 2000f), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(InputShaping.Normalize(2000f, 1000f, 1500f, 2000f), Is.EqualTo(1f).Within(1e-6f));
        }

        [Test]
        public void Normalize_ReturnsZeroForDegenerateOrNonFiniteInputs()
        {
            Assert.That(InputShaping.Normalize(0f, 0f, 0f, 0f), Is.EqualTo(0f));
            Assert.That(InputShaping.Normalize(0.5f, 1f, 0f, -1f), Is.EqualTo(0f));
            Assert.That(InputShaping.Normalize(float.NaN, -1f, 0f, 1f), Is.EqualTo(0f));
            Assert.That(InputShaping.Normalize(0f, float.NaN, 0f, 1f), Is.EqualTo(0f));
        }

        [Test]
        public void ShapeAxisAndThrottle_RunFullPipeline()
        {
            var axisCal = new AxisCalibration(1000f, 1500f, 2000f, deadzone: 0.2f, expo: 0.5f, invert: false);
            // 1800 -> normalized 0.6 -> deadzone (0.6 - 0.2) / 0.8 = 0.5 -> expo 0.5*0.5 + 0.125*0.5 = 0.3125
            Assert.That(InputShaping.ShapeAxis(1800f, in axisCal), Is.EqualTo(0.3125f).Within(1e-5f));

            var throttleCal = new AxisCalibration(1000f, 1500f, 2000f, deadzone: 0.1f, expo: 0f, invert: false);
            Assert.That(InputShaping.ShapeThrottle(1050f, in throttleCal), Is.EqualTo(0f));
            Assert.That(InputShaping.ShapeThrottle(2000f, in throttleCal), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(InputShaping.ShapeThrottle(float.NaN, in throttleCal), Is.EqualTo(0f));
        }

        [Test]
        public void ArmGuard_RequiresThrottleBelowThreshold()
        {
            var guard = new ArmGuard();
            Assert.That(guard.IsArmed, Is.False);

            const float threshold = 0.05f;
            Assert.That(ArmGuard.CanArm(0f, threshold), Is.True);
            Assert.That(ArmGuard.CanArm(0.049f, threshold), Is.True);
            Assert.That(ArmGuard.CanArm(threshold, threshold), Is.False);
            Assert.That(ArmGuard.CanArm(0.5f, threshold), Is.False);
            Assert.That(ArmGuard.CanArm(float.NaN, threshold), Is.False);
            Assert.That(ArmGuard.CanArm(0f, float.NaN), Is.False);

            Assert.That(guard.TryArm(threshold, threshold), Is.False);
            Assert.That(guard.IsArmed, Is.False);

            Assert.That(guard.TryArm(0.01f, threshold), Is.True);
            Assert.That(guard.IsArmed, Is.True);
        }

        [Test]
        public void ArmGuard_DisarmsAtAnyThrottleAndToggleFollowsGuard()
        {
            var guard = new ArmGuard();
            _calibration.ArmThrottleThreshold = 0.08f;

            Assert.That(guard.TryToggle(0.2f, _calibration.ArmThrottleThreshold), Is.False);
            Assert.That(guard.IsArmed, Is.False);

            Assert.That(guard.TryToggle(0.02f, _calibration.ArmThrottleThreshold), Is.True);
            Assert.That(guard.IsArmed, Is.True);

            // Disarming must succeed even at full throttle.
            Assert.That(guard.TryToggle(1.0f, _calibration.ArmThrottleThreshold), Is.True);
            Assert.That(guard.IsArmed, Is.False);
            Assert.That(guard.Disarm(), Is.False);
        }

        [Test]
        public void Calibration_ClampValuesFixesInvalidSettings()
        {
            _calibration.Yaw = new AxisCalibration(min: 2f, center: 5f, max: 1f, deadzone: 2f, expo: -1f, invert: false);
            _calibration.Pitch = new AxisCalibration(float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.NaN, 3f, false);
            _calibration.ArmThrottleThreshold = float.NaN;

            _calibration.ClampValues();

            Assert.That(_calibration.Yaw.max, Is.EqualTo(_calibration.Yaw.min));
            Assert.That(_calibration.Yaw.center, Is.EqualTo(_calibration.Yaw.min));
            Assert.That(_calibration.Yaw.deadzone, Is.EqualTo(AxisCalibration.MaxDeadzone));
            Assert.That(_calibration.Yaw.expo, Is.EqualTo(0f));

            Assert.That(_calibration.Pitch.min, Is.EqualTo(AxisCalibration.DefaultMin));
            Assert.That(_calibration.Pitch.center, Is.EqualTo(AxisCalibration.DefaultCenter));
            Assert.That(_calibration.Pitch.max, Is.EqualTo(AxisCalibration.DefaultMax));
            Assert.That(_calibration.Pitch.deadzone, Is.EqualTo(0f));
            Assert.That(_calibration.Pitch.expo, Is.EqualTo(1f));

            Assert.That(_calibration.ArmThrottleThreshold, Is.EqualTo(InputCalibration.DefaultArmThrottleThreshold));

            _calibration.ApplyDefaults();
            Assert.That(_calibration.Yaw.deadzone, Is.EqualTo(AxisCalibration.DefaultCenteredDeadzone));
            Assert.That(_calibration.Throttle.deadzone, Is.EqualTo(AxisCalibration.DefaultThrottleDeadzone));
        }

        [Test]
        public void EverySerializedField_HasNonEmptyTooltip()
        {
            AssertAllSerializedFieldsHaveTooltips(typeof(AxisCalibration));
            AssertAllSerializedFieldsHaveTooltips(typeof(InputCalibration));
            AssertAllSerializedFieldsHaveTooltips(typeof(FlightInput));
        }

        [Test]
        public void DefaultInputCalibrationBuilder_BuildAtPath_IsIdempotentAndPreservesTunedValues()
        {
            string tempPath = AssetDatabase.GenerateUniqueAssetPath(
                "Assets/_Project/Data/Drone/InputCalibration_BuilderTest.asset");

            try
            {
                InputCalibration first = DefaultInputCalibrationBuilder.BuildAtPath(tempPath);
                string firstGuid = AssetDatabase.AssetPathToGUID(tempPath);
                Assert.That(first, Is.Not.Null);
                Assert.That(firstGuid, Is.Not.Empty);

                first.ArmThrottleThreshold = 0.12f;
                EditorUtility.SetDirty(first);

                InputCalibration second = DefaultInputCalibrationBuilder.BuildAtPath(tempPath);
                string secondGuid = AssetDatabase.AssetPathToGUID(tempPath);

                Assert.That(second, Is.SameAs(first));
                Assert.That(secondGuid, Is.EqualTo(firstGuid));
                Assert.That(second.ArmThrottleThreshold, Is.EqualTo(0.12f).Within(1e-6f));
            }
            finally
            {
                if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(tempPath)))
                {
                    AssetDatabase.DeleteAsset(tempPath);
                }
            }
        }

        [Test]
        public void InputActionsBuilder_BuildAtPath_CreatesExpectedFlightMapAndIsIdempotent()
        {
            const string tempFolder = "Assets/_Project/Settings/Input";
            bool folderExisted = AssetDatabase.IsValidFolder(tempFolder);
            const string candidatePath = tempFolder + "/FlyZone_BuilderTest.inputactions";
            // GenerateUniqueAssetPath returns "" when the folder does not exist yet.
            string tempPath = folderExisted ? AssetDatabase.GenerateUniqueAssetPath(candidatePath) : candidatePath;
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string fullPath = Path.Combine(projectRoot, tempPath);

            try
            {
                InputActionAsset first = InputActionsBuilder.BuildAtPath(tempPath);
                string firstGuid = AssetDatabase.AssetPathToGUID(tempPath);
                Assert.That(first, Is.Not.Null);
                Assert.That(firstGuid, Is.Not.Empty);
                string firstJson = File.ReadAllText(fullPath);

                Assert.That(first.controlSchemes.Any(s => s.name == InputActionsBuilder.GamepadSchemeName), Is.True);
                Assert.That(first.controlSchemes.Any(s => s.name == InputActionsBuilder.JoystickSchemeName), Is.True);
                Assert.That(first.controlSchemes.Any(s => s.name == InputActionsBuilder.KeyboardSchemeName), Is.True);

                InputActionMap flight = first.FindActionMap(FlightInput.ActionMapName, throwIfNotFound: false);
                Assert.That(flight, Is.Not.Null);
                Assert.That(flight.actions.Count, Is.EqualTo(11));

                AssertAxisAction(flight, FlightInput.ThrottleActionName,
                    InputActionsBuilder.GamepadThrottlePath, InputActionsBuilder.JoystickThrottlePath);
                AssertAxisAction(flight, FlightInput.YawActionName,
                    InputActionsBuilder.GamepadYawPath, InputActionsBuilder.JoystickYawPath);
                AssertAxisAction(flight, FlightInput.PitchActionName,
                    InputActionsBuilder.GamepadPitchPath, InputActionsBuilder.JoystickPitchPath);
                AssertAxisAction(flight, FlightInput.RollActionName,
                    InputActionsBuilder.GamepadRollPath, InputActionsBuilder.JoystickRollPath);

                AssertButtonAction(flight, FlightInput.ArmActionName,
                    InputActionsBuilder.GamepadArmPath, InputActionsBuilder.JoystickArmPath);
                AssertButtonAction(flight, FlightInput.CameraToggleActionName,
                    InputActionsBuilder.GamepadCameraTogglePath, InputActionsBuilder.JoystickCameraTogglePath);
                AssertButtonAction(flight, FlightInput.ResetActionName,
                    InputActionsBuilder.GamepadResetPath, InputActionsBuilder.JoystickResetPath);

                AssertKeyboardButton(flight, FlightInput.ArmActionName, InputActionsBuilder.KeyArmPath);
                AssertKeyboardButton(flight, FlightInput.CameraToggleActionName, InputActionsBuilder.KeyCameraTogglePath);
                AssertKeyboardButton(flight, FlightInput.ResetActionName, InputActionsBuilder.KeyResetPath);
                AssertKeyAxis(flight, FlightInput.KeyThrottleActionName, InputActionsBuilder.KeyThrottleDownPath, InputActionsBuilder.KeyThrottleUpPath);
                AssertKeyAxis(flight, FlightInput.KeyYawActionName, InputActionsBuilder.KeyYawLeftPath, InputActionsBuilder.KeyYawRightPath);
                AssertKeyAxis(flight, FlightInput.KeyPitchActionName, InputActionsBuilder.KeyPitchBackPath, InputActionsBuilder.KeyPitchForwardPath);
                AssertKeyAxis(flight, FlightInput.KeyRollActionName, InputActionsBuilder.KeyRollLeftPath, InputActionsBuilder.KeyRollRightPath);

                InputActionAsset second = InputActionsBuilder.BuildAtPath(tempPath);
                string secondGuid = AssetDatabase.AssetPathToGUID(tempPath);
                string secondJson = File.ReadAllText(fullPath);

                Assert.That(second, Is.Not.Null);
                Assert.That(secondGuid, Is.EqualTo(firstGuid));
                Assert.That(secondJson, Is.EqualTo(firstJson), "Rerunning the builder should not churn IDs or rewrite identical JSON.");
            }
            finally
            {
                if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(tempPath)))
                {
                    AssetDatabase.DeleteAsset(tempPath);
                }

                if (!folderExisted && AssetDatabase.IsValidFolder(tempFolder))
                {
                    AssetDatabase.DeleteAsset(tempFolder);
                }
            }
        }

        private static void AssertAxisAction(
            InputActionMap map,
            string actionName,
            string gamepadPath,
            string joystickPath)
        {
            InputAction action = map.FindAction(actionName, throwIfNotFound: false);
            Assert.That(action, Is.Not.Null, $"Missing axis action '{actionName}'.");
            Assert.That(action.type, Is.EqualTo(InputActionType.Value), actionName);
            Assert.That(action.expectedControlType, Is.EqualTo("Axis"), actionName);
            Assert.That(action.wantsInitialStateCheck, Is.True, actionName);
            Assert.That(action.bindings.Any(b => b.path == gamepadPath && b.groups == InputActionsBuilder.GamepadSchemeName),
                Is.True, $"{actionName} missing gamepad binding {gamepadPath}.");
            Assert.That(action.bindings.Any(b => b.path == joystickPath && b.groups == InputActionsBuilder.JoystickSchemeName),
                Is.True, $"{actionName} missing joystick binding {joystickPath}.");
        }

        private static void AssertKeyboardButton(InputActionMap map, string actionName, string keyPath)
        {
            InputAction action = map.FindAction(actionName, throwIfNotFound: false);
            Assert.That(action.bindings.Any(b => b.path == keyPath && b.groups == InputActionsBuilder.KeyboardSchemeName),
                Is.True, $"{actionName} missing keyboard binding {keyPath}.");
        }

        private static void AssertKeyAxis(InputActionMap map, string actionName, string negativePath, string positivePath)
        {
            InputAction action = map.FindAction(actionName, throwIfNotFound: false);
            Assert.That(action, Is.Not.Null, $"Missing keyboard axis '{actionName}'.");
            Assert.That(action.type, Is.EqualTo(InputActionType.Value), actionName);
            Assert.That(action.bindings.Any(b => b.isComposite && b.path == "1DAxis"), Is.True, actionName);
            Assert.That(action.bindings.Any(b => b.isPartOfComposite && string.Equals(b.name, "negative", StringComparison.OrdinalIgnoreCase) && b.path == negativePath
                && b.groups == InputActionsBuilder.KeyboardSchemeName), Is.True, $"{actionName} negative should be {negativePath}.");
            Assert.That(action.bindings.Any(b => b.isPartOfComposite && string.Equals(b.name, "positive", StringComparison.OrdinalIgnoreCase) && b.path == positivePath
                && b.groups == InputActionsBuilder.KeyboardSchemeName), Is.True, $"{actionName} positive should be {positivePath}.");
        }

        private static void AssertButtonAction(
            InputActionMap map,
            string actionName,
            string gamepadPath,
            string joystickPath)
        {
            InputAction action = map.FindAction(actionName, throwIfNotFound: false);
            Assert.That(action, Is.Not.Null, $"Missing button action '{actionName}'.");
            Assert.That(action.type, Is.EqualTo(InputActionType.Button), actionName);
            Assert.That(action.expectedControlType, Is.EqualTo("Button"), actionName);
            Assert.That(action.bindings.Any(b => b.path == gamepadPath && b.groups == InputActionsBuilder.GamepadSchemeName),
                Is.True, $"{actionName} missing gamepad binding {gamepadPath}.");
            Assert.That(action.bindings.Any(b => b.path == joystickPath && b.groups == InputActionsBuilder.JoystickSchemeName),
                Is.True, $"{actionName} missing joystick binding {joystickPath}.");
        }

        private static void AssertAllSerializedFieldsHaveTooltips(Type type)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (FieldInfo field in type.GetFields(flags))
            {
                bool isSerialized = field.IsDefined(typeof(SerializeField), false)
                    || (field.IsPublic && !field.IsDefined(typeof(NonSerializedAttribute), false));
                if (!isSerialized)
                {
                    continue;
                }

                var tooltip = (TooltipAttribute)Attribute.GetCustomAttribute(field, typeof(TooltipAttribute));
                Assert.That(tooltip, Is.Not.Null, $"{type.Name}.{field.Name} is missing [Tooltip].");
                Assert.That(tooltip.tooltip, Is.Not.Null.And.Not.Empty, $"{type.Name}.{field.Name} has an empty [Tooltip].");
            }
        }
    }
}
