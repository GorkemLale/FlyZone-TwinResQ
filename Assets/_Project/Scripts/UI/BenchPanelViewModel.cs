using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;

namespace FlyZone.UI.Hangar
{
    // Text for the bench panel, in the player's language (Loc): English wording passes through Loc.T/F.
    public static class BenchPanelViewModel
    {
        /// <summary>The parts in the order a drone is built.</summary>
        public static readonly string[] Slots = AssemblyGuide.Order;

        public static string SlotLabel(string slot) => Loc.T(EnglishSlotLabel(slot));

        /// <summary>Name the old model on a swap so it is clear which part is back on the shelf.</summary>
        public static string ReturnedParts(DroneBuild build)
        {
            if (build.LastRemoved.Count == 0) return null;
            var labels = build.LastRemoved.Select(part => build[part.Slot] == null
                ? SlotLabel(part.Slot)
                : $"{SlotLabel(part.Slot)} ({Loc.Isolate(part.Name)})");
            string names = string.Join(Loc.RightToLeft ? "، " : ", ", labels);
            return Loc.F("Back on the shelves\n{0}", names);
        }

        static string EnglishSlotLabel(string slot) => slot switch
        {
            "frame" => "Frame",
            "motor" => "Motors ×4",
            "esc" => "ESCs",
            "propeller" => "Propellers ×4",
            "battery" => "Battery",
            "flightController" => "Flight controller",
            "powerBoard" => "Power board",
            "camera" => "FPV camera",
            "receiver" => "Receiver",
            "companionComputer" => "Companion computer",
            "gnss" => "GNSS",
            "gimbalCamera" => "Gimbal camera",
            "lidar" => "LiDAR",
            _ => slot,
        };

        /// <summary>Headline: errors block flight; without errors, unknown numbers are said plainly.</summary>
        /// <param name="estimated">It can fly, with estimates in place of the unknown numbers.</param>
        public static (string text, bool ready) Status(bool hasErrors, Metrics m, bool estimated = false)
        {
            if (hasErrors) return (Loc.T("Not ready to fly yet"), false);
            if (estimated) return (Loc.T("Ready to fly, with estimates"), true);
            if (m.HoverThrottle == null) return (Loc.T("No errors, but some numbers are unknown"), false);
            return (Loc.T("Ready to fly"), true);
        }

        /// <summary>Under the Fly button: why it is off, or what the build will feel like in the air.</summary>
        public static string FlyHint(string blocker, Metrics m) =>
            blocker != null ? Loc.T(blocker) : m.HoverThrottle.HasValue
                ? Loc.F("It will hover near {0:F0}% throttle.", m.HoverThrottle.Value * 100)
                : "";

        /// <summary>Which values were estimated, for which parts, and the numbers used. Null when there are none.</summary>
        public static string EstimateNote(Estimate[] estimates)
        {
            if (estimates.Length == 0) return null;
            string names = string.Join(", ", System.Array.ConvertAll(estimates,
                e => e.Thrust ? Loc.F("{0} (thrust ≈ {1:F0} gf)", e.Part.Name, e.Grams) : Loc.F("{0} (weight ≈ {1:F0} g)", e.Part.Name, e.Grams)));
            return Loc.F("No source gives these values, so the game estimates them from similar parts: {0}.", names);
        }

        public static string Controls(bool overview, bool atBench = false) => Loc.Keys(overview
            ? "B  Bench     Click a shelf or the bench"
            : atBench
                ? "Right-drag  Orbit     Wheel / + −  Zoom     Home  Reset\nClick a row to see that part"
                : "B  Bench     Click a row to see that part") + "     " + Loc.SwitchHint;

        public static string ColourHint => Loc.T("The rear lights are always red, so you can see which way your drone looks.");

