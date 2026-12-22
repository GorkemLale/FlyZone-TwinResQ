using FlyZone.Core;
using FlyZone.Hangar.Cameras;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.Hangar.Bench
{
    /// <summary>
    /// Keyboard alternative to the buttons: digit N toggles choice N of the shown part, Delete removes it,
    /// F flies the finished drone, N chooses the mission. Z, X and C change the colour of the frame, the propellers and the front lights
    /// (with Shift the other way round).
    /// </summary>
    public sealed class BenchInput : MonoBehaviour
    {
        [SerializeField] HangarCameraController controller;
        [SerializeField] AssemblyBench bench;

        /// <summary>One key per <see cref="LookPart"/>, in its order.</summary>
        public static readonly Key[] ColourKeys = { Key.Z, Key.X, Key.C };

        static readonly Key[] Digits =
            { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        static readonly Key[] Numpad =
            { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };

        public void Configure(HangarCameraController cameras, AssemblyBench target)
        {
            controller = cameras;
            bench = target;
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys == null || !Menus.GameHasInput) return;
            if (keys.lKey.wasPressedThisFrame) FlyZone.Core.Text.Loc.ToggleAndSave();
            if (keys.fKey.wasPressedThisFrame)
            {
                bench.Fly();
                return;
            }
            if (keys.nKey.wasPressedThisFrame) GameSettings.NextMission();
            for (int i = 0; i < ColourKeys.Length; i++)
                if (keys[ColourKeys[i]].wasPressedThisFrame) DroneLook.Cycle(DroneLook.Parts[i], keys.shiftKey.isPressed ? -1 : 1);
            var part = controller.CurrentPart;
            if (part == null) return;
            if (keys.deleteKey.wasPressedThisFrame)
            {
                bench.Remove(part.data.slot);
                return;
            }
            for (int i = 0; i < Digits.Length; i++)
                if (keys[Digits[i]].wasPressedThisFrame || keys[Numpad[i]].wasPressedThisFrame)
                {
                    if (part.data.choices != null && i < part.data.choices.Length) Choose(controller, bench, part.data.slot, part.data.choices[i].id);
                    return;
                }
        }

        /// <summary>
        /// What a number key and a choice in the info card do: take the part from the shelf to the bench, as a click on the part
        /// itself does, or take it off the drone when it is on it.
        /// </summary>
        public static void Choose(HangarCameraController controller, AssemblyBench bench, string slot, string id)
        {
            if (!bench.Build.CanMount(slot, id)) return;
            if (controller && controller.Busy != null && controller.Busy()) return;
            if (!controller || !controller.Pick(id)) bench.Toggle(slot, id);
        }

        /// <summary>Toggles the choice at index on the bench. False when there is no such choice.</summary>
        internal static bool Choose(AssemblyBench bench, Parts.PartDefinitionData part, int index)
        {
            if (part.choices == null || index < 0 || index >= part.choices.Length) return false;
            return bench.Toggle(part.slot, part.choices[index].id);
        }
    }
}
