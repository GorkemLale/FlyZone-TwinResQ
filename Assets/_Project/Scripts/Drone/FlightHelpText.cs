using System.Text;
using FlyZone.Core.Text;
using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>Builds the lines of the flight help panel, in the player's language (Loc).
    /// Plain C#, so it is unit-tested. The keys under it come from <see cref="KeyList"/>.</summary>
    public static class FlightHelpText
    {
        /// <summary>Status lines: armed state, throttle source and percent (or the motors' power), altitude, and a hint when arming is blocked.</summary>
        /// <param name="hoverThrottle">Throttle fraction this drone needs to hover; 0 or less hides the number.</param>
        /// <param name="armingLocked">True while the pre-flight check holds the arm switch.</param>
        /// <param name="crashed">True after a crash, until the drone is reset.</param>
        /// <param name="motorPower">What the motors get while the hover assist is on, 0–1; null while the pilot has the throttle.</param>
        /// <param name="grounded">True once the mission is won: the motors stay off until the next attempt.</param>
        public static string Status(bool armed, float throttle, bool keyboardThrottle, float altitudeMetres, float armThreshold,
            float hoverThrottle = DroneConfig.DefaultHoverThrottle, bool armingLocked = false, bool crashed = false,
            float? motorPower = null, bool grounded = false)
        {
            var sb = new StringBuilder();
            sb.Append(Loc.T(armed ? "ARMED" : "DISARMED"));
            sb.Append("   ");
            if (motorPower is float power)
            {
                sb.Append(Loc.F("Motor power {0}%", Percent(power)));
            }
            else
            {
                sb.Append(Loc.F("Throttle {0}%", Percent(throttle)));
                sb.Append(keyboardThrottle ? " (W/S)" : " " + Loc.T("(stick)"));
            }

            if (float.IsFinite(altitudeMetres))
            {
                sb.Append("   ").Append(Loc.F("Height {0:0.0} m", altitudeMetres));
            }

            if (crashed)
            {
                sb.Append('\n').Append(Loc.T("Crashed! Press R (or Select) to go back to the pad."));
            }
            else if (grounded)
            {
                sb.Append('\n').Append(Loc.T("Mission complete: the motors stay off. R flies again, H goes back to the workshop."));
            }
            else if (!armed && armingLocked)
            {
                sb.Append('\n').Append(Loc.T("Finish the pre-flight check to arm."));
            }
            else if (!armed)
            {
                sb.Append('\n');
                sb.Append(throttle < armThreshold
                    ? Loc.T("Press Space (or Start) to arm, then hold W to climb.")
                        // Only who sets the throttle has to know where the drone hovers; "too heavy" matters to everybody.
                        + (motorPower.HasValue && hoverThrottle < 1f ? "" : HoverHint(hoverThrottle))
                    : Loc.T("Lower the throttle to 0 to arm (S, or left stick down)."));
            }

            return sb.ToString();
        }

        private static int Percent(float share) => Mathf.RoundToInt(Mathf.Clamp01(share) * 100f);

        /// <summary>What the hover assist does for the pilot, or that it is off and how to switch it on. Acro mode pauses it:
        /// then what that means instead.</summary>
        public static string Assist(bool on, bool acro) => acro
            ? Loc.T("ACRO mode (M): the drone does not level itself. Centred arrows keep its tilt; push the other way to level it.")
            : on ? Loc.T("Hover assist ON (G): W climbs, S descends. Let go and the drone stays where it is.")
            : Loc.T("Hover assist is OFF: press G to switch it on.") + "\n" + Loc.T("W/S set the throttle, and the wind moves the drone.");

        /// <summary>In place of the list of keys while it is hidden. On many laptops F1 alone is a key for sound or brightness.</summary>
        public static string KeysHidden => Loc.T("Press F1 (or Fn + F1) to show the keys.");

        /// <summary>" Hover is near N%." for a drone that can hover; a warning when it is too heavy to lift off.</summary>
        public static string HoverHint(float hoverThrottle)
        {
            if (!(hoverThrottle > 0f)) return "";
            if (hoverThrottle >= 1f) return " " + Loc.T("This drone is too heavy to lift off.");
            return " " + Loc.F("Hover is near {0}%.", Mathf.RoundToInt(hoverThrottle * 100f));
        }
    }
}
