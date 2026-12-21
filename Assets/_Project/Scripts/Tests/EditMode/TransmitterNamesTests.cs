using System.Linq;
using System.Reflection;
using FlyZone.Core;
using FlyZone.Drone.Input;
using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;

namespace FlyZone.Tests.EditMode
{
    // An RC transmitter (RadioMaster TX12, EdgeTX) in USB joystick mode sends CH1-CH8 as X, Y, Z, Rx, Ry, Rz and two sliders.
    // Unity names those controls after the platform's driver: HID on Windows and macOS ("rx", "button2"), SDL on Linux
    // ("RotateX", "Thumb"). The yaw and two buttons were bound by the HID names only, so on Linux they read nothing.
    // A transmitter whose USB descriptor says "Game Pad" (the TX12 does) reaches Linux as a gamepad: see the last tests.
    public sealed class TransmitterNamesTests
    {
        // Controls as Unity's HID layout builder names them (Windows, macOS).
        const string Hid = @"{ ""name"": ""FlyZoneTestHidTransmitter"", ""extend"": ""Joystick"", ""controls"": [
            { ""name"": ""z"", ""layout"": ""Axis"" }, { ""name"": ""rx"", ""layout"": ""Axis"" },
            { ""name"": ""ry"", ""layout"": ""Axis"" }, { ""name"": ""rz"", ""layout"": ""Axis"" },
            { ""name"": ""button2"", ""layout"": ""Button"" }, { ""name"": ""button3"", ""layout"": ""Button"" } ] }";

        // Controls as Unity's SDL layout builder names them (Linux): the enum names of SDLAxisUsage and SDLButtonUsage.
        const string Sdl = @"{ ""name"": ""FlyZoneTestSdlTransmitter"", ""extend"": ""Joystick"", ""controls"": [
            { ""name"": ""Z"", ""layout"": ""Axis"" }, { ""name"": ""RotateX"", ""layout"": ""Axis"" },
            { ""name"": ""RotateY"", ""layout"": ""Axis"" }, { ""name"": ""RotateZ"", ""layout"": ""Axis"" },
            { ""name"": ""Thumb"", ""layout"": ""Button"" }, { ""name"": ""Thumb2"", ""layout"": ""Button"" } ] }";

        static InputActionAsset BuiltActions() => (InputActionAsset)typeof(InputActionsBuilder)
            .GetMethod("CreateAssetInMemory", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] { "FlyZone" });

        [TestCase(Hid, "FlyZoneTestHidTransmitter", "z", "rx", "button2", "button3")]
        [TestCase(Sdl, "FlyZoneTestSdlTransmitter", "z", "rotatex", "thumb", "thumb2")]
        public void EveryFlightControlFindsItsChannelOnATransmitter(string json, string layout, string throttle, string yaw, string camera, string reset)
        {
            var expected = new (ControllerControl control, string path)[]
            {
                (ControllerControl.Throttle, throttle), (ControllerControl.Yaw, yaw), (ControllerControl.Pitch, "stick/y"),
                (ControllerControl.Roll, "stick/x"), (ControllerControl.Arm, "trigger"), (ControllerControl.CameraToggle, camera),
                (ControllerControl.Reset, reset),
            };
            InputSystem.RegisterLayout(json);
            var device = InputSystem.AddDevice(layout);
            var actions = BuiltActions();
            try
            {
                var flight = actions.FindActionMap(FlightInput.ActionMapName, throwIfNotFound: true);
                foreach (var (control, path) in expected)
                {
                    string Found(string bound) => InputControlPath.TryFindControl(device, bound)?.path.Substring(device.path.Length + 1).ToLowerInvariant();

                    // The game's own actions.
                    var action = flight.FindAction(ControllerSettings.ActionName(control), throwIfNotFound: true);
                    var hits = action.bindings.Where(b => b.groups == InputActionsBuilder.JoystickSchemeName)
                        .Select(b => Found(b.effectivePath)).Where(p => p != null).Distinct().ToArray();
                    CollectionAssert.AreEqual(new[] { path }, hits, $"{control} on {layout}");

                    // The settings page's live preview binds the same built-in paths.
                    var preview = ControllerSettings.DefaultPaths(control, ControllerScheme.Joystick).Select(Found).Where(p => p != null).Distinct();
                    CollectionAssert.AreEqual(new[] { path }, preview, $"{control} preview on {layout}");
                }
            }
            finally
            {
                Object.DestroyImmediate(actions);
                InputSystem.RemoveDevice(device);
                InputSystem.RemoveLayout(layout);
            }
        }

        // On Linux, SDL takes the TX12 for a gamepad (its USB descriptor says "Game Pad") and Unity makes it a Gamepad:
        // through the gamepad bindings the roll stick yawed, the yaw stick rolled, the pitch stick worked the throttle and
        // the throttle stick (the left trigger) did nothing. The game makes it a joystick again.
        [Test]
        public void ATransmitterThatLinuxTakesForAGamepadReadsItsChannelsLikeAJoystick()
        {
            TransmitterLayouts.Register();
            var radio = InputSystem.AddDevice(new InputDeviceDescription
                { interfaceName = "SDL", deviceClass = "Gamepad", product = "OpenTX Radiomaster TX12 Joystick" });
            var pad = InputSystem.AddDevice(new InputDeviceDescription
                { interfaceName = "SDL", deviceClass = "Gamepad", product = "Xbox Wireless Controller" });
            var actions = BuiltActions();
            try
            {
                Assert.IsInstanceOf<Joystick>(radio, "the transmitter");
                Assert.IsInstanceOf<Gamepad>(pad, "a gamepad stays a gamepad");
                // CH1-CH4 as SDL hands them over: roll right, pitch back, throttle at three quarters, yaw right.
                InputState.Change(radio, new GamepadState { leftStick = new Vector2(.3f, -.4f), rightStick = new Vector2(.6f, 0), leftTrigger = .75f });
                var flight = actions.FindActionMap(FlightInput.ActionMapName, throwIfNotFound: true);
                float Read(ControllerControl control)
                {
                    var action = flight.FindAction(ControllerSettings.ActionName(control), throwIfNotFound: true);
                    var found = action.bindings.Where(b => b.groups == InputActionsBuilder.JoystickSchemeName)
                        .Select(b => InputControlPath.TryFindControl(radio, b.effectivePath)).Where(c => c != null).Distinct().ToArray();
                    Assert.AreEqual(1, found.Length, $"{control} reads one channel");
                    // The settings page's live preview finds the same channel.
                    Assert.IsTrue(ControllerSettings.DefaultPaths(control, ControllerScheme.Joystick)
                        .Any(p => InputControlPath.TryFindControl(radio, p) == found[0]), $"{control} preview");
                    return ((AxisControl)found[0]).ReadUnprocessedValue();
                }
                Assert.AreEqual(.3f, Read(ControllerControl.Roll), 1e-4f, "CH1 rolls");
                Assert.AreEqual(-.4f, Read(ControllerControl.Pitch), 1e-4f, "CH2 pitches");
                Assert.AreEqual(.5f, Read(ControllerControl.Throttle), 1e-4f, "CH3 is the throttle, from -1 to 1 as on Windows");
                Assert.AreEqual(.6f, Read(ControllerControl.Yaw), 1e-4f, "CH4 yaws");
            }
            finally
            {
                Object.DestroyImmediate(actions);
                InputSystem.RemoveDevice(radio);
                InputSystem.RemoveDevice(pad);
                InputSystem.RemoveLayout(TransmitterLayouts.SdlTransmitter);
            }
        }

        [Test]
        public void TheRudderIsTheFourthChannel()
        {
            // AETR: CH1 aileron (roll, X), CH2 elevator (pitch, Y), CH3 throttle (Z), CH4 rudder (yaw, Rx).
            Assert.AreEqual("<Joystick>/rx", ControllerSettings.DefaultPath(ControllerControl.Yaw, ControllerScheme.Joystick));
            Assert.AreEqual("<Joystick>/rotateX", ControllerSettings.LinuxPath(ControllerControl.Yaw, ControllerScheme.Joystick));
            Assert.IsNull(ControllerSettings.LinuxPath(ControllerControl.Throttle, ControllerScheme.Joystick), "z is z on both");
            Assert.IsNull(ControllerSettings.LinuxPath(ControllerControl.Yaw, ControllerScheme.Gamepad), "gamepads have one name");
        }
    }
}
