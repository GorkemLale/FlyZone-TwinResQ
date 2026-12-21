using FlyZone.Core;
using FlyZone.Core.Text;
using UnityEngine;

namespace FlyZone.UI.Missions
{
    /// <summary>The pages of the settings menu, in the order of their buttons.</summary>
    public enum SettingsGroup
    {
        Flight,
        Picture,
        Language,
        Keys,
    }

    /// <summary>Texts of the settings menu, in the player's language. Plain C#, so they are unit-tested.</summary>
    public static class SettingsViewModel
    {
        public static string Title => Loc.Upper(Loc.T("Settings"));
        public static string Paused => Loc.T("The game is paused. Esc to go back.");
        public static string AltitudeHold => Loc.T("Altitude hold (G)");
        public static string AltitudeHoldNote => Loc.T("W/S climb and descend, letting go holds the height.");
        public static string Acro => Loc.T("Acro mode (M)");
        public static string AcroNote => Loc.T("The drone does not level itself. For practised pilots.");
        public static string Wind => Loc.T("Wind");
        public static string Volume(float volume) => Loc.F("Sound {0}%", Mathf.RoundToInt(Mathf.Clamp01(volume) * 100f));
        public static string Sensitivity(float sensitivity) =>
            Loc.F("Arrow key strength {0}%", Mathf.RoundToInt(Mathf.Clamp01(sensitivity) * 100f));
        public static string Defaults => Loc.T("Defaults");
        public static string Hangar => Loc.T("Back to the workshop");
        public static string Resume(bool inFlight) => inFlight ? Loc.T("Resume") : Loc.T("Done");
        public static string FullScreen => Loc.T("Full screen");
        public static string Quality => Loc.T("Picture quality");
        public static string QualityNote => Loc.T("Choose Fast if the game stutters.");
        public static string Hint => Loc.T("Arrow keys  choose and change     Tab  next group     Esc  back");
        public static string KeysInFlight => Loc.T("In flight");
        public static string KeysInWorkshop => Loc.T("In the workshop");

        public static string Group(SettingsGroup group) => group switch
        {
            SettingsGroup.Picture => Loc.T("Sound and picture"),
            SettingsGroup.Language => Loc.T("Language"),
            SettingsGroup.Keys => Loc.T("Keys"),
            _ => Loc.T("Flight"),
        };

        public static string QualityChoice(PictureQuality quality) => quality switch
        {
            PictureQuality.Fast => Loc.T("Fast"),
            PictureQuality.Balanced => Loc.T("Balanced"),
            _ => Loc.T("Beautiful"),
        };

        public static string WindChoice(WindStrength wind) => wind switch
        {
            WindStrength.Off => Loc.T("Off"),
            WindStrength.Strong => Loc.T("Strong"),
            _ => Loc.T("Light"),
        };
    }
}
