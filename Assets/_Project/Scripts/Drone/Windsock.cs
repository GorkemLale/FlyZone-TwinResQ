using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// A windsock on a mast that shows the wind acting on the drone. The swivel at the mast top turns downwind and
    /// its arm holds the ring clear of the mast; the sock is a chain of bands that curls down when the air is calm
    /// and straightens and fills as the wind grows.
    /// </summary>
    public sealed class Windsock : MonoBehaviour
    {
        // An airfield windsock is fully extended at 15 knots (FAA AC 150/5345-27).
        public const float FullSpeedMps = 7.7f;

        [SerializeField, Tooltip("Drone whose wind the sock shows. Found in the scene if empty.")]
        private QuadBody source;

        [SerializeField, Tooltip("Swivel at the top of the mast; it turns about Y only, the sock runs along its local +Z.")]
        private Transform swivel;

        [SerializeField, Tooltip("One joint per band, from the ring to the tail; each bends about its local X.")]
        private Transform[] joints = new Transform[0];

        [SerializeField, Tooltip("The band under each joint: a cylinder along the joint's +Z.")]
        private Transform[] bands = new Transform[0];

        [SerializeField, Min(0.01f), Tooltip("Length of one band when the sock is full (m).")]
        private float bandLength = 0.36f;

        [SerializeField, Min(0.1f), Tooltip("Wind speed at which the sock is straight (m/s).")]
        private float fullSpeed = FullSpeedMps;

        [SerializeField, Range(0f, 90f), Tooltip("Droop of the tail below level with no wind (degrees).")]
        private float limpDroop = 85f;

        [SerializeField, Range(0f, 90f), Tooltip("Droop of the tail below level in a full wind (degrees).")]
        private float fullDroop = 4f;

        [SerializeField, Range(0.1f, 1f), Tooltip("Length of a limp sock as a fraction of its full length.")]
        private float limpLength = 0.7f;

        [SerializeField, Min(0.01f), Tooltip("How quickly the sock follows the wind (s).")]
        private float responseSeconds = 0.6f;

        private Quaternion heading = Quaternion.identity;
        private float droop;
        private float length = 1f;

        internal Transform Swivel => swivel;
        public float LimpDroop => limpDroop;
        public float LimpLength => limpLength;

        public void Configure(QuadBody drone, Transform swivelAtMastTop, Transform[] bandJoints, Transform[] bandMeshes, float fullBandLength)
        {
            source = drone;
            swivel = swivelAtMastTop;
            joints = bandJoints;
            bands = bandMeshes;
            bandLength = fullBandLength;
        }

        private void Start()
        {
            if (source == null) source = FindFirstObjectByType<QuadBody>();
            if (swivel != null) heading = Quaternion.Euler(0f, swivel.eulerAngles.y, 0f);
            droop = limpDroop;
            length = limpLength;
            Pose(droop, length);
        }

        private void Update()
        {
            if (source == null || swivel == null) return;
            Vector3 wind = source.Wind;
            WindsockMath.Rotation(wind, fullSpeed, limpDroop, fullDroop, heading, out heading);
            float speed = new Vector2(wind.x, wind.z).magnitude;
            float blend = 1f - Mathf.Exp(-Time.deltaTime / responseSeconds);
            swivel.rotation = Quaternion.Slerp(swivel.rotation, heading, blend);
            droop = Mathf.Lerp(droop, WindsockMath.Droop(speed, fullSpeed, limpDroop, fullDroop), blend);
            length = Mathf.Lerp(length, Mathf.Lerp(limpLength, 1f, WindsockMath.Extension(speed, fullSpeed)), blend);
            Pose(droop, length);
        }

        /// <summary>Bends the chain to a tail droop (degrees) and a length (fraction of full).</summary>
        public void Pose(float droopDegrees, float lengthFraction)
        {
            int count = Mathf.Min(joints.Length, bands.Length);
            float band = bandLength * lengthFraction;
            for (int i = 0; i < count; i++)
            {
                if (joints[i] == null || bands[i] == null) continue;
                joints[i].localRotation = Quaternion.Euler(WindsockMath.JointPitch(droopDegrees, i, count), 0f, 0f);
                if (i > 0) joints[i].localPosition = new Vector3(0f, 0f, band);
                bands[i].localPosition = new Vector3(0f, 0f, band * 0.5f);
                Vector3 scale = bands[i].localScale;
                bands[i].localScale = new Vector3(scale.x, band * 0.5f, scale.z);
            }
        }
    }
}
