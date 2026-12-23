using FlyZone.Core.Text;
using FlyZone.Missions;
using UnityEngine;

namespace FlyZone.UI.Missions
{
    /// <summary>Pure text for the camera picture of the search mission.</summary>
    public static class SearchHudViewModel
    {
        const float NearPlaceM = 20f;
        static readonly string[] Arrows = { "↑", "↗", "→", "↘", "↓", "↙", "←", "↖" };

        /// <summary>An arrow for a bearing seen from the drone: 0 is straight ahead, 90 to the right.</summary>
        public static string Arrow(float bearingDeg) => Arrows[(Mathf.RoundToInt(bearingDeg / 45f) % 8 + 8) % 8];

        /// <summary>Which camera films and how far away it can make out a person.</summary>
        public static string CameraLine(SearchKit kit, float zoom, float rangeM) => kit.Gimbal
            ? Loc.F("Gimbal camera {0:0}×   ·   recognises people up to {1:0} m", zoom, rangeM)
            : Loc.F("FPV camera   ·   recognises people up to {0:0} m", rangeM);

        public static string Keys(SearchKit kit)
        {
            string text = kit.Gimbal ? Loc.T("Q/E  Tilt down/up") + "     " : "";
            if (kit.MaxZoom > 1f) text += Loc.T("Z  Zoom") + "     ";
            return text + Loc.T("V  Picture size");
        }

        /// <summary>The one thing to do now: keep away, hold still, look closer, where to search next, or (no place left) to go home.</summary>
        public static string Guide(bool tooClose, float safeDistanceM, float? heldSeconds, float holdSeconds, bool hint, string place, float bearingDeg, float distanceM,
            float heightM = 0f, float highestM = float.PositiveInfinity)
        {
            if (tooClose) return Loc.F("Too close! Stay at least {0:0.#} m away from people.", safeDistanceM);
            if (heldSeconds is float held) return Loc.F("Keep them in the picture… {0:0.0} / {1:0.#} s", held, holdSeconds);
            if (hint) return Loc.T("The computer has noticed something. Get closer or zoom in.");
            // Only once there: on the way it is right to fly high, over the roofs and trees.
            if (place != null && distanceM < NearPlaceM && heightM > highestM)
                return Loc.F("Too high for this camera. Fly lower than {0:0} m.", Mathf.Floor(highestM));
            return place == null ? Loc.T("Everybody is found. Fly back and land.") : Loc.F("Somebody is missing here: {0}   {1} {2:0} m", Loc.T(place), Arrow(bearingDeg), distanceM);
        }
    }
}
