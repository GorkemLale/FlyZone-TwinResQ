using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Data asset holding tunables for the drone's FPV and chase cameras and the blend between them.
    /// </summary>
    [CreateAssetMenu(fileName = "NewCameraSettings", menuName = "FlyZone/Camera Settings", order = 1)]
    public class CameraSettings : ScriptableObject
    {
        public const float MinFpvUptiltDeg = -45f;
        public const float MaxFpvUptiltDeg = 89f;
        public const float MinFovDeg = 10f;
        public const float MaxFovDeg = 170f;
        public const float MinChaseDistanceM = 0.1f;
        public const float MaxBlendTimeS = 0.3f;

        public const float DefaultFpvUptiltDeg = 15f; // TODO(human): tune
        public const float DefaultFpvFovDeg = 90f; // TODO(human): tune
        public static readonly Vector3 DefaultFpvOffsetM = new Vector3(0f, 0.05f, 0.20f); // TODO(human): tune
        public const float DefaultChaseDistanceM = 3.5f; // TODO(human): tune
        public const float DefaultChaseHeightM = 1.2f; // TODO(human): tune
        public const float DefaultChaseDampingS = 0.25f; // TODO(human): tune
        public const float DefaultChaseFovDeg = 60f; // TODO(human): tune
        public const float DefaultBlendTimeS = 0.25f; // TODO(human): tune
        public const float DefaultChaseMinHeightAboveGroundM = 0.5f; // TODO(human): tune

        // A 5-inch drone is less than half as wide as the ZD550 the distance is made for: the camera comes closer, but not so
        // close that the next gate leaves the picture.
        public const float ChaseSmallestScale = 0.6f; // TODO(human): tune

        /// <summary>What to multiply the chase distance and height by for a drone with arms this long.</summary>
        public static float ChaseScale(float armLengthM) =>
            armLengthM > 0f ? Mathf.Clamp(armLengthM / DroneConfig.DefaultArmLengthM, ChaseSmallestScale, 1f) : 1f;

        // Chase camera behind a wall or a gate: it comes forward until it sees the drone again.
        /// <summary>Obstacles closer to the drone than this do not count: the drone's own arms, propellers and legs.</summary>
        public const float ChaseClearOfDroneM = 0.6f; // TODO(human): tune
        /// <summary>How far the camera keeps from an obstacle.</summary>
        public const float ChaseObstacleGapM = 0.15f; // TODO(human): tune
        /// <summary>A pole that slips past in less time than this moves nothing.</summary>
        public const float ChaseOcclusionTimeS = 0.3f; // TODO(human): tune
        /// <summary>How gently the camera comes forward and goes back.</summary>
        public const float ChaseForwardDampingS = 0.4f, ChaseReturnDampingS = 0.6f; // TODO(human): tune

        [Header("FPV Camera")]
        [Range(MinFpvUptiltDeg, MaxFpvUptiltDeg)]
        [Tooltip("Upward pitch tilt of the FPV camera relative to the drone nose (deg; positive tilts up).")]
        [SerializeField] private float fpvUptilt = DefaultFpvUptiltDeg;

        [Range(MinFovDeg, MaxFovDeg)]
        [Tooltip("Vertical field of view of the FPV camera (deg).")]
        [SerializeField] private float fpvFov = DefaultFpvFovDeg;

        [Tooltip("Local-space mounting offset of the FPV camera from the drone origin (m).")]
        [SerializeField] private Vector3 fpvOffset = DefaultFpvOffsetM;

        [Header("Chase Camera")]
        [Min(MinChaseDistanceM)]
        [Tooltip("Follow distance behind the drone for the chase camera (m).")]
        [SerializeField] private float chaseDistance = DefaultChaseDistanceM;

        [Min(0f)]
        [Tooltip("Vertical height offset above the drone for the chase camera (m).")]
        [SerializeField] private float chaseHeight = DefaultChaseHeightM;

        [Min(0f)]
        [Tooltip("Smoothing damping time constant for chase camera position and rotation tracking (s).")]
        [SerializeField] private float chaseDamping = DefaultChaseDampingS;

        [Range(MinFovDeg, MaxFovDeg)]
        [Tooltip("Vertical field of view of the chase camera (deg).")]
        [SerializeField] private float chaseFov = DefaultChaseFovDeg;

        [Min(0f)]
        [Tooltip("Minimum height the chase camera must maintain above the ground surface (m).")]
        [SerializeField] private float chaseMinHeightAboveGround = DefaultChaseMinHeightAboveGroundM;

        [Header("Transition")]
        [Range(0f, MaxBlendTimeS)]
        [Tooltip("Blend duration when toggling between FPV and chase cameras (s).")]
        [SerializeField] private float blendTime = DefaultBlendTimeS;

        /// <summary>Upward pitch tilt of the FPV camera (deg).</summary>
        public float FpvUptilt { get => fpvUptilt; internal set => fpvUptilt = value; }

        /// <summary>Vertical field of view of the FPV camera (deg).</summary>
        public float FpvFov { get => fpvFov; internal set => fpvFov = value; }

        /// <summary>Local-space offset of the FPV camera from the drone origin (m).</summary>
        public Vector3 FpvOffset { get => fpvOffset; internal set => fpvOffset = value; }

        /// <summary>Follow distance behind the drone for the chase camera (m).</summary>
        public float ChaseDistance { get => chaseDistance; internal set => chaseDistance = value; }

        /// <summary>Height offset above the drone for the chase camera (m).</summary>
        public float ChaseHeight { get => chaseHeight; internal set => chaseHeight = value; }

        /// <summary>Smoothing damping time constant for the chase camera (s).</summary>
        public float ChaseDamping { get => chaseDamping; internal set => chaseDamping = value; }

        /// <summary>Vertical field of view of the chase camera (deg).</summary>
        public float ChaseFov { get => chaseFov; internal set => chaseFov = value; }

        /// <summary>Minimum height of the chase camera above ground (m).</summary>
        public float ChaseMinHeightAboveGround
        {
            get => chaseMinHeightAboveGround;
            internal set => chaseMinHeightAboveGround = value;
        }

        /// <summary>Blend duration when switching between FPV and chase cameras (s).</summary>
        public float BlendTime { get => blendTime; internal set => blendTime = value; }

        /// <summary>
        /// Resets all camera tunables to their default values.
        /// </summary>
        public void ApplyDefaults()
        {
            fpvUptilt = DefaultFpvUptiltDeg;
            fpvFov = DefaultFpvFovDeg;
            fpvOffset = DefaultFpvOffsetM;
            chaseDistance = DefaultChaseDistanceM;
            chaseHeight = DefaultChaseHeightM;
            chaseDamping = DefaultChaseDampingS;
            chaseFov = DefaultChaseFovDeg;
            chaseMinHeightAboveGround = DefaultChaseMinHeightAboveGroundM;
            blendTime = DefaultBlendTimeS;

            ClampValues();
        }

        /// <summary>
        /// Clamps all fields to valid, finite ranges.
        /// </summary>
        internal void ClampValues()
        {
            fpvUptilt = ClampRange(fpvUptilt, MinFpvUptiltDeg, MaxFpvUptiltDeg, DefaultFpvUptiltDeg);
            fpvFov = ClampRange(fpvFov, MinFovDeg, MaxFovDeg, DefaultFpvFovDeg);
            fpvOffset = SanitizeVector(fpvOffset);
            chaseDistance = ClampMin(chaseDistance, MinChaseDistanceM);
            chaseHeight = ClampMin(chaseHeight, 0f);
            chaseDamping = ClampMin(chaseDamping, 0f);
            chaseFov = ClampRange(chaseFov, MinFovDeg, MaxFovDeg, DefaultChaseFovDeg);
            chaseMinHeightAboveGround = ClampMin(chaseMinHeightAboveGround, 0f);
            blendTime = ClampRange(blendTime, 0f, MaxBlendTimeS, DefaultBlendTimeS);
        }

        private void Reset()
        {
            ApplyDefaults();
        }

        private void OnValidate()
        {
            ClampValues();
        }

        private static float ClampMin(float value, float min)
        {
            return !float.IsFinite(value) || value < min ? min : value;
        }

        private static float ClampRange(float value, float min, float max, float fallback)
        {
            if (!float.IsFinite(value))
            {
                return fallback;
            }

            return Mathf.Clamp(value, min, max);
        }

        private static Vector3 SanitizeVector(Vector3 value)
        {
            return new Vector3(
                float.IsFinite(value.x) ? value.x : 0f,
                float.IsFinite(value.y) ? value.y : 0f,
                float.IsFinite(value.z) ? value.z : 0f);
        }
    }
}
