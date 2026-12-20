using System;
using FlyZone.Hangar.Parts;
using UnityEngine;

namespace FlyZone.Hangar.Stands
{
    /// <summary>The place behind the bench where the parts of one slot lie or hang, with a light over it.</summary>
    public sealed class PartStand : MonoBehaviour
    {
        [SerializeField] PartDefinition definition;
        [SerializeField, Tooltip("The strip that lights up under the pointer.")] Renderer rim;
        [SerializeField] Material normal, highlight;
        [SerializeField] ShelfPart[] parts = Array.Empty<ShelfPart>();

        public PartDefinition Definition => definition;
        public ShelfPart[] Parts => parts;
        public bool Selected { get; private set; }

        public void Configure(PartDefinition part, Renderer strip, Material hover, params ShelfPart[] onTheShelf)
        {
            definition = part;
            rim = strip;
            normal = strip.sharedMaterial;
            highlight = hover;
            parts = onTheShelf;
        }

        internal void SetHovered(bool value) => rim.sharedMaterial = value ? highlight : normal;
        internal void SetSelected(bool value) => Selected = value;
    }
}
