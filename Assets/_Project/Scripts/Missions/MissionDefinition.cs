using System;
using UnityEngine;

namespace FlyZone.Missions
{
    public enum ObjectiveKind
    {
        /// <summary>Climb to <see cref="ObjectiveDefinition.Altitude"/> metres above the ground.</summary>
        Takeoff,
        /// <summary>Stay at or above <see cref="ObjectiveDefinition.Altitude"/>, nearly still, for <see cref="ObjectiveDefinition.Seconds"/>.</summary>
        Hover,
        /// <summary>Fly forward through gate <see cref="ObjectiveDefinition.GateIndex"/>.</summary>
        PassGate,
        /// <summary>Come to rest inside the landing zone.</summary>
        Land,
        /// <summary>Find <see cref="ObjectiveDefinition.Count"/> people with the drone's camera (<see cref="SearchArea"/>).</summary>
        FindPeople,
    }

    [Serializable]
    public struct ObjectiveDefinition
    {
        public ObjectiveKind Kind;
        [Min(0f), Tooltip("Takeoff: target height. Hover: lowest allowed height. Metres above the ground.")]
        public float Altitude;
        [Min(0f), Tooltip("Hover: how long to hold, in seconds.")]
        public float Seconds;
        [Min(0), Tooltip("PassGate: the GateTrigger index in the scene.")]
        public int GateIndex;
        [Min(0), Tooltip("FindPeople: how many people are missing.")]
        public int Count;

        public static ObjectiveDefinition Takeoff(float altitude) => new ObjectiveDefinition { Kind = ObjectiveKind.Takeoff, Altitude = altitude };
        public static ObjectiveDefinition Hover(float minAltitude, float seconds) => new ObjectiveDefinition { Kind = ObjectiveKind.Hover, Altitude = minAltitude, Seconds = seconds };
        public static ObjectiveDefinition Gate(int index) => new ObjectiveDefinition { Kind = ObjectiveKind.PassGate, GateIndex = index };
        public static ObjectiveDefinition FindPeople(int count) => new ObjectiveDefinition { Kind = ObjectiveKind.FindPeople, Count = count };
        public static ObjectiveDefinition Land() => new ObjectiveDefinition { Kind = ObjectiveKind.Land };
    }

    [Serializable]
    public struct ScoreWeights
    {
        [Min(0f)] public float Time;
        [Min(0f)] public float Gates;
        [Min(0f)] public float Landing;
        [Min(0f), Tooltip("Keeping a safe distance from people.")] public float Safety;

        public ScoreWeights(float time, float gates, float landing, float safety = 0f)
        {
            Safety = safety;
            Time = time;
            Gates = gates;
            Landing = landing;
        }
    }

    /// <summary>
    /// One mission: ordered objectives, the clock and how the score is weighted. The objectives are done
    /// strictly in order; the clock starts at lift-off.
    /// </summary>
    [CreateAssetMenu(menuName = "FlyZone/Mission Definition", fileName = "MissionDefinition")]
    public sealed class MissionDefinition : ScriptableObject
    {
        [SerializeField] string displayName = "Training flight";
        [SerializeField] ObjectiveDefinition[] objectives = Array.Empty<ObjectiveDefinition>();

        [Header("Clock")]
        [SerializeField, Min(1f), Tooltip("Seconds after lift-off before the mission fails.")]
        float timeLimitSeconds = 240f;
        [SerializeField, Min(0f), Tooltip("Finishing within this many seconds earns the full time score.")]
        float parTimeSeconds = 90f;

        [Header("Scoring")]
        [SerializeField] ScoreWeights weights = new ScoreWeights(0.3f, 0.3f, 0.4f);

        [Header("Landing zone")]
        [SerializeField] Vector3 landingZoneCenter = Vector3.zero;
        [SerializeField, Min(0.01f), Tooltip("Half the width of the square pad, in metres. The landing score falls to 0 this far from its centre.")]
        float landingZoneRadius = 1f;

        // Heights come from IDroneTelemetry.AltitudeAgl, measured from the drone's centre: the flyable drone's
        // centre sits about 0.23 m above the ground when it rests on its skids.
        [Header("Detection")]
        [SerializeField, Min(0f), Tooltip("Height above the ground that counts as lift-off and starts the clock.")]
        float liftoffHeight = 0.6f;
        [SerializeField, Min(0f), Tooltip("Hover: the fastest the drone may drift, in m/s.")]
        float hoverMaxSpeed = 0.6f;
        [SerializeField, Min(0f), Tooltip("Landing: the drone must touch the ground at or below this height, so standing against a gate is no landing.")]
        float landedHeight = 0.35f;
        [SerializeField, Min(0f), Tooltip("Landing: the drone must be slower than this, in m/s.")]
        float landedMaxSpeed = 0.3f;
        [SerializeField, Range(0f, 90f), Tooltip("Landing: the drone may lean this far, in degrees. Further over it is lying on its side.")]
        float landedMaxTilt = 45f;
        [SerializeField, Min(0f), Tooltip("Landing: how long it must stay down and still, in seconds.")]
        float landedSettleSeconds = 0.5f;

        public string DisplayName => displayName;
        public ObjectiveDefinition[] Objectives => objectives;
        public float TimeLimitSeconds => timeLimitSeconds;
        public float ParTimeSeconds => parTimeSeconds;
        public ScoreWeights Weights => weights;
        public Vector3 LandingZoneCenter => landingZoneCenter;
        public float LandingZoneRadius => landingZoneRadius;
        public float LiftoffHeight => liftoffHeight;
        public float HoverMaxSpeed => hoverMaxSpeed;
        public float LandedHeight => landedHeight;
        public float LandedMaxSpeed => landedMaxSpeed;
        public float LandedMaxTilt => landedMaxTilt;
        public float LandedSettleSeconds => landedSettleSeconds;

        public int GateCount
        {
            get
            {
                int count = 0;
                foreach (ObjectiveDefinition objective in objectives)
                    if (objective.Kind == ObjectiveKind.PassGate) count++;
                return count;
            }
        }

        /// <summary>People to find in the whole mission; 0 for a mission without a search.</summary>
        public int PeopleCount
        {
            get
            {
                int count = 0;
                foreach (ObjectiveDefinition objective in objectives)
                    if (objective.Kind == ObjectiveKind.FindPeople) count += objective.Count;
                return count;
            }
        }

        public void Configure(string name, ObjectiveDefinition[] steps, float timeLimit, float parTime,
            ScoreWeights scoreWeights, Vector3 zoneCenter, float zoneRadius)
        {
            displayName = name;
            objectives = steps ?? Array.Empty<ObjectiveDefinition>();
            timeLimitSeconds = Mathf.Max(1f, timeLimit);
            parTimeSeconds = Mathf.Clamp(parTime, 0f, timeLimitSeconds);
            weights = scoreWeights;
            landingZoneCenter = zoneCenter;
            landingZoneRadius = Mathf.Max(0.01f, zoneRadius);
        }
    }
}
