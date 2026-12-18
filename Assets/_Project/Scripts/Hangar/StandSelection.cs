using System;
using FlyZone.Hangar.Parts;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.Hangar.Stands
{
    public interface IRaycastSource
    {
        PartStand Hit(Ray ray);
    }

    [RequireComponent(typeof(Camera))]
    public sealed class StandSelection : MonoBehaviour
    {
        sealed class PhysicsSource : IRaycastSource
        {
            public PartStand Hit(Ray ray) => Physics.Raycast(ray, out var hit)
                ? hit.collider.GetComponentInParent<PartStand>() : null;
        }

        public event Action<PartDefinition> StandSelected;

        readonly IRaycastSource source = new PhysicsSource();
        Camera overview;
        PartStand hovered, selected;

        void Awake() => overview = GetComponent<Camera>();

        void Update()
        {
            var pointer = Pointer.current;
            if (pointer == null)
            {
                Hover(null);
                return;
            }

            Process(source, overview.ScreenPointToRay(pointer.position.ReadValue()),
                pointer.press.wasPressedThisFrame);
        }

        internal void Process(IRaycastSource rays, Ray ray, bool pressed)
        {
            Hover(rays.Hit(ray));
            if (!pressed || !hovered) return;

            if (selected && selected != hovered) selected.SetSelected(false);
            selected = hovered;
            selected.SetSelected(true);
            StandSelected?.Invoke(selected.Definition);
        }

        void Hover(PartStand next)
        {
            if (next == hovered) return;
            if (hovered) hovered.SetHovered(false);
            hovered = next;
            if (hovered) hovered.SetHovered(true);
        }

        void OnDisable()
        {
            Hover(null);
            if (selected) selected.SetSelected(false);
            selected = null;
        }
    }
}
