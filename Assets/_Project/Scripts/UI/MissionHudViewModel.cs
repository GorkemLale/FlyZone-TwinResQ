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
        public static string RetryHint => Loc.T("R  Fly again        H  Back to the hangar") + "        " + Loc.SwitchHint;

        public static string Title(MissionDefinition definition) => Loc.Upper(Loc.T(definition.DisplayName));

        public static string ObjectiveText(ObjectiveDefinition objective)
        {
            switch (objective.Kind)
            {
                case ObjectiveKind.Takeoff: return Loc.F("Take off to {0:0.#} m", objective.Altitude);
                case ObjectiveKind.Hover: return Loc.F("Hover for {0:0.#} s", objective.Seconds);
                case ObjectiveKind.PassGate: return Loc.F("Fly through gate {0}", objective.GateIndex + 1);
                case ObjectiveKind.Land: return Loc.T("Land on the pad");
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
                    return Loc.T("Follow the yellow marker.");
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

        public static string ResultDetail(MissionResult? result, int gatesTotal)
        {
            if (!result.HasValue) return Loc.T("Try again: every objective counts.");
            MissionResult r = result.Value;
            return Loc.F("Time {0}   ·   Gates {1}/{2}   ·   Landed {3:0.00} m from the centre",
                Clock(r.ElapsedSeconds), Mathf.RoundToInt(r.Score.Gates * gatesTotal), gatesTotal, r.LandingDistance);
        }
    }
}
