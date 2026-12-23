using System;
using FlyZone.Hangar.Parts;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.Hangar.Stands
{
    public interface IRaycastSource
    {
        /// <summary>The shelf under the pointer, and the part on it if the pointer is on one.</summary>
        (PartStand stand, ShelfPart part) Hit(Ray ray);
    }

    [RequireComponent(typeof(Camera))]
    public sealed class StandSelection : MonoBehaviour
    {
        sealed class PhysicsSource : IRaycastSource
        {
            public (PartStand, ShelfPart) Hit(Ray ray) => Physics.Raycast(ray, out var hit)
                ? (hit.collider.GetComponentInParent<PartStand>(), hit.collider.GetComponentInParent<ShelfPart>()) : default;
        }

        public event Action<PartDefinition> StandSelected;
        /// <summary>The pointer pressed on the assembly bench (any collider under an AssemblyBench).</summary>
        public event Action BenchClicked;

        /// <summary>A part was clicked on the shelf the learner stands at.</summary>
        public event Action<ShelfPart> PartPicked;

        internal Func<bool> CanSelect { get; set; }
        /// <summary>True where a panel covers the scene (screen position): the pointer then belongs to the panel.</summary>
        public Func<Vector2, bool> Covered { get; set; }

        readonly IRaycastSource source = new PhysicsSource();
        Camera overview;
        PartStand hovered, selected;
        ShelfPart held, asked;

        /// <summary>The part that is looked at changed, by the pointer or from the info card; null for none.</summary>
        public event Action<ShelfPart> HeldChanged;

        /// <summary>The part that is looked at now.</summary>
        public ShelfPart Held => held;

        /// <summary>Looks at a part on behalf of a panel; null gives the choice back to the pointer.</summary>
        public void Ask(ShelfPart part)
        {
            asked = part;
            Hold(part);
        }

        void Awake() => overview = GetComponent<Camera>();

        void Update()
        {
            var pointer = Pointer.current;
            Vector2 at = pointer == null ? default : pointer.position.ReadValue();
            if (pointer == null || Covered != null && Covered(at))
            {
                Hover(null);
                Hold(asked);
                return;
            }

            var ray = overview.ScreenPointToRay(at);
            bool pressed = pointer.press.wasPressedThisFrame;
            Process(source, ray, pressed);
            if (pressed && !hovered && (CanSelect == null || CanSelect())
                && Physics.Raycast(ray, out var hit) && hit.collider.GetComponentInParent<Bench.AssemblyBench>())
                BenchClicked?.Invoke();
        }

        internal void Process(IRaycastSource rays, Ray ray, bool pressed)
        {
            var (stand, part) = rays.Hit(ray);
            bool can = CanSelect == null || CanSelect();
            Hover(stand);
            // From afar a click means the shelf; only at the shelf does it mean the part.
            Hold(asked ? asked : can && stand && stand == selected ? part : null);
            if (!pressed || !can || !hovered) return;
            // A click takes the part it lands on, also while a panel holds up another one (that one goes back).
            if (part && stand == selected) PartPicked?.Invoke(part);
            else Select(hovered);
        }

        internal void Select(PartStand next)
        {
            if (selected && selected != next)
            {
                asked = null;
                selected.SetSelected(false);
            }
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

        void Hold(ShelfPart next)
        {
            if (next == held) return;
            if (held) held.SetHeld(false);
            held = next;
            if (held) held.SetHeld(true);
            HeldChanged?.Invoke(held);
        }

        void OnDisable()
        {
            asked = null;
            Hover(null);
            Hold(null);
            Select(null);
        }
    }
}
