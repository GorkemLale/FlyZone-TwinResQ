using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>A windsock on a mast that shows the wind acting on the drone: it points downwind and fills as it blows harder.</summary>
    public sealed class Windsock : MonoBehaviour
    {
        // An airfield windsock is fully extended at 15 knots (FAA AC 150/5345-27).
        public const float FullSpeedMps = 7.7f;

        [SerializeField, Tooltip("Drone whose wind the sock shows. Found in the scene if empty.")]
        private QuadBody source;

        [SerializeField, Tooltip("Pivot at the top of the mast; the sock runs along its local +Z.")]
        private Transform sock;

        [SerializeField, Min(0.1f), Tooltip("Wind speed at which the sock is straight (m/s).")]
        private float fullSpeed = FullSpeedMps;

        [SerializeField, Range(0f, 90f), Tooltip("Droop below level with no wind (degrees).")]
        private float limpDroop = 75f;

        [SerializeField, Range(0f, 90f), Tooltip("Droop below level in a full wind (degrees).")]
        private float fullDroop = 4f;

        [SerializeField, Range(0.1f, 1f), Tooltip("Length of a limp sock as a fraction of its full length.")]
        private float limpLength = 0.7f;

        [SerializeField, Min(0.01f), Tooltip("How quickly the sock follows the wind (s).")]
        private float responseSeconds = 0.6f;

        private Quaternion heading = Quaternion.identity;

        public void Configure(QuadBody drone, Transform sockPivot)
        {
            source = drone;
            sock = sockPivot;
        }

        private void Start()
        {
            if (source == null) source = FindFirstObjectByType<QuadBody>();
            if (sock != null) heading = Quaternion.Euler(0f, sock.eulerAngles.y, 0f);
        }

        private void Update()
        {
            if (source == null || sock == null) return;
            Vector3 wind = source.Wind;
            Quaternion target = WindsockMath.Rotation(wind, fullSpeed, limpDroop, fullDroop, heading, out heading);
            float blend = 1f - Mathf.Exp(-Time.deltaTime / responseSeconds);
            sock.rotation = Quaternion.Slerp(sock.rotation, target, blend);

            float length = Mathf.Lerp(limpLength, 1f, WindsockMath.Extension(new Vector2(wind.x, wind.z).magnitude, fullSpeed));
            Vector3 scale = sock.localScale;
            sock.localScale = new Vector3(scale.x, scale.y, Mathf.Lerp(scale.z, length, blend));
        }
    }
}
