using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlyZone.Core
{
    /// <summary>
    /// Who the keyboard and mouse belong to: the menu that was opened last, or the game when none is open.
    /// The key press that opens or closes a menu belongs to that menu alone, so for the rest of its frame nobody else acts on it.
    /// </summary>
    public static class Menus
    {
        static readonly List<object> Stack = new List<object>();
        static int changedAt = -1;

        /// <summary>The number of the frame. Tests swap it.</summary>
        internal static Func<int> Frame = () => Time.frameCount;

        public static bool AnyOpen => Stack.Count > 0;
        static bool Settled => changedAt != Frame();

        /// <summary>True while no menu is open: the garage and the flight may act on keys and clicks.</summary>
        public static bool GameHasInput => !AnyOpen && Settled;

        /// <summary>
        /// Record a game key in Update or an input callback, then consume it in LateUpdate, after Esc has
        /// had its turn. A callback that comes too late for that pass must never carry over to another frame.
        /// </summary>
        public struct GamePress
        {
            int? pressedAt;

            public void Record() => pressedAt = Frame();

            public bool Consume()
            {
                bool pressed = pressedAt == Frame();
                pressedAt = null;
                return pressed && GameHasInput;
            }
        }

        /// <summary>
        /// Keep a held menu key out of a continuous game action until release. Track the buttons separately:
        /// opposite directions can cancel to zero while both are still down.
        /// </summary>
        public sealed class HeldButtons
        {
            readonly HashSet<object> ignored = new HashSet<object>();

            public bool Blocked(object button, bool down, bool freshPress)
            {
                if (!down || freshPress) ignored.Remove(button);
                if (down && !GameHasInput) ignored.Add(button);
                return ignored.Contains(button);
            }
        }

        /// <summary>True while this menu is the one on top.</summary>
        public static bool HasInput(object menu) => AnyOpen && Stack[Stack.Count - 1] == menu && Settled;

        /// <summary>Raised when a menu opens.</summary>
        public static event Action Opened;

        /// <summary>Raised when a menu closes.</summary>
        public static event Action Closed;

        public static void Open(object menu)
        {
            if (Stack.Contains(menu)) return;
            Stack.Add(menu);
            changedAt = Frame();
            Opened?.Invoke();
        }

        public static void Close(object menu)
        {
            if (!Stack.Remove(menu)) return;
            changedAt = Frame();
            Closed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            Stack.Clear();
            changedAt = -1;
        }
    }
}
