using System;
using FlyZone.Core;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Configures and toggles between a Cinemachine 3 FPV camera and a ground-clamped
    /// chase camera for a drone target, driven by <see cref="CameraSettings"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DroneCameraRig : MonoBehaviour
    {
        public const int ActivePriority = 20;
        public const int InactivePriority = 10;

        [Tooltip("Drone transform that both the FPV and chase cameras follow.")]
        [SerializeField] private Transform target;

        [Tooltip("Camera settings asset controlling FOV, offsets, damping, blend time, and ground clearance.")]
        [SerializeField] private CameraSettings settings;

        [Tooltip("Camera mode active when the rig initializes.")]
        [SerializeField] private CameraMode initialMode = CameraMode.Chase;

        [Tooltip("Optional CinemachineBrain whose default blend is configured from settings. Uses the active brain when unassigned.")]
        [SerializeField] private CinemachineBrain brain;

        [Tooltip("Optional pre-created FPV CinemachineCamera. Created automatically if unassigned.")]
        [SerializeField] private CinemachineCamera fpvCamera;

        [Tooltip("Optional pre-created chase CinemachineCamera. Created automatically if unassigned.")]
        [SerializeField] private CinemachineCamera chaseCamera;

        [Tooltip("Physics layers treated as ground for chase camera clearance.")]
        [SerializeField] private LayerMask groundLayers = Physics.DefaultRaycastLayers;

        private CameraModeState _modeState;
        private bool _initialized;

        /// <summary>Currently active camera mode.</summary>
        public CameraMode CurrentMode => _modeState != null ? _modeState.CurrentMode : initialMode;

        /// <summary>Assigned drone target transform.</summary>
        public Transform Target => target;

        /// <summary>Assigned camera settings asset.</summary>
        public CameraSettings Settings => settings;

        /// <summary>FPV Cinemachine camera managed by this rig.</summary>
        public CinemachineCamera FpvCamera => fpvCamera;

        /// <summary>Chase Cinemachine camera managed by this rig.</summary>
        public CinemachineCamera ChaseCamera => chaseCamera;

        /// <summary>Raised whenever the active camera mode changes.</summary>
        public event Action<CameraMode> CameraModeChanged;

        private void Awake()
        {
            Initialize();
        }

        private void OnEnable()
        {
            if (!_initialized)
            {
                return;
            }

            ApplyBrainBlend();
            ApplyPriorities();
        }

        private void OnValidate()
        {
            if (Application.isPlaying && _initialized)
            {
                ApplySettings();
                ApplyBrainBlend();
                ApplyPriorities();
            }
        }

        private void OnDestroy()
        {
            if (_modeState != null)
            {
                _modeState.Changed -= HandleModeChanged;
            }
        }

        /// <summary>
        /// Assigns dependencies and initializes the rig.
        /// </summary>
        public void Initialize(
            Transform targetTransform,
            CameraSettings cameraSettings,
            CinemachineBrain cinemachineBrain = null)
        {
            target = targetTransform;
            settings = cameraSettings;
            if (cinemachineBrain != null)
            {
                brain = cinemachineBrain;
            }

            Initialize();
        }

        /// <summary>
        /// Ensures both cameras and the mode state exist, then applies settings, blend time, and priorities.
        /// </summary>
        public void Initialize()
        {
            EnsureModeState();
            EnsureCameras();
            ApplySettings();
            ApplyBrainBlend();
            ApplyPriorities();
            _initialized = true;
        }

        /// <summary>
        /// Toggles between chase and FPV cameras.
        /// </summary>
        /// <returns>The newly active camera mode.</returns>
        public CameraMode Toggle()
        {
            EnsureModeState();
            return _modeState.Toggle();
        }

        /// <summary>
        /// Switches to <paramref name="mode"/> if it is not already active.
        /// </summary>
        /// <returns><c>true</c> if the mode changed.</returns>
        public bool SetMode(CameraMode mode)
        {
            EnsureModeState();
            return _modeState.SetMode(mode);
        }

        /// <summary>
        /// Pushes all values from <see cref="Settings"/> to the FPV and chase cameras.
        /// </summary>
        public void ApplySettings()
        {
            if (settings == null)
            {
                return;
            }

            if (fpvCamera != null)
            {
                ConfigureFpvCamera();
            }

            if (chaseCamera != null)
            {
                ConfigureChaseCamera();
            }
        }

        private void EnsureModeState()
        {
            if (_modeState != null)
            {
                return;
            }

            _modeState = new CameraModeState(initialMode, LogModeChange);
            _modeState.Changed += HandleModeChanged;
        }

        private void EnsureCameras()
        {
            if (fpvCamera == null)
            {
                fpvCamera = CreateChildCamera("FpvCamera");
            }

            if (chaseCamera == null)
            {
                chaseCamera = CreateChildCamera("ChaseCamera");
            }
        }

        private CinemachineCamera CreateChildCamera(string objectName)
        {
            var child = new GameObject(objectName);
            child.transform.SetParent(transform, false);
            return child.AddComponent<CinemachineCamera>();
        }

        private void ConfigureFpvCamera()
        {
            fpvCamera.Target.TrackingTarget = target;
            fpvCamera.Target.CustomLookAtTarget = true;
            fpvCamera.Target.LookAtTarget = null;
            fpvCamera.Lens.FieldOfView = settings.FpvFov;
            fpvCamera.StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Always;

            var follow = GetOrAddComponent<CinemachineFollow>(fpvCamera.gameObject);
            follow.TrackerSettings.BindingMode = BindingMode.LockToTarget;
            follow.TrackerSettings.PositionDamping = Vector3.zero;
            follow.TrackerSettings.AngularDampingMode = AngularDampingMode.Quaternion;
            follow.TrackerSettings.RotationDamping = Vector3.zero;
            follow.TrackerSettings.QuaternionDamping = 0f;
            follow.FollowOffset = settings.FpvOffset;

            var rotate = GetOrAddComponent<CinemachineRotateWithFollowTarget>(fpvCamera.gameObject);
            rotate.Damping = 0f;

            var recomposer = GetOrAddComponent<CinemachineRecomposer>(fpvCamera.gameObject);
            recomposer.ApplyAfter = CinemachineCore.Stage.Aim;
            // Unity's left-handed frame (+X right, +Y up, +Z forward) pitches upward on negative X rotation.
            recomposer.Tilt = -settings.FpvUptilt;
            recomposer.Pan = 0f;
            recomposer.Dutch = 0f;
            recomposer.ZoomScale = 1f;
            recomposer.FollowAttachment = 1f;
            recomposer.LookAtAttachment = 1f;
        }

        private void ConfigureChaseCamera()
        {
            chaseCamera.Target.TrackingTarget = target;
            chaseCamera.Target.CustomLookAtTarget = false;
            chaseCamera.Target.LookAtTarget = null;
            chaseCamera.Lens.FieldOfView = settings.ChaseFov;
            chaseCamera.StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Always;

            var follow = GetOrAddComponent<CinemachineFollow>(chaseCamera.gameObject);
            follow.TrackerSettings.BindingMode = BindingMode.LockToTargetWithWorldUp;
            follow.TrackerSettings.PositionDamping = Vector3.one * settings.ChaseDamping;
            follow.TrackerSettings.AngularDampingMode = AngularDampingMode.Euler;
            follow.TrackerSettings.RotationDamping = new Vector3(0f, settings.ChaseDamping, 0f);
            follow.TrackerSettings.QuaternionDamping = settings.ChaseDamping;
            follow.FollowOffset = new Vector3(0f, settings.ChaseHeight, -settings.ChaseDistance) *
                CameraSettings.ChaseScale(LoadoutSession.Current?.ArmLengthM ?? 0f);

            var composer = GetOrAddComponent<CinemachineRotationComposer>(chaseCamera.gameObject);
            composer.Damping = Vector2.one * settings.ChaseDamping;
            composer.CenterOnActivate = true;

            var deoccluder = GetOrAddComponent<CinemachineDeoccluder>(chaseCamera.gameObject);
            deoccluder.CollideAgainst = groundLayers;
            deoccluder.MinimumDistanceFromTarget = CameraSettings.ChaseClearOfDroneM;
            var avoid = deoccluder.AvoidObstacles;
            avoid.Enabled = true;
            avoid.DistanceLimit = 0f;
            avoid.Strategy = CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward;
            avoid.CameraRadius = CameraSettings.ChaseObstacleGapM;
            avoid.MinimumOcclusionTime = CameraSettings.ChaseOcclusionTimeS;
            avoid.DampingWhenOccluded = CameraSettings.ChaseForwardDampingS;
            avoid.Damping = CameraSettings.ChaseReturnDampingS;
            deoccluder.AvoidObstacles = avoid;

            var groundClamp = GetOrAddComponent<ChaseCameraGroundClamp>(chaseCamera.gameObject);
            groundClamp.Configure(settings.ChaseMinHeightAboveGround, groundLayers, target);
        }

        private void ApplyBrainBlend()
        {
            if (settings == null)
            {
                return;
            }

            CinemachineBrain resolvedBrain = ResolveBrain();
            if (resolvedBrain == null)
            {
                return;
            }

            float blendTime = settings.BlendTime;
            CinemachineBlendDefinition.Styles style = blendTime <= 0f
                ? CinemachineBlendDefinition.Styles.Cut
                : CinemachineBlendDefinition.Styles.EaseInOut;
            resolvedBrain.DefaultBlend = new CinemachineBlendDefinition(style, blendTime);
        }

        private CinemachineBrain ResolveBrain()
        {
            if (brain != null)
            {
                return brain;
            }

            if (CinemachineBrain.ActiveBrainCount > 0)
            {
                return CinemachineBrain.GetActiveBrain(0);
            }

            return FindFirstObjectByType<CinemachineBrain>();
        }

        private void ApplyPriorities()
        {
            CameraMode mode = CurrentMode;
            if (fpvCamera != null)
            {
                fpvCamera.Priority.Value = mode == CameraMode.Fpv ? ActivePriority : InactivePriority;
            }

            if (chaseCamera != null)
            {
                chaseCamera.Priority.Value = mode == CameraMode.Chase ? ActivePriority : InactivePriority;
            }
        }

        private void HandleModeChanged(CameraMode newMode)
        {
            ApplyPriorities();
            CameraModeChanged?.Invoke(newMode);
        }

        private void LogModeChange(string message)
        {
            Debug.Log($"[FlyZone] {message}", this);
        }

        private static T GetOrAddComponent<T>(GameObject gameObject) where T : Component
        {
            if (!gameObject.TryGetComponent(out T component))
            {
                component = gameObject.AddComponent<T>();
            }

            return component;
        }
    }
}
