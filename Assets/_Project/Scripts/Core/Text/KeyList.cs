using System.Collections.Generic;
using System.Linq;

namespace FlyZone.Core.Text
{
    /// <summary>What every key does, in the player's language: the flight help and the settings show these rows.</summary>
    public static class KeyList
    {
        static readonly (string keys, string meaning)[] InFlight =
        {
            ("Space", "start / stop the motors (throttle at 0)"),
            ("W / S", "climb / descend (throttle without G)"),
            ("A / D", "turn left / right"),
            ("Arrows", "fly forward, back, left, right"),
            ("G", "altitude hold on / off"),
            ("M", "flight mode (angle / acro)"),
            ("C", "camera (chase / FPV)"),
            ("R", "back to the pad"),
            ("H", "back to the workshop"),
            ("Esc", "settings / pause"),
            ("F1", "show / hide this list"),
            ("L", "next language"),
        };

        /// <summary>The keys of a flight, most needed first.</summary>
        public static IEnumerable<(string keys, string meaning)> Flight => InFlight.Select(r => (Loc.T(r.keys), Loc.T(r.meaning)));

        /// <summary>The same for a gamepad; only worth showing when one is plugged in.</summary>
        public static (string keys, string meaning) Gamepad =>
            (Loc.T("Gamepad"), Loc.T("Start motors, left stick throttle and turn, right stick fly, Y camera, Select back to the pad"));
    }
}
