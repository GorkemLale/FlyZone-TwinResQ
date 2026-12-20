using System;
using System.Linq;
using FlyZone.Hangar.Bench;
using UnityEngine;

namespace FlyZone.Hangar.Stands
{
    /// <summary>All the shelves behind the bench: a part that is on the drone is missing from them.</summary>
    public sealed class PartsWall : MonoBehaviour
    {
        [SerializeField] AssemblyBench bench;
        [SerializeField] ShelfPart[] parts = Array.Empty<ShelfPart>();

        public ShelfPart[] Parts => parts;

        public void Configure(AssemblyBench target, ShelfPart[] all) => (bench, parts) = (target, all);

        public ShelfPart Find(string slot, string id) => parts.FirstOrDefault(p => p.Slot == slot && p.Id == id);

        void OnEnable()
        {
            bench.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => bench.Changed -= Refresh;

        internal void Refresh()
        {
            foreach (var part in parts)
            {
                bool taken = bench.Build[part.Slot] == part.Id;
                if (part.Taken != taken) part.SetTaken(taken);
            }
        }
    }
}
