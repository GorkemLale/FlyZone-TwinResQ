using System;
using System.Linq;
using FlyZone.Core;
using UnityEngine;
using Random = System.Random;

namespace FlyZone.Missions
{
    /// <summary>Where a missing person may be: one area of the field and the spots in it.</summary>
    [Serializable]
    public struct SearchPlace
    {
        [Tooltip("English name, a Loc key.")] public string Name;
        public Vector3 Centre;
        [Tooltip("x and z in metres; y is the person's heading in degrees.")] public Vector3[] Spots;
    }

    /// <summary>
    /// The search part of a search-and-rescue mission: puts the people down at new places for every attempt, watches the
    /// drone's camera picture for them and notes when the drone flies too close. The <see cref="MissionDirector"/> runs it.
    /// </summary>
    public sealed class SearchArea : MonoBehaviour
    {
        [SerializeField] SearchPlace[] places = Array.Empty<SearchPlace>();
        [SerializeField] MissingPerson[] people = Array.Empty<MissingPerson>();
        [SerializeField] SearchCamera searchCamera;
        [SerializeField, Min(.1f), Tooltip("How long a person must be held in the picture, in seconds.")] float holdSeconds = 2f;
        [SerializeField, Min(0f), Tooltip("Flying closer to a person than this is unsafe, in metres.")] float safeDistanceM = 3f;

        // The drone must leave this far beyond the safe distance before another approach counts again.
        const float LeaveMarginM = 1f;

        readonly RaycastHit[] hits = new RaycastHit[16];
        bool tooClose;
        Transform drone;

        public SearchPlace[] Places => places;
        public MissingPerson[] People => people;
        public SearchCamera Camera => searchCamera;
        public float HoldSeconds => holdSeconds;
        public float SafeDistanceM => safeDistanceM;
        public bool TooClose => tooClose;

        /// <summary>The person the camera recognises right now, or null. Of several, the one held the longest: the next to be found.</summary>
        public MissingPerson Seen => people.Where(p => p.Sight == Sight.Seen).OrderByDescending(p => p.Held).FirstOrDefault();
        /// <summary>A possible person the companion computer points out, still too far to recognise, or null.</summary>
        public MissingPerson Hint => people.FirstOrDefault(p => p.Sight == Sight.Hint);

        public void Configure(SearchPlace[] areas, MissingPerson[] missing, SearchCamera camera) => (places, people, searchCamera) = (areas, missing, camera);

        public void Begin(Transform carrier)
        {
            drone = carrier;
            searchCamera.Begin(carrier, LoadoutSession.Current?.Build);
            Scatter(new Random());
        }

        /// <summary>A new attempt: one person in each area, at any of its spots, poses shuffled.</summary>
        public void Scatter(Random random)
        {
            var poses = people.OrderBy(_ => random.Next()).ToArray();
            for (int i = 0; i < poses.Length; i++)
            {
                int place = i % places.Length;
                var spot = places[place].Spots[random.Next(places[place].Spots.Length)];
                poses[i].PlaceAt(place, transform.TransformPoint(new Vector3(spot.x, 0f, spot.z)), spot.y);
            }
            tooClose = false;
            searchCamera.ResetView();
        }

        /// <summary>One physics step: tells the runner whom the camera found and when the drone came too close.</summary>
        public void Step(MissionRunner runner, Vector3 dronePosition, float seconds)
        {
            bool searching = runner.State == MissionState.Running && runner.Current is ObjectiveDefinition o && o.Kind == ObjectiveKind.FindPeople;
            if (searching) searchCamera.Follow();
            float nearest = float.PositiveInfinity;
            foreach (var person in people)
            {
                nearest = Mathf.Min(nearest, person.Points.Min(p => Vector3.Distance(p.position, dronePosition)));
                person.Sight = Sight.None;
                if (!searching || person.Found) continue;
                float distance = Vector3.Distance(person.Middle, searchCamera.transform.position);
                bool inView = distance <= searchCamera.Range * SearchOptics.CompanionReach && InView(person);
                bool seen = inView && distance <= searchCamera.Range;
                person.Sight = seen ? Sight.Seen : inView && searchCamera.Kit.Companion ? Sight.Hint : Sight.None;
                if (!person.Watch(seen, seconds, holdSeconds)) continue;
                person.Sight = Sight.None;
                runner.PersonFound();
            }

            bool near = runner.State == MissionState.Running && nearest < safeDistanceM + (tooClose ? LeaveMarginM : 0f);
            if (near && !tooClose) runner.CameTooClose();
            tooClose = near;
        }

        bool InView(MissingPerson person)
        {
            var eye = searchCamera.transform;
            if (!SearchOptics.InPicture(eye.position, eye.rotation, searchCamera.Fov, searchCamera.Aspect, person.Middle)) return false;
            // Seen as soon as any part of the body in the picture is clear: legs behind a wall do not hide a waving arm,
            // but an arm outside the picture does not show somebody whose rest is behind the wall.
            return person.Points.Any(p =>
                SearchOptics.InPicture(eye.position, eye.rotation, searchCamera.Fov, searchCamera.Aspect, p.position) &&
                Clear(eye.position, p.position, person.transform));
        }

        bool Clear(Vector3 from, Vector3 to, Transform person)
        {
            var way = to - from;
            int count = Physics.RaycastNonAlloc(from, way.normalized, hits, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i].collider.transform;
                if (!hit.IsChildOf(person) && (drone == null || !hit.IsChildOf(drone))) return false;
            }
            return true;
        }

        /// <summary>The nearest area with somebody still missing, or -1.</summary>
        public int NearestOpenPlace(Vector3 from)
        {
            int best = -1;
            float distance = float.PositiveInfinity;
            foreach (var person in people)
            {
                if (person.Found) continue;
                float d = Vector3.Distance(places[person.Place].Centre, from);
                if (d < distance) (best, distance) = (person.Place, d);
            }
            return best;
        }
    }
}
