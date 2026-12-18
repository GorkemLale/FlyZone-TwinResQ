using UnityEngine;
using System.Collections.Generic;
using System.Globalization;
using FlyZone.Core.Rules;

namespace FlyZone.UI.Hangar
{
    // TODO(human) Translate labels into Turkish together with the info card.
    public static class BenchPanelViewModel
    {
        public static readonly string[] Slots =
        {
            "frame", "motor", "esc", "propeller", "battery", "flightController",
            "camera", "receiver", "companionComputer", "gnss", "gimbalCamera", "lidar"
        };

        public static string SlotLabel(string slot) => slot switch
        {
            "frame" => "Frame",
            "motor" => "Motors ×4",
            "esc" => "ESCs",
            "propeller" => "Propellers ×4",
            "battery" => "Battery",
            "flightController" => "Flight controller",
            "camera" => "FPV camera",
            "receiver" => "Receiver",
            "companionComputer" => "Companion computer",
            "gnss" => "GNSS",
            "gimbalCamera" => "Gimbal camera",
            "lidar" => "LiDAR",
            _ => slot,
        };

        /// <summary>Headline: errors block flight; without errors, unknown numbers are said plainly.</summary>
        public static (string text, bool ready) Status(bool hasErrors, Metrics m)
        {
            if (hasErrors) return ("Not ready to fly yet", false);
            if (m.HoverThrottle == null) return ("No errors, but some numbers are unknown", false);
            return ("Ready to fly", true);
        }

        /// <summary>Under the Fly button: why it is off, or what the build will feel like in the air.</summary>
        public static string FlyHint(string blocker, Metrics m) =>
            blocker ?? (m.HoverThrottle.HasValue
                ? $"It will hover near {(m.HoverThrottle.Value * 100).ToString("F0", CultureInfo.InvariantCulture)}% throttle."
                : "");

        public static string Controls(bool overview) => overview
            ? "B  Bench     Click a stand or the bench"
            : "B  Bench     Click a row to see that part";

        /// <summary>Warning when a part hangs below the landing gear, so the drone would land on it.</summary>
        public static string RestingNote(string slot, float liftMm) => slot == null ? null
            : $"! The {InSentence(SlotLabel(slot))} hangs {Mathf.Max(1, Mathf.RoundToInt(liftMm))} mm below the landing gear, so the drone would land on it.";

        // "Gimbal camera" → "gimbal camera"; acronyms such as GNSS, LiDAR or FPV stay as they are.
        static string InSentence(string label)
        {
            int capitals = 0;
            foreach (char c in label) if (char.IsUpper(c)) capitals++;
            return capitals > 1 ? label : char.ToLowerInvariant(label[0]) + label.Substring(1);
        }

        public static string PartName(Part part) => part == null ? "—" : part.Name;

        public static IEnumerable<string> Numbers(Metrics m)
        {
            yield return "Weight  " + Format(m.AllUpWeightG / 1000, "F2", " kg");
            yield return "Thrust ÷ weight  " + Format(m.ThrustToWeight, "F1", "");
            yield return "Hover throttle  " + Format(m.HoverThrottle * 100, "F0", "%");
            yield return "Flight time  " + Format(m.FlightTimeMin, "F0", " min");
            if (m.PayloadPowerW > 0) yield return "Mission power  " + Format(m.PayloadPowerW, "F0", " W");
        }

        /// <summary>USS class for a finding's severity: error, warning or info.</summary>
        public static string SeverityClass(Finding f) => "finding-" + f.Severity;

        public static string FindingText(Finding f) => f.Severity switch
        {
            "error" => "✖  " + f.Message,
            "warning" => "!  " + f.Message,
            _ => "i  " + f.Message,
        };

        static string Format(double? value, string format, string unit) =>
            value.HasValue ? value.Value.ToString(format, CultureInfo.InvariantCulture) + unit : "—";
    }
}
