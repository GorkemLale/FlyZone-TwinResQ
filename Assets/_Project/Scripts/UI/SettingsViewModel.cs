using FlyZone.Core;
using FlyZone.Core.Text;
using UnityEngine;

namespace FlyZone.UI.Missions
{
    /// <summary>Texts of the settings menu, in the player's language. Plain C#, so they are unit-tested.</summary>
    public static class SettingsViewModel
    {
        public static string Title => Loc.Upper(Loc.T("Settings"));
        public static string Paused => Loc.T("The game is paused. Esc to go back.");
        public static string AltitudeHold => Loc.T("Altitude hold (G): W/S climb and descend, letting go holds the height");
        public static string Acro => Loc.T("Allow acro mode (M): the drone does not level itself");
        public static string Wind => Loc.T("Wind");
        public static string Volume(float volume) => Loc.F("Sound {0}%", Mathf.RoundToInt(Mathf.Clamp01(volume) * 100f));
        public static string Sensitivity(float sensitivity) =>
            Loc.F("Arrow key strength {0}%", Mathf.RoundToInt(Mathf.Clamp01(sensitivity) * 100f));
        public static string Language => Loc.T("Language");
        public static string Defaults => Loc.T("Defaults");
        public static string Hangar => Loc.T("Back to the workshop");
        public static string Resume => Loc.T("Resume");

        public static string WindChoice(WindStrength wind) => wind switch
        {
            WindStrength.Off => Loc.T("Off"),
            WindStrength.Strong => Loc.T("Strong"),
            _ => Loc.T("Light"),
        };
    }
}
