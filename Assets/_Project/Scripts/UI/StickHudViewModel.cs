using FlyZone.Core;
using FlyZone.Core.Text;
using UnityEngine;

namespace FlyZone.UI.Flight
{
    /// <summary>
    /// Pure maths and text for the on-screen sticks (Mode 2: throttle and turn on the left, tilt on the right), so the
    /// layout and wording are covered by EditMode tests. Positions are percentages of the box, from its top-left corner.
    /// With the hover assist the left stick is no throttle: it climbs above its middle, descends below it and holds the
    /// height in between, and the bar shows the power the assist gives the motors for that.
    /// </summary>
    public static class StickHudViewModel
    {
        public static string LeftLabel(IPilotSticks s) =>
            Loc.T(s.HoverAssistOn ? "Height · Turn  (W/S, A/D)" : "Throttle · Turn  (W/S, A/D)");
        public static string RightLabel => Loc.T("Tilt  (arrows)");
        public static string HoverLabel => Loc.T("hover");
        public static string AssistTag => Loc.T("HOVER ASSIST");
        public static string AssistOffTag => Loc.T("HOVER ASSIST OFF · press G");
        public static string DisarmedTag => Loc.T("DISARMED");

        /// <summary>Where the dot sits for a stick at (x, y), each −1…1 and clamped: x right, y up.</summary>
        public static Vector2 Dot(float x, float y) => new Vector2((Clamp(x) + 1f) * 50f, (1f - Clamp(y)) * 50f);

        /// <summary>Left stick: yaw across, throttle up the box (0 at the bottom, full at the top), or with the hover assist
        /// the climb command (0 in the middle).</summary>
        public static Vector2 LeftDot(IPilotSticks s) => Dot(s.Yaw, s.HoverAssistOn ? s.Climb : Mathf.Clamp01(s.Throttle) * 2f - 1f);

        /// <summary>Right stick: roll across, pitch up the box (forward is up).</summary>
        public static Vector2 RightDot(IPilotSticks s) => Dot(s.Roll, s.Pitch);

        /// <summary>Height of the throttle bar's fill, 0–100.</summary>
        public static float ThrottleFill(float throttle) => Mathf.Clamp01(Finite(throttle)) * 100f;

        /// <summary>The same for a pilot: the throttle, or with the hover assist what the motors get.</summary>
        public static float ThrottleFill(IPilotSticks s) => ThrottleFill(s.HoverAssistOn ? s.MotorThrottle : s.Throttle);

        /// <summary>Height of the hover line from the bottom of the bar, 0–100, or null when the hover throttle is unknown
        /// or the drone cannot hover at all.</summary>
        public static float? HoverLine(float hoverThrottle) =>
            float.IsFinite(hoverThrottle) && hoverThrottle > 0f && hoverThrottle <= 1f ? hoverThrottle * 100f : (float?)null;

        public static string ThrottleText(float throttle) =>
            Loc.F("Throttle {0}%", Mathf.RoundToInt(ThrottleFill(throttle)));

        /// <summary>The line under the bar: what the bar shows, in words.</summary>
        public static string ThrottleText(IPilotSticks s) => s.HoverAssistOn
            ? Loc.F("Motor power {0}%", Mathf.RoundToInt(ThrottleFill(s)))
            : ThrottleText(s.Throttle);

        /// <summary>Disarmed with the throttle above the arming limit: the drone will not arm until it comes down.</summary>
        public static bool ThrottleBlocksArming(IPilotSticks s) =>
            !s.Armed && Finite(s.Throttle) >= s.ArmThrottleThreshold;

        public static string LowerThrottleTag => Loc.T("Lower the throttle to arm");

        /// <summary>True when the pilot switched the hover assist off: worth a warning, unlike acro mode, which pauses it.</summary>
        public static bool AssistOff(IPilotSticks s) => !s.HoverAssistOn && !s.Acro;

        /// <summary>The tag over the sticks: why the drone will not arm, disarmed when the motors are off, whether the hover
        /// assist flies along, nothing in acro mode.</summary>
        public static string Tag(IPilotSticks s) =>
            ThrottleBlocksArming(s) ? LowerThrottleTag : !s.Armed ? DisarmedTag : s.HoverAssistOn ? AssistTag : AssistOff(s) ? AssistOffTag : "";

        static float Clamp(float v) => Mathf.Clamp(Finite(v), -1f, 1f);
        static float Finite(float v) => float.IsFinite(v) ? v : 0f;
    }
}
