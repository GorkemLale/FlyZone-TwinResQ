using FlyZone.Hangar.Parts;
using UnityEngine;

namespace FlyZone.Hangar.Stands
{
    public sealed class PartStand : MonoBehaviour
    {
        [SerializeField] PartDefinition definition;
        [SerializeField] Turntable turntable;
        [SerializeField] Renderer rim;
        [SerializeField] Material normal, highlight;

        public PartDefinition Definition => definition;

        public void Configure(PartDefinition part, Turntable table, Renderer ring, Material hover)
        {
            definition = part;
            turntable = table;
            rim = ring;
            normal = ring.sharedMaterial;
            highlight = hover;
            SetSelected(false);
        }

        internal void SetHovered(bool value) => rim.sharedMaterial = value ? highlight : normal;
        internal void SetSelected(bool value) => turntable.enabled = value;
    }
}
