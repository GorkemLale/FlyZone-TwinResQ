using System.Collections.Generic;
using System.Linq;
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
                foreach (var pair in saved)
                    if (Find(pair.Key, pair.Value) != null) slots[pair.Key] = pair.Value;
            Evaluate();
        }

        public IReadOnlyDictionary<string, string> Slots => slots;
        public Finding[] Findings { get; private set; }
        public Metrics Metrics { get; private set; }
        public bool HasErrors => Findings.Any(f => f.Severity == "error");

        public string this[string slot] => slots.TryGetValue(slot, out var id) ? id : null;

        public Part Part(string slot) => Find(slot, this[slot]);

        public IEnumerable<Part> Choices(string slot) => catalog.Parts.Where(p => p.Slot == slot);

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
            if (slot == "propeller" && this["motor"] == null) return MotorsFirst;
            var part = Find(slot, id);
            if (slot == "esc" && RulesEngine.Clash(part, Part("powerBoard"))) return BoardFirst;
            if (slot == "powerBoard" && RulesEngine.Clash(Part("esc"), part)) return EscFirst;
            return null;
        }

        public const string MotorsFirst = "Mount the motors first";
        public const string BoardFirst = "Take the power distribution board off first: a 4-in-1 ESC shares the battery itself.";
        public const string EscFirst = "Take the 4-in-1 ESC off first: it shares the battery itself, so it needs no distribution board.";

        /// <summary>Puts a catalog part in its slot, replacing the one there. False if nothing changed.</summary>
        public bool Install(string slot, string id)
        {
            if (!CanMount(slot, id) || Find(slot, id) == null || this[slot] == id) return false;
            slots[slot] = id;
            Evaluate();
            return true;
        }

        public bool Remove(string slot)
        {
            if (!slots.Remove(slot)) return false;
            Evaluate();
            return true;
        }

        Part Find(string slot, string id) =>
            id == null ? null : catalog.Parts.FirstOrDefault(p => p.Slot == slot && p.Id == id);

        void Evaluate()
        {
            if (!CanMount("propeller")) slots.Remove("propeller");
            (Findings, Metrics) = RulesEngine.Evaluate(slots, catalog);
        }
    }
}
