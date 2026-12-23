using System;
using System.Collections.Generic;
using System.Reflection;
using FlyZone.Core;
using FlyZone.Drone;
using FlyZone.EditorTools;
using NUnit.Framework;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    /// <summary>
    /// Unit tests for <see cref="CameraModeState"/>, <see cref="CameraGroundClearance"/>,
    /// <see cref="CameraSettings"/>, <see cref="DefaultCameraSettingsBuilder"/>, and <see cref="DroneCameraRig"/>.
    /// </summary>
    public class DroneCameraTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                UnityEngine.Object obj = _createdObjects[i];
                if (obj != null)
                {
                    UnityEngine.Object.DestroyImmediate(obj);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void ModeState_DefaultsToChaseAndTogglesBetweenChaseAndFpv()
        {
            var events = new List<CameraMode>();
            var logs = new List<string>();
            var state = new CameraModeState(log: logs.Add);
            state.Changed += events.Add;

            Assert.That(state.CurrentMode, Is.EqualTo(CameraMode.Chase));

            CameraMode afterFirst = state.Toggle();
            CameraMode afterSecond = state.Toggle();

            Assert.That(afterFirst, Is.EqualTo(CameraMode.Fpv));
            Assert.That(afterSecond, Is.EqualTo(CameraMode.Chase));
            Assert.That(state.CurrentMode, Is.EqualTo(CameraMode.Chase));
            Assert.That(events, Is.EqualTo(new[] { CameraMode.Fpv, CameraMode.Chase }));
            Assert.That(logs.Count, Is.EqualTo(2));
            Assert.That(logs[0], Does.Contain("Chase").And.Contain("Fpv"));
            Assert.That(logs[1], Does.Contain("Fpv").And.Contain("Chase"));
        }

        [Test]
        public void ModeState_SetMode_IgnoresNoOpTransitions()
        {
            int eventCount = 0;
            int logCount = 0;
            var state = new CameraModeState(CameraMode.Fpv, _ => logCount++);
            state.Changed += _ => eventCount++;

            Assert.That(state.SetMode(CameraMode.Fpv), Is.False);
            Assert.That(eventCount, Is.EqualTo(0));
            Assert.That(logCount, Is.EqualTo(0));

            Assert.That(state.SetMode(CameraMode.Chase), Is.True);
            Assert.That(state.CurrentMode, Is.EqualTo(CameraMode.Chase));
            Assert.That(eventCount, Is.EqualTo(1));
            Assert.That(logCount, Is.EqualTo(1));
        }

        [Test]
        public void ModeState_AllowsNullLogCallbackAndNoSubscribers()
        {
            var state = new CameraModeState();

            Assert.DoesNotThrow(() => state.Toggle());
            Assert.That(state.CurrentMode, Is.EqualTo(CameraMode.Fpv));
        }

        [Test]
        public void GroundClearance_RaisesPositionBelowMinimumAndPreservesHorizontalCoordinates()
        {
            var desired = new Vector3(12f, 1.1f, -4f);
            Vector3 clamped = CameraGroundClearance.ClampAboveGround(desired, groundHeight: 1.0f, minHeightAboveGround: 0.5f);

            Assert.That(clamped.x, Is.EqualTo(12f));
            Assert.That(clamped.y, Is.EqualTo(1.5f).Within(0.0001f));
            Assert.That(clamped.z, Is.EqualTo(-4f));
        }

        [Test]
        public void GroundClearance_LeavesPositionUnchangedWhenAlreadyAboveMinimum()
        {
            var desired = new Vector3(3f, 5.0f, 7f);
            Vector3 clamped = CameraGroundClearance.ClampAboveGround(desired, groundHeight: 2.0f, minHeightAboveGround: 0.5f);

            Assert.That(clamped, Is.EqualTo(desired));
        }

        [Test]
        public void GroundClearance_HandlesBelowGroundAndNegativeElevation()
        {
            var desired = new Vector3(0f, -10f, 0f);
            Vector3 clamped = CameraGroundClearance.ClampAboveGround(desired, groundHeight: -3f, minHeightAboveGround: 0.75f);

            Assert.That(clamped.y, Is.EqualTo(-2.25f).Within(0.0001f));
        }

        [Test]
        public void GroundClearance_IgnoresNonFiniteGroundAndClampsNegativeClearanceToZero()
        {
            var desired = new Vector3(1f, 0.2f, 2f);

            Assert.That(CameraGroundClearance.ClampAboveGround(desired, float.NaN, 0.5f), Is.EqualTo(desired));
            Assert.That(CameraGroundClearance.ClampAboveGround(desired, float.NegativeInfinity, 0.5f), Is.EqualTo(desired));

            Vector3 clamped = CameraGroundClearance.ClampAboveGround(desired, groundHeight: 1.0f, minHeightAboveGround: -2f);
            Assert.That(clamped.y, Is.EqualTo(1.0f).Within(0.0001f));
        }

        [Test]
        public void Settings_DefaultsAreValidAndBlendIsAtMostThreeTenthsOfASecond()
        {
            CameraSettings settings = CreateSettings();

            Assert.That(settings.FpvUptilt, Is.InRange(CameraSettings.MinFpvUptiltDeg, CameraSettings.MaxFpvUptiltDeg));
            Assert.That(settings.FpvFov, Is.InRange(CameraSettings.MinFovDeg, CameraSettings.MaxFovDeg));
            Assert.That(settings.ChaseDistance, Is.GreaterThanOrEqualTo(CameraSettings.MinChaseDistanceM));
            Assert.That(settings.ChaseHeight, Is.GreaterThanOrEqualTo(0f));
            Assert.That(settings.ChaseDamping, Is.GreaterThanOrEqualTo(0f));
            Assert.That(settings.ChaseFov, Is.InRange(CameraSettings.MinFovDeg, CameraSettings.MaxFovDeg));
            Assert.That(settings.ChaseMinHeightAboveGround, Is.GreaterThanOrEqualTo(0f));
            Assert.That(settings.BlendTime, Is.GreaterThanOrEqualTo(0f).And.LessThanOrEqualTo(0.3f));
        }

        [Test]
        public void Settings_ClampValues_EnforcesRangesAndReplacesNonFiniteValues()
        {
            CameraSettings settings = CreateSettings();
            settings.FpvUptilt = 120f;
            settings.FpvFov = 5f;
            settings.FpvOffset = new Vector3(float.NaN, float.PositiveInfinity, -0.5f);
            settings.ChaseDistance = -2f;
            settings.ChaseHeight = -1f;
            settings.ChaseDamping = float.NegativeInfinity;
            settings.ChaseFov = 200f;
            settings.ChaseMinHeightAboveGround = -0.3f;
            settings.BlendTime = 1.5f;

            settings.ClampValues();

            Assert.That(settings.FpvUptilt, Is.EqualTo(CameraSettings.MaxFpvUptiltDeg));
            Assert.That(settings.FpvFov, Is.EqualTo(CameraSettings.MinFovDeg));
            Assert.That(settings.FpvOffset, Is.EqualTo(new Vector3(0f, 0f, -0.5f)));
            Assert.That(settings.ChaseDistance, Is.EqualTo(CameraSettings.MinChaseDistanceM));
            Assert.That(settings.ChaseHeight, Is.EqualTo(0f));
            Assert.That(settings.ChaseDamping, Is.EqualTo(0f));
            Assert.That(settings.ChaseFov, Is.EqualTo(CameraSettings.MaxFovDeg));
            Assert.That(settings.ChaseMinHeightAboveGround, Is.EqualTo(0f));
            Assert.That(settings.BlendTime, Is.EqualTo(CameraSettings.MaxBlendTimeS));
        }

        [Test]
        public void Settings_ApplyDefaults_RestoresModifiedValues()
        {
            CameraSettings settings = CreateSettings();
            settings.FpvUptilt = 40f;
            settings.FpvFov = 110f;
            settings.ChaseDistance = 8f;
            settings.BlendTime = 0.05f;

            settings.ApplyDefaults();

            Assert.That(settings.FpvUptilt, Is.EqualTo(CameraSettings.DefaultFpvUptiltDeg));
            Assert.That(settings.FpvFov, Is.EqualTo(CameraSettings.DefaultFpvFovDeg));
            Assert.That(settings.ChaseDistance, Is.EqualTo(CameraSettings.DefaultChaseDistanceM));
            Assert.That(settings.BlendTime, Is.EqualTo(CameraSettings.DefaultBlendTimeS));
        }

        [Test]
        public void Settings_EverySerializedField_HasNonEmptyTooltip()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (FieldInfo field in typeof(CameraSettings).GetFields(flags))
            {
                bool isSerialized = field.IsDefined(typeof(SerializeField), false)
                    || (field.IsPublic && !field.IsDefined(typeof(NonSerializedAttribute), false));
                if (!isSerialized)
                {
                    continue;
                }

                var tooltip = (TooltipAttribute)Attribute.GetCustomAttribute(field, typeof(TooltipAttribute));
                Assert.That(tooltip, Is.Not.Null, $"CameraSettings.{field.Name} is missing [Tooltip].");
                Assert.That(tooltip.tooltip, Is.Not.Null.And.Not.Empty, $"CameraSettings.{field.Name} has an empty [Tooltip].");
            }
        }

        [Test]
        public void Builder_BuildAtPath_IsIdempotentAndKeepsTunedValues()
        {
            string tempPath = AssetDatabase.GenerateUniqueAssetPath(
                "Assets/_Project/Data/Drone/CameraSettings_BuilderTest.asset");

            try
            {
                CameraSettings first = DefaultCameraSettingsBuilder.BuildAtPath(tempPath);
                string firstGuid = AssetDatabase.AssetPathToGUID(tempPath);
                Assert.That(first, Is.Not.Null);
                Assert.That(firstGuid, Is.Not.Empty);
                Assert.That(first.BlendTime, Is.LessThanOrEqualTo(0.3f));

                first.FpvUptilt = 27f;
                EditorUtility.SetDirty(first);

                CameraSettings second = DefaultCameraSettingsBuilder.BuildAtPath(tempPath);
                string secondGuid = AssetDatabase.AssetPathToGUID(tempPath);

                Assert.That(second, Is.SameAs(first));
                Assert.That(secondGuid, Is.EqualTo(firstGuid));
                Assert.That(second.FpvUptilt, Is.EqualTo(27f), "A rerun must not overwrite tuned values.");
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
        public void Rig_Initialize_ConfiguresCamerasBlendAndPrioritiesFromSettings()
        {
            CameraSettings settings = CreateSettings();
            settings.FpvUptilt = 22f;
            settings.FpvFov = 105f;
            settings.FpvOffset = new Vector3(0f, 0.1f, 0.25f);
            settings.ChaseDistance = 4.5f;
            settings.ChaseHeight = 1.8f;
            settings.ChaseDamping = 0.35f;
            settings.ChaseFov = 65f;
            settings.ChaseMinHeightAboveGround = 0.6f;
            settings.BlendTime = 0.2f;

            Transform target = Track(new GameObject("DroneTarget")).transform;
            GameObject brainGo = Track(new GameObject("MainCamera"));
            brainGo.AddComponent<Camera>();
            var brain = brainGo.AddComponent<CinemachineBrain>();

            var rig = Track(new GameObject("DroneCameraRig")).AddComponent<DroneCameraRig>();
            rig.Initialize(target, settings, brain);

            Assert.That(rig.FpvCamera, Is.Not.Null);
            Assert.That(rig.ChaseCamera, Is.Not.Null);
            Assert.That(rig.CurrentMode, Is.EqualTo(CameraMode.Chase));

            Assert.That(rig.FpvCamera.Target.TrackingTarget, Is.SameAs(target));
            Assert.That(rig.FpvCamera.Target.CustomLookAtTarget, Is.True);
            Assert.That(rig.FpvCamera.Target.LookAtTarget, Is.Null);
            Assert.That(rig.FpvCamera.Lens.FieldOfView, Is.EqualTo(105f).Within(0.001f));

            var fpvFollow = rig.FpvCamera.GetComponent<CinemachineFollow>();
            Assert.That(fpvFollow, Is.Not.Null);
            Assert.That(fpvFollow.TrackerSettings.BindingMode, Is.EqualTo(BindingMode.LockToTarget));
            Assert.That(fpvFollow.FollowOffset, Is.EqualTo(new Vector3(0f, 0.1f, 0.25f)));

            var fpvRecomposer = rig.FpvCamera.GetComponent<CinemachineRecomposer>();
            Assert.That(fpvRecomposer, Is.Not.Null);
            Assert.That(fpvRecomposer.Tilt, Is.EqualTo(-22f).Within(0.001f));
            Assert.That(fpvRecomposer.ZoomScale, Is.EqualTo(1f));
            Assert.That(fpvRecomposer.FollowAttachment, Is.EqualTo(1f));

            Assert.That(rig.ChaseCamera.Target.TrackingTarget, Is.SameAs(target));
            Assert.That(rig.ChaseCamera.Target.CustomLookAtTarget, Is.False);
            Assert.That(rig.ChaseCamera.Lens.FieldOfView, Is.EqualTo(65f).Within(0.001f));

            var chaseFollow = rig.ChaseCamera.GetComponent<CinemachineFollow>();
            Assert.That(chaseFollow, Is.Not.Null);
            Assert.That(chaseFollow.TrackerSettings.BindingMode, Is.EqualTo(BindingMode.LockToTargetWithWorldUp));
            Assert.That(chaseFollow.FollowOffset, Is.EqualTo(new Vector3(0f, 1.8f, -4.5f)));
            Assert.That(chaseFollow.TrackerSettings.PositionDamping, Is.EqualTo(Vector3.one * 0.35f));

            var chaseClamp = rig.ChaseCamera.GetComponent<ChaseCameraGroundClamp>();
            Assert.That(chaseClamp, Is.Not.Null);
            Assert.That(chaseClamp.MinHeightAboveGround, Is.EqualTo(0.6f).Within(0.001f));

            // The QA plan's UC-03: a tent or a wall between the camera and the drone hid the drone.
            var see = rig.ChaseCamera.GetComponent<CinemachineDeoccluder>();
            Assert.That(see, Is.Not.Null);
            Assert.That(see.AvoidObstacles.Enabled, Is.True);
            Assert.That(see.AvoidObstacles.Strategy, Is.EqualTo(CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward));
            Assert.That(see.MinimumDistanceFromTarget, Is.EqualTo(CameraSettings.ChaseClearOfDroneM));
            Assert.That(see.CollideAgainst.value, Is.EqualTo(chaseClamp.GroundLayers.value), "what counts as ground also counts as a wall");
            Assert.That(rig.FpvCamera.GetComponent<CinemachineDeoccluder>(), Is.Null, "the camera on the drone stays on the drone");

            Assert.That(brain.DefaultBlend.Style, Is.EqualTo(CinemachineBlendDefinition.Styles.EaseInOut));
            Assert.That(brain.DefaultBlend.BlendTime, Is.EqualTo(0.2f).Within(0.001f));

            Assert.That(rig.ChaseCamera.Priority.Value, Is.EqualTo(DroneCameraRig.ActivePriority));
            Assert.That(rig.FpvCamera.Priority.Value, Is.EqualTo(DroneCameraRig.InactivePriority));
        }

        [Test]
        public void Rig_Toggle_SwapsCameraPrioritiesAndRaisesEvent()
        {
            CameraSettings settings = CreateSettings();
            var rig = Track(new GameObject("DroneCameraRig")).AddComponent<DroneCameraRig>();
            rig.Initialize(null, settings);

            CameraMode? notified = null;
            rig.CameraModeChanged += mode => notified = mode;

            CameraMode result = rig.Toggle();

            Assert.That(result, Is.EqualTo(CameraMode.Fpv));
            Assert.That(notified, Is.EqualTo(CameraMode.Fpv));
            Assert.That(rig.FpvCamera.Priority.Value, Is.EqualTo(DroneCameraRig.ActivePriority));
            Assert.That(rig.ChaseCamera.Priority.Value, Is.EqualTo(DroneCameraRig.InactivePriority));

            result = rig.Toggle();

            Assert.That(result, Is.EqualTo(CameraMode.Chase));
            Assert.That(notified, Is.EqualTo(CameraMode.Chase));
            Assert.That(rig.ChaseCamera.Priority.Value, Is.EqualTo(DroneCameraRig.ActivePriority));
            Assert.That(rig.FpvCamera.Priority.Value, Is.EqualTo(DroneCameraRig.InactivePriority));
        }

        [Test]
        public void Rig_Initialize_CalledTwiceReusesExistingCamerasAndComponents()
        {
            CameraSettings settings = CreateSettings();
            var rig = Track(new GameObject("DroneCameraRig")).AddComponent<DroneCameraRig>();
            rig.Initialize(null, settings);

            CinemachineCamera firstFpv = rig.FpvCamera;
            CinemachineCamera firstChase = rig.ChaseCamera;

            rig.Initialize(null, settings);

            Assert.That(rig.FpvCamera, Is.SameAs(firstFpv));
            Assert.That(rig.ChaseCamera, Is.SameAs(firstChase));
            Assert.That(rig.FpvCamera.GetComponents<CinemachineRecomposer>().Length, Is.EqualTo(1));
            Assert.That(rig.ChaseCamera.GetComponents<ChaseCameraGroundClamp>().Length, Is.EqualTo(1));
        }

        [Test]
        public void Rig_ComesCloserToASmallDrone()
        {
            Vector3 Offset(float armLengthM)
            {
                LoadoutSession.Set(new DroneLoadout(1f, 10f, armLengthM, null));
                var rig = Track(new GameObject("DroneCameraRig")).AddComponent<DroneCameraRig>();
                rig.Initialize(null, CreateSettings());
                return rig.ChaseCamera.GetComponent<CinemachineFollow>().FollowOffset;
            }

            try
            {
                var standard = new Vector3(0f, CameraSettings.DefaultChaseHeightM, -CameraSettings.DefaultChaseDistanceM);
                Assert.That(Offset(DroneConfig.DefaultArmLengthM), Is.EqualTo(standard));
                Assert.That(Offset(DroneConfig.DefaultArmLengthM * 2f), Is.EqualTo(standard), "never further away");
                Assert.That(Offset(.113f), Is.EqualTo(standard * CameraSettings.ChaseSmallestScale), "a 5-inch drone");
            }
            finally
            {
                LoadoutSession.Set(null);
            }
        }

        [Test]
        public void Rig_ZeroBlendTime_SetsCutBlendOnBrain()
        {
            CameraSettings settings = CreateSettings();
            settings.BlendTime = 0f;

            GameObject brainGo = Track(new GameObject("MainCamera"));
            brainGo.AddComponent<Camera>();
            var brain = brainGo.AddComponent<CinemachineBrain>();

            var rig = Track(new GameObject("DroneCameraRig")).AddComponent<DroneCameraRig>();
            rig.Initialize(null, settings, brain);

            Assert.That(brain.DefaultBlend.Style, Is.EqualTo(CinemachineBlendDefinition.Styles.Cut));
            Assert.That(brain.DefaultBlend.BlendTime, Is.EqualTo(0f));
        }

        private CameraSettings CreateSettings()
        {
            var settings = ScriptableObject.CreateInstance<CameraSettings>();
            _createdObjects.Add(settings);
            return settings;
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _createdObjects.Add(obj);
            return obj;
        }
    }
}
