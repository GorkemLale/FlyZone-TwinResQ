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
        /// <summary>The pointer pressed on the assembly bench (any collider under an AssemblyBench).</summary>
        public event Action BenchClicked;

        internal Func<bool> CanSelect { get; set; }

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

            var ray = overview.ScreenPointToRay(pointer.position.ReadValue());
            bool pressed = pointer.press.wasPressedThisFrame;
            Process(source, ray, pressed);
            if (pressed && !hovered && (CanSelect == null || CanSelect())
                && Physics.Raycast(ray, out var hit) && hit.collider.GetComponentInParent<Bench.AssemblyBench>())
                BenchClicked?.Invoke();
        }

        internal void Process(IRaycastSource rays, Ray ray, bool pressed)
        {
            Hover(rays.Hit(ray));
            if (pressed && hovered && (CanSelect == null || CanSelect())) Select(hovered);
        }

        internal void Select(PartStand next)
        {
            if (selected && selected != next) selected.SetSelected(false);
            selected = next;
            if (!selected) return;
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
            Select(null);
        }
    }
}
