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
        public const string RetryHint = "R  Fly again        H  Back to the hangar";

        public static string ObjectiveText(ObjectiveDefinition objective)
        {
            switch (objective.Kind)
            {
                case ObjectiveKind.Takeoff: return $"Take off to {objective.Altitude:0.#} m";
                case ObjectiveKind.Hover: return $"Hover for {objective.Seconds:0.#} s";
                case ObjectiveKind.PassGate: return $"Fly through gate {objective.GateIndex + 1}";
                case ObjectiveKind.Land: return "Land on the pad";
                default: return objective.Kind.ToString();
            }
        }

        public static ObjectiveRowState RowState(int row, int currentIndex, MissionState state)
        {
            if (state == MissionState.Completed || row < currentIndex) return ObjectiveRowState.Done;
            return row == currentIndex && state != MissionState.Failed ? ObjectiveRowState.Current : ObjectiveRowState.Todo;
        }

        public static string RowText(ObjectiveDefinition objective, ObjectiveRowState state)
        {
            string mark = state == ObjectiveRowState.Done ? "✓" : state == ObjectiveRowState.Current ? "▶" : "•";
            return $"{mark}  {ObjectiveText(objective)}";
        }

        /// <summary>"m:ss / m:ss" — elapsed time and the limit.</summary>
        public static string Timer(float elapsedSeconds, float limitSeconds) => $"{Clock(elapsedSeconds)} / {Clock(limitSeconds)}";

        public static string Clock(float seconds)
        {
            int whole = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{whole / 60}:{whole % 60:00}";
        }

        /// <summary>One line under the objectives telling the pilot what to do right now.</summary>
        public static string Status(MissionRunner runner)
        {
            switch (runner.State)
            {
                case MissionState.Waiting:
                    return "Take off to start the clock.";
                case MissionState.Completed:
                    return "Mission complete!";
                case MissionState.Failed:
                    return runner.FailReason == MissionFailReason.Crashed ? "Crashed." : "Time is up.";
            }

            if (!(runner.Current is ObjectiveDefinition objective)) return "";
            switch (objective.Kind)
            {
                case ObjectiveKind.Hover:
                    return runner.HoverHeldSeconds > 0f
                        ? $"Hold still… {runner.HoverHeldSeconds:0.0} / {objective.Seconds:0.#} s"
                        : $"Stay above {objective.Altitude:0.#} m and hold still.";
                case ObjectiveKind.PassGate:
                    return "Follow the yellow marker.";
                case ObjectiveKind.Land:
                    return runner.LandedOutsideZone ? "Not on the pad: lift off and land inside the yellow square." : "Come down gently on the pad.";
                default:
                    return "";
            }
        }

        public static string ResultTitle(MissionState state, MissionFailReason? reason)
        {
            if (state == MissionState.Completed) return "MISSION COMPLETE";
            return reason == MissionFailReason.Crashed ? "CRASHED" : "TIME IS UP";
        }

        public static string ResultScore(MissionResult? result) => result.HasValue ? $"Score  {result.Value.Score.Total} / 100" : "No score this time";

        public static string ResultDetail(MissionResult? result, int gatesTotal)
        {
            if (!result.HasValue) return "Try again: every objective counts.";
            MissionResult r = result.Value;
            return $"Time {Clock(r.ElapsedSeconds)}   ·   Gates {Mathf.RoundToInt(r.Score.Gates * gatesTotal)}/{gatesTotal}   ·   Landed {r.LandingDistance:0.00} m from the centre";
        }
    }
}
