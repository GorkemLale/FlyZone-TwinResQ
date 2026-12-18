using Unity.Cinemachine;
using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Cinemachine extension that keeps the chase camera above the ground surface by
    /// raycasting downward after the Body stage and writing an upward position correction.
    /// </summary>
    [DisallowMultipleComponent]
    [ExecuteAlways]
    [SaveDuringPlay]
    [AddComponentMenu("")]
    public sealed class ChaseCameraGroundClamp : CinemachineExtension
    {
        private const float RaycastDepthM = 200f;
        private const float MinProbeOverheadM = 1f;
        private const int MaxRaycastHits = 8;

        [Min(0f)]
        [Tooltip("Minimum height to maintain above the detected ground surface (m).")]
        [SerializeField] private float minHeightAboveGround = CameraSettings.DefaultChaseMinHeightAboveGroundM;

        [Tooltip("Physics layers considered ground for chase camera clearance.")]
        [SerializeField] private LayerMask groundLayers = Physics.DefaultRaycastLayers;

        private Transform _ignoredRoot;
        private readonly RaycastHit[] _hits = new RaycastHit[MaxRaycastHits];

        /// <summary>Minimum clearance enforced above ground (m).</summary>
        public float MinHeightAboveGround => minHeightAboveGround;

        /// <summary>Physics layers queried when sampling the ground height.</summary>
        public LayerMask GroundLayers => groundLayers;

        /// <summary>
        /// Updates clearance, layer mask, and an optional hierarchy root (the drone) to ignore.
        /// </summary>
        public void Configure(float minHeight, LayerMask layers, Transform ignoredRoot)
        {
            minHeightAboveGround = !float.IsFinite(minHeight) || minHeight < 0f ? 0f : minHeight;
            groundLayers = layers;
            _ignoredRoot = ignoredRoot;
        }

        protected override void PostPipelineStageCallback(
            CinemachineVirtualCameraBase vcam,
            CinemachineCore.Stage stage,
            ref CameraState state,
            float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Body)
            {
                return;
            }

            Vector3 desired = state.GetCorrectedPosition();
            if (!TrySampleGroundHeight(desired, out float groundHeight))
            {
                return;
            }

            Vector3 clamped = CameraGroundClearance.ClampAboveGround(desired, groundHeight, minHeightAboveGround);
            if (clamped.y > desired.y)
            {
                state.PositionCorrection += new Vector3(0f, clamped.y - desired.y, 0f);
            }
        }

        private bool TrySampleGroundHeight(Vector3 desiredPosition, out float groundHeight)
        {
            float referenceY = _ignoredRoot != null
                ? Mathf.Max(desiredPosition.y, _ignoredRoot.position.y)
                : desiredPosition.y;
            float probeOverhead = Mathf.Max(minHeightAboveGround, MinProbeOverheadM);
            float originY = referenceY + probeOverhead;
            float maxDistance = (originY - desiredPosition.y) + RaycastDepthM;

            var origin = new Vector3(desiredPosition.x, originY, desiredPosition.z);
            int hitCount = Physics.RaycastNonAlloc(
                origin,
                Vector3.down,
                _hits,
                maxDistance,
                groundLayers.value,
                QueryTriggerInteraction.Ignore);

            bool found = false;
            float highestY = float.NegativeInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _hits[i];
                if (hit.collider == null || hit.distance <= 0f)
                {
                    continue;
                }

                if (_ignoredRoot != null
                    && (hit.transform == _ignoredRoot || hit.transform.IsChildOf(_ignoredRoot)))
                {
                    continue;
                }

                if (hit.point.y > highestY)
                {
                    highestY = hit.point.y;
                    found = true;
                }
            }

            groundHeight = highestY;
            return found;
        }
    }
}
