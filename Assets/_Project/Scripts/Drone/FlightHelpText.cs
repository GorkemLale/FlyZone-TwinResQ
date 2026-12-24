using System.Text;
using FlyZone.Core.Text;
using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>Builds the status lines of the flight help panel, in the player's language (Loc).
    /// Plain C#, so it is unit-tested. The keys under it come from <see cref="KeyList"/>.</summary>
    public static class FlightHelpText
    {
        /// <summary>Status lines: armed state, throttle source and percent, altitude, and a hint when arming is blocked.</summary>
        /// <param name="hoverThrottle">Throttle fraction this drone needs to hover; 0 or less hides the number.</param>
        /// <param name="armingLocked">True while the pre-flight check holds the arm switch.</param>
        /// <param name="crashed">True after a crash, until the drone is reset.</param>
        /// <param name="altitudeHold">The assist's state, or null to leave the line out.</param>
        /// <param name="acro">True in acro mode: a warning replaces the assist line, which acro pauses.</param>
        public static string Status(bool armed, float throttle, bool keyboardThrottle, float altitudeMetres, float armThreshold,
            float hoverThrottle = DroneConfig.DefaultHoverThrottle, bool armingLocked = false, bool crashed = false,
            bool? altitudeHold = null, bool acro = false)
        {
            var sb = new StringBuilder();
            sb.Append(Loc.T(armed ? "ARMED" : "DISARMED"));
            sb.Append("   ").Append(Loc.F("Throttle {0}%", Mathf.RoundToInt(Mathf.Clamp01(throttle) * 100f)));
            sb.Append(keyboardThrottle ? " (W/S)" : " " + Loc.T("(stick)"));
            if (float.IsFinite(altitudeMetres))
            {
                sb.Append("   ").Append(Loc.F("Height {0:0.0} m", altitudeMetres));
            }

            if (acro)
            {
                sb.Append('\n').Append(Loc.T("ACRO mode (M): the drone does not level itself. Centred arrows keep its tilt; push the other way to level it."));
            }
            else if (altitudeHold.HasValue)
            {
                sb.Append('\n').Append(Loc.T(altitudeHold.Value
                    ? "Hover assist ON (G): W climbs, S descends. Let go and the drone stays where it is."
                    : "Hover assist OFF (G): W/S set the throttle, and the wind moves the drone."));
            }

            if (crashed)
            {
                sb.Append('\n').Append(Loc.T("Crashed! Press R (or Select) to go back to the pad."));
            }
            else if (!armed && armingLocked)
            {
                sb.Append('\n').Append(Loc.T("Finish the pre-flight check to arm."));
            }
            else if (!armed)
            {
                sb.Append('\n');
                sb.Append(throttle < armThreshold
                    ? Loc.T("Press Space (or Start) to arm, then hold W to climb.") + HoverHint(hoverThrottle)
                    : Loc.T("Lower the throttle to 0 to arm (S, or left stick down)."));
            }

            return sb.ToString();
        }

        /// <summary>" Hover is near N%." for a drone that can hover; a warning when it is too heavy to lift off.</summary>
        public static string HoverHint(float hoverThrottle)
        {
            if (!(hoverThrottle > 0f)) return "";
            if (hoverThrottle >= 1f) return " " + Loc.T("This drone is too heavy to lift off.");
            return " " + Loc.F("Hover is near {0}%.", Mathf.RoundToInt(hoverThrottle * 100f));
        }
    }
}
