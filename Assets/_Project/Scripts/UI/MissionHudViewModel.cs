using System.Linq;
using FlyZone.Core.Text;
using FlyZone.Missions;
using UnityEngine;

namespace FlyZone.UI.Missions
{
    public enum ObjectiveRowState
    {
        Todo,
        Current,
        Done,
    }

    /// <summary>Pure text for the mission HUD, so the wording is covered by EditMode tests.</summary>
    public static class MissionHudViewModel
    {
        public static string RetryHint => Loc.Keys("R  Fly again        H  Back to the workshop") + "        " + Loc.SwitchHint;

        public static string Title(MissionDefinition definition) => Loc.Upper(Loc.T(definition.DisplayName));

        public static string ObjectiveText(ObjectiveDefinition objective)
        {
            switch (objective.Kind)
            {
                case ObjectiveKind.Takeoff: return Loc.F("Take off to {0:0.#} m", objective.Altitude);
                case ObjectiveKind.Hover: return Loc.F("Hover for {0:0.#} s", objective.Seconds);
                case ObjectiveKind.PassGate: return Loc.F("Fly through gate {0}", objective.GateIndex + 1);
                case ObjectiveKind.Land: return Loc.T("Land on the pad");
                case ObjectiveKind.FindPeople: return Loc.F("Find the {0} missing people", objective.Count);
                default: return objective.Kind.ToString();
            }
        }

        public static ObjectiveRowState RowState(int row, int currentIndex, MissionState state)
        {
            if (state == MissionState.Completed || row < currentIndex) return ObjectiveRowState.Done;
            return row == currentIndex && state != MissionState.Failed ? ObjectiveRowState.Current : ObjectiveRowState.Todo;
        }

        /// <param name="found">People found so far, shown while the search is on.</param>
        public static string RowText(ObjectiveDefinition objective, ObjectiveRowState state, int found = 0)
        {
            string mark = state == ObjectiveRowState.Done ? "✓" : state == ObjectiveRowState.Current ? (Loc.RightToLeft ? "◀" : "►") : "•";
            string count = objective.Kind == ObjectiveKind.FindPeople && state == ObjectiveRowState.Current ? $"  ({found}/{objective.Count})" : "";
            return $"{mark}  {ObjectiveText(objective)}{count}";
        }

        /// <summary>"m:ss / m:ss" — elapsed time and the limit.</summary>
        public static string Timer(float elapsedSeconds, float limitSeconds) => Loc.Isolate($"{Clock(elapsedSeconds)} / {Clock(limitSeconds)}");

        public static string Clock(float seconds)
        {
            int whole = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{whole / 60}:{whole % 60:00}";
        }

        /// <summary>The pointer's badge: the next gate's number, or the H of the pad.</summary>
        public static string PointerText(ObjectiveDefinition step) => step.Kind == ObjectiveKind.PassGate ? (step.GateIndex + 1).ToString() : "H";

        public static string PointerDistance(float metres) => Loc.F("{0:0} m", metres);

        /// <summary>
        /// Where the pointer stands on the screen and which way its tip shows (degrees clockwise from right). A place in
        /// view gets the pointer above it, tip down; for any other the pointer stays near the middle and shows the way.
        /// </summary>
        /// <param name="viewport">The place as Camera.WorldToViewportPoint gives it.</param>
        /// <param name="above">The point over it where the tip stands; close to a gate it is higher than the screen.</param>
        /// <param name="panels">Panels that cover the picture: a place under one of them is not in view.</param>
        public static (Vector2 at, float tipDeg, bool inView) Pointer(Vector3 viewport, Vector3 above, Vector2 screen, params Rect[] panels)
        {
            const float edge = .03f, top = .89f, across = .27f, down = .24f; // of the screen: clear of the panels at the sides
            if (viewport.z > 0f && viewport.x > edge && viewport.x < 1f - edge && viewport.y > edge && viewport.y < 1f - edge)
            {
                if (above.z <= 0f) above = new Vector3(viewport.x, top);
                var at = new Vector2(Mathf.Clamp(above.x, edge, 1f - edge) * screen.x, (1f - Mathf.Min(above.y, top)) * screen.y);
                if (!panels.Any(p => p.Contains(at))) return (at, 90f, true);
            }

            // Behind the camera the picture is mirrored.
            var way = new Vector2((viewport.x - .5f) * screen.x, (.5f - viewport.y) * screen.y) * (viewport.z > 0f ? 1f : -1f);
            if (way.sqrMagnitude < 1f) way = Vector2.up; // right behind: down on the screen, "turn round"
            float reach = 1f / new Vector2(way.x / (across * screen.x), way.y / (down * screen.y)).magnitude;
            return (screen * .5f + way * reach, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg, false);
        }

