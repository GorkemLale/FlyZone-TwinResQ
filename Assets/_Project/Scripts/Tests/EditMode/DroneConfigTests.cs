using System;
using System.Reflection;
using FlyZone.Drone;
using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    /// <summary>
    /// Unit tests for <see cref="DroneConfig"/>, <see cref="DroneConfigMath"/>, <see cref="PidGains"/>,
    /// and <see cref="DefaultDroneConfigBuilder"/>.
    /// </summary>
    public class DroneConfigTests
    {
        private DroneConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<DroneConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null)
            {
                UnityEngine.Object.DestroyImmediate(_config);
                _config = null;
            }
        }

        [Test]
        public void Defaults_TotalMassIsThreeKilograms()
        {
            Assert.That(_config.TotalMass, Is.EqualTo(3.0f).Within(0.05f));
        }

        [Test]
        public void Defaults_HoverThrottleIsSixtyPercent()
        {
            Assert.That(_config.HoverThrottle, Is.EqualTo(0.60f).Within(0.02f));
        }

        [Test]
        public void Defaults_ThrustToWeightMatchesInverseHoverThrottle()
        {
            float expectedTwr = 1f / _config.HoverThrottle;
            Assert.That(_config.ThrustToWeight, Is.EqualTo(expectedTwr).Within(0.001f));
            Assert.That(_config.ThrustToWeight, Is.GreaterThan(1f));
        }

        [Test]
        public void Defaults_PhysicalParametersArePositive()
        {
            Assert.That(_config.ArmLength, Is.GreaterThan(0f));
            Assert.That(_config.MotorMaxThrust, Is.GreaterThan(0f));
            Assert.That(_config.MotorTimeConstant, Is.GreaterThan(0f));
            Assert.That(_config.LinearDrag, Is.GreaterThanOrEqualTo(0f));
            Assert.That(_config.AngularDrag, Is.GreaterThanOrEqualTo(0f));
            Assert.That(_config.YawTorqueCoefficient, Is.GreaterThanOrEqualTo(0f));
            Assert.That(_config.MaxRollRate, Is.GreaterThan(0f));
            Assert.That(_config.MaxPitchRate, Is.GreaterThan(0f));
            Assert.That(_config.MaxYawRate, Is.GreaterThan(0f));
            Assert.That(_config.MaxTiltAngle, Is.GreaterThan(0f));
            Assert.That(_config.TotalMaxThrust, Is.EqualTo(_config.MotorMaxThrust * DroneConfigMath.QuadcopterMotorCount).Within(0.001f));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(-100f)]
        [TestCase(float.NaN)]
        public void ClampValues_ClampsMassTauAndMaxThrustToPositive(float invalidValue)
        {
            _config.TotalMass = invalidValue;
            _config.ArmLength = invalidValue;
            _config.MotorMaxThrust = invalidValue;
            _config.MotorTimeConstant = invalidValue;

            _config.ClampValues();

            Assert.That(_config.TotalMass, Is.GreaterThan(0f));
            Assert.That(_config.ArmLength, Is.GreaterThan(0f));
            Assert.That(_config.MotorMaxThrust, Is.GreaterThan(0f));
            Assert.That(_config.MotorTimeConstant, Is.GreaterThan(0f));
        }

        [Test]
        public void ClampValues_ClampsNonNegativeFieldsAndTiltAngle()
        {
            _config.LinearDrag = -2f;
            _config.AngularDrag = -3f;
            _config.YawTorqueCoefficient = -0.5f;
            _config.MaxRollRate = -10f;
            _config.MaxPitchRate = -20f;
            _config.MaxYawRate = -30f;
            _config.MaxTiltAngle = 120f;
            _config.AttitudeRollPid = new PidGains(-1f, -2f, -3f, -4f);
            _config.RateYawPid = new PidGains(-0.1f, float.NaN, -0.2f, -0.3f);

            _config.ClampValues();

            Assert.That(_config.LinearDrag, Is.EqualTo(0f));
            Assert.That(_config.AngularDrag, Is.EqualTo(0f));
            Assert.That(_config.YawTorqueCoefficient, Is.EqualTo(0f));
            Assert.That(_config.MaxRollRate, Is.EqualTo(0f));
            Assert.That(_config.MaxPitchRate, Is.EqualTo(0f));
            Assert.That(_config.MaxYawRate, Is.EqualTo(0f));
            Assert.That(_config.MaxTiltAngle, Is.EqualTo(DroneConfig.MaxAllowedTiltAngleDeg));
            Assert.That(_config.AttitudeRollPid.kp, Is.EqualTo(0f));
            Assert.That(_config.AttitudeRollPid.ki, Is.EqualTo(0f));
            Assert.That(_config.AttitudeRollPid.kd, Is.EqualTo(0f));
            Assert.That(_config.AttitudeRollPid.maxIntegral, Is.EqualTo(0f));
            Assert.That(_config.RateYawPid.kp, Is.EqualTo(0f));
            Assert.That(_config.RateYawPid.ki, Is.EqualTo(0f));
            Assert.That(_config.RateYawPid.kd, Is.EqualTo(0f));
            Assert.That(_config.RateYawPid.maxIntegral, Is.EqualTo(0f));
        }

        [Test]
        public void ApplyDefaults_RestoresModifiedValues()
        {
            _config.TotalMass = 9.5f;
            _config.MotorMaxThrust = 50f;
            _config.MaxTiltAngle = 10f;

            _config.ApplyDefaults();

            Assert.That(_config.TotalMass, Is.EqualTo(DroneConfig.DefaultTotalMassKg));
            Assert.That(_config.MotorMaxThrust, Is.EqualTo(DroneConfig.DefaultMotorMaxThrustN));
            Assert.That(_config.MaxTiltAngle, Is.EqualTo(DroneConfig.DefaultMaxTiltAngleDeg));
        }

        [Test]
        public void Math_HoverThrottleAndThrustToWeight_ComputeExpectedValues()
        {
            float hover = DroneConfigMath.HoverThrottle(2.0f, 9.81f);
            float twr = DroneConfigMath.ThrustToWeight(2.0f, 9.81f);

            Assert.That(hover, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(twr, Is.EqualTo(2.0f).Within(0.0001f));
        }

        [Test]
        public void Math_HoverThrottleAndThrustToWeight_ReturnZeroOnInvalidInputs()
        {
            Assert.That(DroneConfigMath.HoverThrottle(0f, 10f), Is.EqualTo(0f));
            Assert.That(DroneConfigMath.HoverThrottle(3f, 0f), Is.EqualTo(0f));
            Assert.That(DroneConfigMath.HoverThrottle(3f, -5f), Is.EqualTo(0f));
            Assert.That(DroneConfigMath.HoverThrottle(3f, 10f, 0), Is.EqualTo(0f));
            Assert.That(DroneConfigMath.ThrustToWeight(0f, 10f), Is.EqualTo(0f));
            Assert.That(DroneConfigMath.ThrustToWeight(-1f, 10f), Is.EqualTo(0f));
            Assert.That(DroneConfigMath.ThrustToWeight(3f, float.NaN), Is.EqualTo(0f));
        }

        [Test]
        public void EverySerializedField_HasNonEmptyTooltip()
        {
            AssertAllSerializedFieldsHaveTooltips(typeof(DroneConfig));
            AssertAllSerializedFieldsHaveTooltips(typeof(PidGains));
        }

        [Test]
        public void Builder_BuildAtPath_IsIdempotentAndKeepsTunedValues()
        {
            string tempPath = AssetDatabase.GenerateUniqueAssetPath(
                "Assets/_Project/Data/Drone/ZD550_BuilderTest.asset");

            try
            {
                DroneConfig first = DefaultDroneConfigBuilder.BuildAtPath(tempPath);
                string firstGuid = AssetDatabase.AssetPathToGUID(tempPath);
                Assert.That(first, Is.Not.Null);
                Assert.That(firstGuid, Is.Not.Empty);

                first.TotalMass = 8.0f;
                EditorUtility.SetDirty(first);

                DroneConfig second = DefaultDroneConfigBuilder.BuildAtPath(tempPath);
                string secondGuid = AssetDatabase.AssetPathToGUID(tempPath);

                Assert.That(second, Is.SameAs(first));
                Assert.That(secondGuid, Is.EqualTo(firstGuid));
                Assert.That(second.TotalMass, Is.EqualTo(8.0f), "A rerun must not overwrite tuned values.");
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
        public void ClampValues_ReplacesInfinityWithMinimum()
        {
            _config.TotalMass = float.PositiveInfinity;
            _config.MotorMaxThrust = float.NegativeInfinity;

            _config.ClampValues();

            Assert.That(_config.TotalMass, Is.EqualTo(DroneConfig.MinMassKg));
            Assert.That(_config.MotorMaxThrust, Is.EqualTo(DroneConfig.MinMotorMaxThrustN));
            Assert.That(DroneConfigMath.HoverThrottle(float.PositiveInfinity, 10f), Is.EqualTo(0f));
        }

        [Test]
        public void DefaultAsset_ExistsAndMeetsAcceptanceTolerances()
        {
            var asset = AssetDatabase.LoadAssetAtPath<DroneConfig>(DefaultDroneConfigBuilder.DefaultAssetPath);

            Assert.That(asset, Is.Not.Null, "Run FlyZone/Build/Default Drone Config to create the default asset.");
            Assert.That(asset.TotalMass, Is.EqualTo(3.0f).Within(0.05f));
            Assert.That(asset.HoverThrottle, Is.EqualTo(0.60f).Within(0.02f));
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