        /// <summary>"Frame (Z): Red": what is coloured, its key and the colour's name, so the choice never hangs on colour alone.</summary>
        public static string ColourLabel(LookPart part) => Loc.F("{0} ({1}): {2}",
            Loc.T(part == LookPart.Frame ? "Frame" : part == LookPart.Propellers ? "Propellers" : "Front lights"),
            BenchInput.ColourKeys[(int)part].ToString(), Loc.T(DroneLook.Chosen(part).Name));

        public static string MissionName(MissionChoice mission) => Loc.T(mission == MissionChoice.SearchRescue ? "Search and rescue" : "Training flight");

        public static string MissionButton(MissionChoice mission) => Loc.F("Mission: {0}   (N)", MissionName(mission));

        /// <summary>For a search: what the build's camera means for it. Null when there is nothing to say.</summary>
        public static string MissionHint(MissionChoice mission, bool gimbal, bool companion)
        {
            if (mission != MissionChoice.SearchRescue) return null;
            if (!gimbal) return Loc.T("Tip: a gimbal camera can look down and recognises people from further away.");
            return companion ? null : Loc.T("Tip: a companion computer points out possible people in the camera picture.");
        }

        public static string FlyButton => Loc.T("Fly this drone   (F)");

        /// <summary>Warning when a part hangs below the landing gear, so the drone would land on it.</summary>
        public static string RestingNote(string slot, float liftMm) => slot == null ? null
            : Loc.F("! The {0} hangs {1} mm below the landing gear, so the drone would land on it.",
                Loc.IsEnglish ? InSentence(SlotLabel(slot)) : SlotLabel(slot), Mathf.Max(1, Mathf.RoundToInt(liftMm)));

        // "Gimbal camera" → "gimbal camera"; acronyms such as GNSS, LiDAR or FPV stay as they are.
        static string InSentence(string label)
        {
            int capitals = 0;
            foreach (char c in label) if (char.IsUpper(c)) capitals++;
            return capitals > 1 ? label : char.ToLowerInvariant(label[0]) + label.Substring(1);
        }

        public static string PartName(Part part) => part == null ? "—" : part.Name;

        /// <param name="estimate">What the drone would fly with: fills in the unknown numbers, marked with ≈.</param>
        public static IEnumerable<string> Numbers(Metrics m, DroneLoadout estimate = null)
        {
            yield return Loc.T("Weight") + "  " + Format(m.AllUpWeightG / 1000, "{0:F2} kg", estimate?.TotalMassKg);
            yield return Loc.T("Thrust ÷ weight") + "  " + Format(m.ThrustToWeight, "{0:F1}", 1 / estimate?.HoverThrottle);
            yield return Loc.T("Hover throttle") + "  " + Format(m.HoverThrottle * 100, "{0:F0}%", estimate?.HoverThrottle * 100);
            yield return Loc.T("Flight time") + "  " + Format(m.FlightTimeMin, "{0:F0} min");
            if (m.PayloadPowerW > 0) yield return Loc.T("Mission power") + "  " + Format(m.PayloadPowerW, "{0:F0} W");
        }

        /// <summary>USS class for a finding's severity: error, warning or info.</summary>
        public static string SeverityClass(Finding f) => "finding-" + f.Severity;

        public static string FindingText(Finding f) => f.Severity switch
        {
            "error" => "×  " + Message(f), // the game's font has no ✖: the built game showed a blank
            "warning" => "!  " + Message(f),
            _ => "i  " + Message(f),
        };

        /// <summary>The finding in the player's language, its numbers formatted for that language.</summary>
        public static string Message(Finding f) => f.Template == null ? f.Message : Loc.F(f.Template, f.Args ?? new object[0]);

        // A number with its unit in a translatable format ("{0:F0}%" is "%{0:F0}" in Turkish); "—" when unknown.
        static string Format(double? value, string format, double? estimate = null) =>
            value.HasValue ? Loc.F(format, value.Value) : estimate.HasValue ? "≈ " + Loc.F(format, estimate.Value) : "—";
    }
}