        /// <summary>One line under the objectives telling the pilot what to do right now.</summary>
        /// <param name="pastGate">The drone is on the far side of the next gate.</param>
        public static string Status(MissionRunner runner, bool pastGate = false)
        {
            switch (runner.State)
            {
                case MissionState.Waiting:
                    return Loc.T("Take off to start the clock.");
                case MissionState.Completed:
                    return Loc.T("Mission complete!");
                case MissionState.Failed:
                    return Loc.T(runner.FailReason == MissionFailReason.Crashed ? "Crashed." : "Time is up.");
            }

            if (!(runner.Current is ObjectiveDefinition objective)) return "";
            switch (objective.Kind)
            {
                case ObjectiveKind.Hover:
                    return runner.HoverHeldSeconds > 0f
                        ? Loc.F("Hold still… {0:0.0} / {1:0.#} s", runner.HoverHeldSeconds, objective.Seconds)
                        : Loc.F("Stay above {0:0.#} m and hold still.", objective.Altitude);
                case ObjectiveKind.PassGate:
                    if (runner.WrongGate is int gate && gate != objective.GateIndex)
                        return Loc.F("That was gate {0}. Gate {1} is next.", gate + 1, objective.GateIndex + 1);
                    if (runner.WrongGate.HasValue) return Loc.T("That was the wrong way. Go round and come through from the other side.");
                    return pastGate ? Loc.F("The way into gate {0} is on its other side: go round it.", objective.GateIndex + 1) : Loc.T("Follow the yellow marker.");
                case ObjectiveKind.FindPeople:
                    return Loc.T("Look for them in the camera picture.");
                case ObjectiveKind.Land:
                    return Loc.T(runner.LandedOutsideZone ? "Not on the pad: lift off and land inside the yellow square." : "Come down gently on the pad.");
                default:
                    return "";
            }
        }

        public static string ResultTitle(MissionState state, MissionFailReason? reason)
        {
            if (state == MissionState.Completed) return Loc.T("MISSION COMPLETE");
            return Loc.T(reason == MissionFailReason.Crashed ? "CRASHED" : "TIME IS UP");
        }

        public static string ResultScore(MissionResult? result) =>
            result.HasValue ? Loc.F("Score  {0} / 100", result.Value.Score.Total) : Loc.T("No score this time");

        /// <summary>The result line of any mission: gates for the course, people and distance for a search.</summary>
        public static string ResultDetail(MissionRunner runner)
        {
            int people = runner.Definition.PeopleCount;
            if (people == 0) return runner.Result is MissionResult result ? ResultDetail(result, runner.Definition.GateCount)
                : Loc.F("Objectives done: {0} of {1}. Finish them all to get a score.", runner.CurrentIndex, runner.Definition.Objectives.Length);
            string found = Loc.F("People found {0}/{1}", runner.PeopleFound, people);
            string close = runner.CloseCalls == 0 ? Loc.T("Always at a safe distance") : Loc.F("Too close to people: {0} times", runner.CloseCalls);
            return (runner.Result.HasValue ? Loc.F("Time {0}", Clock(runner.ElapsedSeconds)) + "   ·   " : "") + found + "   ·   " + close;
        }

        /// <summary>Where the score comes from, "Time 30/30 · Gates 30/30 · Landing 28/40"; empty without a score.</summary>
        public static string ResultPoints(MissionResult? result, ScoreWeights weights)
        {
            if (!result.HasValue) return "";
            var points = ScoreCalculator.Points(result.Value.Score, weights);
            var names = new[] { "Time {0}/{1}", "Gates {0}/{1}", "Landing {0}/{1}", "Safe distance {0}/{1}" };
            return string.Join("   ·   ", names.Zip(points, (name, p) => p.most > 0 ? Loc.F(name, p.points, p.most) : null).Where(s => s != null));
        }

        public static string ResultDetail(MissionResult r, int gatesTotal)
        {
            return Loc.F("Time {0}   ·   Gates {1}/{2}   ·   Landed {3:0.00} m from the centre",
                Clock(r.ElapsedSeconds), Mathf.RoundToInt(r.Score.Gates * gatesTotal), gatesTotal, r.LandingDistance);
        }
    }
}
