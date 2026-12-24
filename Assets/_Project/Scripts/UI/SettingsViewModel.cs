using FlyZone.Core;
using FlyZone.Core.Text;
using UnityEngine;

namespace FlyZone.UI.Missions
{
    /// <summary>The pages of the settings menu, in the order of their buttons.</summary>
    public enum SettingsGroup
    {
        Flight,
        Controller,
        Picture,
        Language,
        Keys,
    }

    /// <summary>Texts of the settings menu, in the player's language. Plain C#, so they are unit-tested.</summary>
    public static class SettingsViewModel
    {
        public static string Title => Loc.Upper(Loc.T("Settings"));
        public static string Paused => Loc.T("The game is paused. Esc to go back.");
        public static string AltitudeHold => Loc.T("Hover assist (G)");
        public static string AltitudeHoldNote => Loc.T("Let go of the keys and the drone stays where it is, even in the wind. On again for the next flight.");
        public static string Acro => Loc.T("Allow acro mode (M)");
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
        public static string Hint => Loc.Keys("Arrow keys  choose and change     Enter  press     Tab  next group     Esc  back");
        public static string KeysInFlight => Loc.T("In flight");
        public static string KeysInWorkshop => Loc.T("In the workshop");

        public static string Group(SettingsGroup group) => group switch
        {
            SettingsGroup.Controller => Loc.T("Controller"),
            SettingsGroup.Picture => Loc.T("Sound and picture"),
            SettingsGroup.Language => Loc.T("Language"),
            SettingsGroup.Keys => Loc.T("Keys"),
            _ => Loc.T("Flight"),
        };

        public static string ControllerSet => Loc.T("Set");
        public static string ControllerCancel => Loc.T("Cancel");
        public static string ControllerInvert => Loc.T("Invert");
        public static string ControllerReset => Loc.T("Reset to default");
        public static string ControllerWaiting => Loc.T("Waiting…");

        public static string ControllerLabel(ControllerControl control) => control switch
        {
            ControllerControl.Throttle => Loc.T("Throttle"),
            ControllerControl.Yaw => Loc.T("Yaw (turn)"),
            ControllerControl.Pitch => Loc.T("Pitch (forward/back)"),
            ControllerControl.Roll => Loc.T("Roll (left/right)"),
            ControllerControl.Arm => Loc.T("Arm / disarm"),
            ControllerControl.CameraToggle => Loc.T("Camera"),
            _ => Loc.T("Reset"),
        };

        public static string ControllerStatus(ControllerControl? listening, string deviceName)
        {
            if (listening.HasValue)
            {
                return ControllerSettings.IsAxis(listening.Value)
                    ? Loc.T("Move a stick… (Esc to cancel)")
                    : Loc.T("Press a switch or button… (Esc to cancel)");
            }

            if (!string.IsNullOrEmpty(deviceName))
                return Loc.F("Connected: {0}", deviceName);

            return Loc.T("No controller found. A transmitter: switch it on first, then plug in the USB cable and choose \"USB Joystick (HID)\".");
        }

        public static string ThrottlePercent(float value) =>
            Loc.F("{0:F0}%", Mathf.RoundToInt(Mathf.Clamp01(value) * 100f));

        public static string AxisPercent(float value)
        {
            int pct = Mathf.RoundToInt(Mathf.Clamp(value, -1f, 1f) * 100f);
            string sign = pct > 0 ? "+" : pct < 0 ? "−" : "";
            return Loc.Isolate(sign + Loc.F("{0:F0}%", Mathf.Abs(pct)));
        }

        /// <summary>Width percentage [0, 100] for the throttle live bar.</summary>
        public static float ThrottleBar(float value) =>
            float.IsFinite(value) ? Mathf.Clamp01(value) * 100f : 0f;

        /// <summary>Left and width percentages for a centred [-1, 1] live bar.</summary>
        public static (float leftPercent, float widthPercent) CenteredBar(float value)
        {
            float clamped = float.IsFinite(value) ? Mathf.Clamp(value, -1f, 1f) : 0f;
            float width = Mathf.Abs(clamped) * 50f;
            float left = clamped >= 0f ? 50f : 50f - width;
            return (left, width);
        }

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
