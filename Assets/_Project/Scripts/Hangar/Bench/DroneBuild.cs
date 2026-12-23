using System;
using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;

namespace FlyZone.Hangar.Bench
{
    /// <summary>
    /// The drone a learner is building: one catalog part per slot. Every change re-runs the rules engine,
    /// so findings and derived numbers always describe the current build. No Unity types: EditMode-testable.
    /// </summary>
    public sealed class DroneBuild
    {
        readonly Catalog catalog;
        readonly Dictionary<string, string> slots = new Dictionary<string, string>();

        public DroneBuild(Catalog catalog, IReadOnlyDictionary<string, string> saved = null)
        {
            this.catalog = catalog;
            // Restore physical supports first. Keep legacy electrical clashes visible to the rules
            // so the learner can decide which of the two installed parts to remove.
            if (saved != null)
                foreach (var slot in AssemblyGuide.Order)
                    if (saved.TryGetValue(slot, out var id) && CanMount(slot) && Find(slot, id) != null)
                        slots[slot] = id;
            Evaluate();
        }

        public IReadOnlyDictionary<string, string> Slots => slots;
        public Finding[] Findings { get; private set; }
        public Metrics Metrics { get; private set; }
        public bool HasErrors => Findings.Any(f => f.Severity == "error");

        // The pattern belongs to this set of propellers, including while the build waits in the garage.
        bool propsOut;
        internal bool PropsOut
        {
            get => propsOut;
            set => propsOut = value && this["propeller"] != null;
        }

        /// <summary>Parts returned to the shelves by the last change, including the old part on a swap.</summary>
        public IReadOnlyList<Part> LastRemoved { get; private set; } = Array.Empty<Part>();

        public string this[string slot] => slots.TryGetValue(slot, out var id) ? id : null;

        public Part Part(string slot) => Find(slot, this[slot]);

        public IEnumerable<Part> Choices(string slot) => catalog.Parts.Where(p => p.Slot == slot);

        /// <summary>
        /// The rules ask for a power board that is not there and could go on: single ESCs share the battery through one, and
        /// some flight controllers get their power from one (beside a 4-in-1 ESC from a small power module).
        /// </summary>
        public bool NeedsPowerBoard => this["powerBoard"] == null && CanMount("powerBoard") &&
            Findings.Any(f => f.Severity == "error" && AsksForPowerBoard(f));

        static bool AsksForPowerBoard(Finding f) => f.RuleId == "power-distribution" || f.RuleId == "flight-controller-power";

        /// <summary>The only thing wrong is that the drone is not finished: every error goes away with a part that is still missing.</summary>
        public bool OnlyMissesParts => HasErrors && Findings.Where(f => f.Severity == "error")
            .All(f => f.RuleId == "missing-slot" || NeedsPowerBoard && AsksForPowerBoard(f));

        /// <summary>How many of this part a drone carries: four motors and propellers, one 4-in-1 ESC or four single ones.</summary>
        public static double? Pieces(Part part) => part.Slot == "esc" ? Motors / part.Channels : part.Slot == "motor" || part.Slot == "propeller" ? Motors : 1;

        /// <summary>
        /// What choosing this part does to the drone as it is now: all its pieces against the ones that are on it, or
        /// against nothing. Null where a value is unknown. Only motors change the thrust.
        /// </summary>
        public (double? massKg, double? thrustN) Effect(string slot, string id)
        {
            Part on = Part(slot), choice = Find(slot, id);
            if (choice == null || choice == on) return (0, 0);
            double? Mass(Part part) => part == null ? 0 : part.MassG * Pieces(part) / 1000;
            double? Thrust(Part part) => part == null ? 0 : part.MaxThrustG * Pieces(part) / 1000 * DroneLoadout.Gravity;
            return (Mass(choice) - Mass(on), slot == "motor" ? Thrust(choice) - Thrust(on) : 0);
        }

        const int Motors = 4;

        public bool CanMount(string slot) => Blocker(slot) == null;
        public bool CanMount(string slot, string id) => Blocker(slot, id) == null;

        /// <summary>
        /// Why a part cannot go on the drone now, in English for Loc.T; null when it can. Propellers wait for the motors, and a
        /// 4-in-1 ESC and a power distribution board never go on together: the ESC shares the battery itself. Taking off a
        /// part that is on is never blocked.
        /// </summary>
        public string Blocker(string slot, string id = null)
        {
            if (id != null && this[slot] == id) return null;
            if (MountedOn(slot) is string support && this[support] == null)
                return this["frame"] == null ? FrameFirst : MotorsFirst;
            if (id == null) return null;
            var part = Find(slot, id);
            if (slot == "esc" && RulesEngine.Clash(part, Part("powerBoard"))) return BoardFirst;
            if (slot == "powerBoard" && RulesEngine.Clash(Part("esc"), part)) return EscFirst;
            return null;
        }

        public const string FrameFirst = "Mount the frame first";
        public const string MotorsFirst = "Mount the motors first";
        public const string BoardFirst = "Take the power distribution board off first: a 4-in-1 ESC shares the battery itself.";
        public const string EscFirst = "Take the 4-in-1 ESC off first: it shares the battery itself, so it needs no distribution board.";

        /// <summary>
        /// Direct support in the current layout. The arms, plates, rails and holders belong to the frame.
        /// The power board sits on the insulated frame plate. Its cables support no other parts.
        /// Only the FPV stack seats the controller on the ESC. Elsewhere it has its own place on the top plate.
        /// </summary>
        public string MountedOn(string slot) => slot switch
        {
            "frame" => null,
            "propeller" => "motor",
            "flightController" when AssemblyGuide.SourceOneFrames.Contains(this["frame"]) && PartScale.IsStackBoard(Part("esc")) => "esc",
            _ => "frame",
        };

        bool DependsOn(string slot, string support)
        {
            for (var parent = MountedOn(slot); parent != null; parent = MountedOn(parent))
                if (parent == support) return true;
            return false;
        }

        /// <summary>Puts a catalog part in its slot, replacing the one there. False if nothing changed.</summary>
        public bool Install(string slot, string id)
        {
            if (this[slot] == id || !CanMount(slot, id) || Find(slot, id) == null) return false;
            Change(slot, id);
            return true;
        }

        public bool Remove(string slot)
        {
            if (this[slot] == null) return false;
            Change(slot, null);
            return true;
        }

        void Change(string slot, string replacement)
        {
            // Follow the old seats before changing any of them, even when the new part would also fit.
            LastRemoved = this[slot] == null ? Array.Empty<Part>() :
                AssemblyGuide.InOrder(slots.Keys.Where(s => s == slot || DependsOn(s, slot))).Select(Part).ToArray();
            foreach (var part in LastRemoved)
            {
                slots.Remove(part.Slot);
                if (part.Slot == "propeller") propsOut = false;
            }
            if (replacement != null) slots[slot] = replacement;
            Evaluate();
        }

        Part Find(string slot, string id) =>
            id == null ? null : catalog.Parts.FirstOrDefault(p => p.Slot == slot && p.Id == id);

        void Evaluate()
        {
            (Findings, Metrics) = RulesEngine.Evaluate(slots, catalog);
        }
    }
}
