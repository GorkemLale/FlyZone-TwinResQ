using System.Collections.Generic;
using FlyZone.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace FlyZone.Tests.EditMode
{
    public sealed class PointerWakeTests
    {
        // Play-test of 2026-12-24: back from a flight, the green "Fly this drone" button did nothing until the mouse had moved.
        // The menus listen to the mouse's place the way this monitor does (input actions themselves are silent in edit mode).
        [Test]
        public void WhoStartsToListenHearsWhereAStillMouseIs()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            var heard = new List<Vector2>();
            IInputStateChangeMonitor listener = null;
            try
            {
                var there = new Vector2(282f, 772f);
                InputState.Change(mouse.position, there);
                listener = InputState.AddChangeMonitor(mouse.position, (control, time, e, index) => heard.Add(mouse.position.ReadValue()));
                Assert.IsEmpty(heard, "a mouse that lies still says nothing by itself");
                PointerWake.Nudge(mouse, .25f);
                PointerWake.Nudge(mouse, -.25f);
                Assert.AreEqual(2, heard.Count);
                Assert.AreEqual(there, heard[1], "and it ends exactly where it was");
            }
            finally
            {
                if (listener != null) InputState.RemoveChangeMonitor(mouse.position, listener);
                InputSystem.RemoveDevice(mouse);
            }
        }
    }
}
