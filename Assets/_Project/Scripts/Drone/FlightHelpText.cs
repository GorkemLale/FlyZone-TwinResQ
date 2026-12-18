using System.Text;
using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>Builds the text of the temporary flight help/status overlay. Plain C#, so it is unit-tested.</summary>
    public static class FlightHelpText
    {
        public const string Controls =
            "KEYBOARD\n" +
            "Space   arm / disarm (throttle at 0)\n" +
            "W / S   throttle up / down (holds)\n" +
            "A / D   turn left / right\n" +
            "Arrows  fly forward, back, left, right\n" +
            "C       camera (chase / FPV)\n" +
            "R       back to the pad\n" +
            "H       back to the hangar\n" +
            "F1      hide this panel\n" +
            "\n" +
            "GAMEPAD  Start arm, left stick throttle/turn,\n" +
            "         right stick fly, Y camera, Select reset";

        /// <summary>Status lines: armed state, throttle source and percent, altitude, and a hint when arming is blocked.</summary>
        /// <param name="hoverThrottle">Throttle fraction this drone needs to hover; 0 or less hides the number.</param>
        public static string Status(bool armed, float throttle, bool keyboardThrottle, float altitudeMetres, float armThreshold,
            float hoverThrottle = DroneConfig.DefaultHoverThrottle)
        {
            var sb = new StringBuilder();
            sb.Append(armed ? "ARMED" : "DISARMED");
            sb.Append("   Throttle ").Append(Mathf.RoundToInt(Mathf.Clamp01(throttle) * 100f)).Append('%');
            sb.Append(keyboardThrottle ? " (W/S)" : " (stick)");
            if (float.IsFinite(altitudeMetres))
            {
                sb.Append("   Height ").Append(altitudeMetres.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(" m");
            }

            if (!armed)
            {
                sb.Append('\n');
                sb.Append(throttle < armThreshold
                    ? "Press Space (or Start) to arm, then hold W to climb." + HoverHint(hoverThrottle)
                    : "Lower the throttle to 0 to arm (S, or left stick down).");
            }

            return sb.ToString();
        }

        /// <summary>" Hover is near N%." for a drone that can hover; a warning when it is too heavy to lift off.</summary>
        public static string HoverHint(float hoverThrottle)
        {
            if (!(hoverThrottle > 0f)) return "";
            if (hoverThrottle >= 1f) return " This drone is too heavy to lift off.";
            return " Hover is near " + Mathf.RoundToInt(hoverThrottle * 100f) + "%.";
        }
    }
}
