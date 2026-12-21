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

        public bool CanMount(string slot) => slot != "propeller" || this["motor"] != null;

        /// <summary>Puts a catalog part in its slot, replacing the one there. False if nothing changed.</summary>
        public bool Install(string slot, string id)
        {
            if (!CanMount(slot) || Find(slot, id) == null || this[slot] == id) return false;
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
