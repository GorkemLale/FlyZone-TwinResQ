using System.Linq;
using UnityEngine;

namespace FlyZone.Missions
{
    public enum Sight
    {
        None,
        /// <summary>The companion computer points out a possible person, still too far to recognise.</summary>
        Hint,
        /// <summary>Recognised: the seconds count.</summary>
        Seen,
    }

    /// <summary>A missing person (a training mannequin) of the search mission, lying, sitting or waving.</summary>
    public sealed class MissingPerson : MonoBehaviour
    {
        [SerializeField, Tooltip("Corners of the person's box and its middle are derived from these points (head, chest, feet).")]
        Transform[] points = System.Array.Empty<Transform>();
        [SerializeField, Tooltip("Shown above the person once found.")] GameObject foundMarker;
        [SerializeField, Tooltip("Swings to and fro, or empty.")] Transform wavingArm;

        const float WaveDegrees = 24f, WavesPerSecond = .8f;
        Quaternion armRest;

        public bool Found { get; private set; }
        /// <summary>The area the person is in: an index into <see cref="SearchArea.Places"/>.</summary>
        public int Place { get; private set; }
        /// <summary>What the drone's camera makes of this person right now.</summary>
        public Sight Sight { get; internal set; }
        /// <summary>Seconds the camera has held this person so far.</summary>
        public float Held { get; private set; }
        public Transform[] Points => points;
        public Vector3 Middle => points.Aggregate(Vector3.zero, (sum, p) => sum + p.position) / Mathf.Max(1, points.Length);

        public void Configure(Transform[] bodyPoints, GameObject marker, Transform arm) => (points, foundMarker, wavingArm) = (bodyPoints, marker, arm);

        void Awake()
        {
            if (wavingArm != null) armRest = wavingArm.localRotation;
        }

        internal void PlaceAt(int place, Vector3 position, float yaw)
        {
            Place = place;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Held = 0f;
            Sight = Sight.None;
            SetFound(false);
        }

        /// <summary>One step of watching: true in the step in which the person has been seen long enough.</summary>
        internal bool Watch(bool seen, float seconds, float needed)
        {
            if (Found) return false;
            Held = Mathf.Clamp(Held + (seen ? seconds : -seconds), 0f, needed);
            if (Held < needed) return false;
            SetFound(true);
            return true;
        }

        void SetFound(bool found)
        {
            Found = found;
            if (foundMarker != null) foundMarker.SetActive(found);
        }

        void Update()
        {
            if (wavingArm != null)
                wavingArm.localRotation = armRest * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * WavesPerSecond * 2f * Mathf.PI) * WaveDegrees);
        }
    }
}
