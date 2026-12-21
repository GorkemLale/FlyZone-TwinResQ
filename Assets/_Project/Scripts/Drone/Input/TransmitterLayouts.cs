using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;

namespace FlyZone.Drone.Input
{
    /// <summary>
    /// An EdgeTX/OpenTX transmitter in USB joystick mode calls itself a "Game Pad" in its USB descriptor. On Linux, SDL
    /// therefore maps it like a gamepad and Unity makes it a <see cref="Gamepad"/>: CH1 (roll) on the left stick's X,
    /// CH2 (pitch) on its Y, CH3 (throttle) on the left trigger, CH4 (yaw) on the right stick's X, CH5 on the right
    /// stick's Y and CH6 on the right trigger. Through the gamepad bindings the roll stick then yaws, the yaw stick rolls,
    /// the pitch stick works the throttle and the throttle stick does nothing.
    /// This layout makes such a transmitter a joystick again, with the names Unity gives the same channels on Windows
    /// (x, y, z, rx, ry, rz), so the joystick bindings read every channel where they read it there. Gamepads keep the
    /// gamepad layout: only the product names of transmitters match.
    /// </summary>
    public static class TransmitterLayouts
    {
        public const string SdlTransmitter = "FlyZoneSdlTransmitter";

        /// <summary>The USB product names transmitters give themselves, such as "OpenTX Radiomaster TX12 Joystick".</summary>
        public const string ProductPattern = "(opentx|edgetx|radiomaster|jumper|frsky|betafpv)";

        // The state SDL's gamepads arrive in (GamepadState, "GPAD"): buttons at 0, the left stick at 4, the right stick at
        // 12, the left trigger at 20, the right trigger at 24. A trigger runs from 0 to 1; a channel from -1 to 1 as on Windows.
        // The buttons are the transmitter's USB buttons 1, 2, 4, 5, 7, 8, 11, 12, 14 and 15, the ones SDL's mapping keeps.
        internal const string Json = @"{
            ""name"": """ + SdlTransmitter + @""",
            ""extend"": ""Joystick"",
            ""format"": ""GPAD"",
            ""displayName"": ""Transmitter"",
            ""controls"": [
                { ""name"": ""trigger"", ""bit"": 6 },
                { ""name"": ""z"", ""displayName"": ""Z"", ""layout"": ""Axis"", ""offset"": 20, ""format"": ""FLT"",
                  ""parameters"": ""normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5"" },
                { ""name"": ""rx"", ""displayName"": ""Rx"", ""layout"": ""Axis"", ""offset"": 12, ""format"": ""FLT"" },
                { ""name"": ""ry"", ""displayName"": ""Ry"", ""layout"": ""Axis"", ""offset"": 16, ""format"": ""FLT"" },
                { ""name"": ""rz"", ""displayName"": ""Rz"", ""layout"": ""Axis"", ""offset"": 24, ""format"": ""FLT"",
                  ""parameters"": ""normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5"" },
                { ""name"": ""button2"", ""displayName"": ""Button 2"", ""layout"": ""Button"", ""offset"": 0, ""bit"": 5, ""format"": ""BIT"", ""aliases"": [ ""thumb"" ] },
                { ""name"": ""button4"", ""displayName"": ""Button 4"", ""layout"": ""Button"", ""offset"": 0, ""bit"": 7, ""format"": ""BIT"" },
                { ""name"": ""button5"", ""displayName"": ""Button 5"", ""layout"": ""Button"", ""offset"": 0, ""bit"": 4, ""format"": ""BIT"" },
                { ""name"": ""button7"", ""displayName"": ""Button 7"", ""layout"": ""Button"", ""offset"": 0, ""bit"": 10, ""format"": ""BIT"" },
                { ""name"": ""button8"", ""displayName"": ""Button 8"", ""layout"": ""Button"", ""offset"": 0, ""bit"": 11, ""format"": ""BIT"" },
                { ""name"": ""button11"", ""displayName"": ""Button 11"", ""layout"": ""Button"", ""offset"": 0, ""bit"": 13, ""format"": ""BIT"" },
                { ""name"": ""button12"", ""displayName"": ""Button 12"", ""layout"": ""Button"", ""offset"": 0, ""bit"": 12, ""format"": ""BIT"" },
                { ""name"": ""button14"", ""displayName"": ""Button 14"", ""layout"": ""Button"", ""offset"": 0, ""bit"": 8, ""format"": ""BIT"" },
                { ""name"": ""button15"", ""displayName"": ""Button 15"", ""layout"": ""Button"", ""offset"": 0, ""bit"": 9, ""format"": ""BIT"" }
            ]
        }";

        /// <summary>
        /// Registers the layout. A transmitter that is already connected becomes a joystick at once.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Register() => InputSystem.RegisterLayout(Json, SdlTransmitter,
            new InputDeviceMatcher().WithInterface("SDL").WithProduct(ProductPattern));
    }
}
