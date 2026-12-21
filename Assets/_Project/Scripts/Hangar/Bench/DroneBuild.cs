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

        /// <summary>Parts returned to the shelves by the last change, including the old part on a swap.</summary>
        public IReadOnlyList<Part> LastRemoved { get; private set; } = Array.Empty<Part>();

        public string this[string slot] => slots.TryGetValue(slot, out var id) ? id : null;

        public Part Part(string slot) => Find(slot, this[slot]);

        public IEnumerable<Part> Choices(string slot) => catalog.Parts.Where(p => p.Slot == slot);

        /// <summary>
        /// Direct support in the current layout. The arms, plates, rails and holders belong to the frame.
        /// Only the FPV stack seats the controller on the ESC. Elsewhere it has its own place on the top plate.
        /// </summary>
        public string MountedOn(string slot) => slot switch
        {
            "frame" => null,
            "propeller" => "motor",
            "flightController" when AssemblyGuide.SourceOneFrames.Contains(this["frame"]) && PartScale.IsStackBoard(Part("esc")) => "esc",
            _ => "frame",
        };

        public bool CanMount(string slot)
        {
            string support = MountedOn(slot);
            return support == null || this[support] != null;
        }

        bool DependsOn(string slot, string support)
        {
            for (var parent = MountedOn(slot); parent != null; parent = MountedOn(parent))
                if (parent == support) return true;
            return false;
        }

        /// <summary>Puts a catalog part in its slot, replacing the one there. False if nothing changed.</summary>
        public bool Install(string slot, string id)
        {
            if (!CanMount(slot) || Find(slot, id) == null || this[slot] == id) return false;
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
            foreach (var part in LastRemoved) slots.Remove(part.Slot);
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
