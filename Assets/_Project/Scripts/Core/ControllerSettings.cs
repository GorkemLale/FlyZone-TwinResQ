using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlyZone.Core
{
    /// <summary>Flight controls that can be rebound on a joystick or gamepad.</summary>
    public enum ControllerControl
    {
        Throttle,
        Yaw,
        Pitch,
        Roll,
        Arm,
        CameraToggle,
        Reset,
    }

    /// <summary>Which controller scheme a binding override belongs to (matches InputActionsBuilder groups).</summary>
    public enum ControllerScheme
    {
        Joystick,
        Gamepad,
    }

    /// <summary>
    /// Saved controller binding overrides and axis inversions (PlayerPrefs via <see cref="GameSettings.Store"/>).
    /// Lives in <c>FlyZone.Core</c> with no Input System dependency so the UI and the drone share it without referencing
    /// each other, and EditMode tests can exercise every pure rule in memory.
    /// </summary>
    public static class ControllerSettings
    {
        public const string ActionMapName = "Flight";

        public static readonly ControllerControl[] All = (ControllerControl[])Enum.GetValues(typeof(ControllerControl));
        public static readonly ControllerControl[] Axes =
        {
            ControllerControl.Throttle,
            ControllerControl.Yaw,
            ControllerControl.Pitch,
            ControllerControl.Roll,
        };
        public static readonly ControllerControl[] Buttons =
        {
            ControllerControl.Arm,
            ControllerControl.CameraToggle,
            ControllerControl.Reset,
        };
        public static readonly ControllerScheme[] Schemes = (ControllerScheme[])Enum.GetValues(typeof(ControllerScheme));

        const string BindingKeyPrefix = "FlyZone.Controller.Binding.";
        const string InvertKeyPrefix = "FlyZone.Controller.Invert.";

        /// <summary>Raised after any binding override, inversion or reset changes.</summary>
        public static event Action Changed;

        public static bool IsAxis(ControllerControl control) =>
            control == ControllerControl.Throttle
            || control == ControllerControl.Yaw
            || control == ControllerControl.Pitch
            || control == ControllerControl.Roll;

        public static string ActionName(ControllerControl control) => control switch
        {
            ControllerControl.Throttle => "Throttle",
            ControllerControl.Yaw => "Yaw",
            ControllerControl.Pitch => "Pitch",
            ControllerControl.Roll => "Roll",
            ControllerControl.Arm => "Arm",
            ControllerControl.CameraToggle => "CameraToggle",
            ControllerControl.Reset => "Reset",
            _ => "",
        };

        public static string SchemeName(ControllerScheme scheme) =>
            scheme == ControllerScheme.Gamepad ? "Gamepad" : "Joystick";

        /// <summary>Built-in binding path matching <c>InputActionsBuilder</c>.</summary>
        public static string DefaultPath(ControllerControl control, ControllerScheme scheme) =>
            scheme == ControllerScheme.Gamepad
                ? control switch
                {
                    ControllerControl.Throttle => "<Gamepad>/leftStick/y",
                    ControllerControl.Yaw => "<Gamepad>/leftStick/x",
                    ControllerControl.Pitch => "<Gamepad>/rightStick/y",
                    ControllerControl.Roll => "<Gamepad>/rightStick/x",
                    ControllerControl.Arm => "<Gamepad>/start",
                    ControllerControl.CameraToggle => "<Gamepad>/buttonNorth",
                    ControllerControl.Reset => "<Gamepad>/select",
                    _ => "",
                }
                : control switch
                {
                    ControllerControl.Throttle => "<Joystick>/z",
                    ControllerControl.Yaw => "<Joystick>/rx", // EdgeTX/OpenTX send CH4 (rudder in AETR) as the fourth axis, Rx
                    ControllerControl.Pitch => "<Joystick>/stick/y",
                    ControllerControl.Roll => "<Joystick>/stick/x",
                    ControllerControl.Arm => "<Joystick>/trigger",
                    ControllerControl.CameraToggle => "<Joystick>/button2",
                    ControllerControl.Reset => "<Joystick>/button3",
                    _ => "",
                };

        /// <summary>
        /// The same joystick control under the name Linux gives it, or null where both names agree. Unity names a joystick's
        /// controls after the platform's driver: on Windows and macOS (HID) the fourth axis is "rx" and the second button
        /// "button2"; on Linux (SDL) they are "RotateX" and "Thumb". The throttle ("z"), the stick and the trigger match on both.
        /// </summary>
        public static string LinuxPath(ControllerControl control, ControllerScheme scheme) =>
            scheme != ControllerScheme.Joystick ? null : control switch
            {
                ControllerControl.Yaw => "<Joystick>/rotateX",
                ControllerControl.CameraToggle => "<Joystick>/thumb",
                ControllerControl.Reset => "<Joystick>/thumb2",
                _ => null,
            };

        /// <summary>
        /// Processors on a control's built-in bindings in a scheme, or null. A transmitter's roll channel comes in the other
        /// way round from what the drone takes, so the joystick's roll is inverted out of the box; the player's Invert
        /// switch still turns it back.
        /// </summary>
        public static string DefaultProcessors(ControllerControl control, ControllerScheme scheme) =>
            scheme == ControllerScheme.Joystick && control == ControllerControl.Roll ? "invert" : null;

        /// <summary>Every built-in binding of a control in a scheme: <see cref="DefaultPath"/> first, then its Linux name.</summary>
        public static IEnumerable<string> DefaultPaths(ControllerControl control, ControllerScheme scheme)
        {
            yield return DefaultPath(control, scheme);
            if (LinuxPath(control, scheme) is string linux) yield return linux;
        }

        /// <summary>The saved override path, or null when the built-in binding is in use.</summary>
        public static string BindingOverride(ControllerControl control, ControllerScheme scheme)
        {
            if (!Enum.IsDefined(typeof(ControllerControl), control) || !Enum.IsDefined(typeof(ControllerScheme), scheme))
                return null;
            string saved = GameSettings.Store.GetString(BindingKey(control, scheme), "");
            return string.IsNullOrWhiteSpace(saved) ? null : saved;
        }

        /// <summary>The active binding path: the saved override, else the built-in default.</summary>
        public static string EffectivePath(ControllerControl control, ControllerScheme scheme) =>
            BindingOverride(control, scheme) ?? DefaultPath(control, scheme);

        /// <summary>Saves an override path (null/empty or the built-in default restores default).</summary>
        public static void SetBinding(ControllerControl control, ControllerScheme scheme, string path)
        {
            if (!Enum.IsDefined(typeof(ControllerControl), control) || !Enum.IsDefined(typeof(ControllerScheme), scheme))
                return;
            string trimmed = string.IsNullOrWhiteSpace(path) ? null : path.Trim();
            if (trimmed != null && string.Equals(trimmed, DefaultPath(control, scheme), StringComparison.OrdinalIgnoreCase))
                trimmed = null;

            string current = BindingOverride(control, scheme);
            if (string.Equals(current, trimmed, StringComparison.Ordinal)) return;

            string key = BindingKey(control, scheme);
            if (trimmed == null) GameSettings.Store.DeleteKey(key);
            else GameSettings.Store.SetString(key, trimmed);
            Commit();
        }

        /// <summary>Whether an axis is inverted by the player (always false for buttons).</summary>
        public static bool Inverted(ControllerControl control)
        {
            if (!IsAxis(control)) return false;
            return GameSettings.Store.GetInt(InvertKey(control), 0) != 0;
        }

        /// <summary>Sets whether an axis is inverted and saves the choice.</summary>
        public static void SetInverted(ControllerControl control, bool inverted)
        {
            if (!IsAxis(control)) return;
            if (Inverted(control) == inverted) return;

            string key = InvertKey(control);
            if (inverted) GameSettings.Store.SetInt(key, 1);
            else GameSettings.Store.DeleteKey(key);
            Commit();
        }

        /// <summary>True if any control has a saved binding override or axis inversion.</summary>
        public static bool HasOverrides
        {
            get
            {
                foreach (ControllerControl control in All)
                {
                    if (Inverted(control)) return true;
                    foreach (ControllerScheme scheme in Schemes)
                        if (BindingOverride(control, scheme) != null) return true;
                }
                return false;
            }
        }

        /// <summary>Clears every binding override and axis inversion, restoring built-in bindings.</summary>
        public static void ResetToDefaults()
        {
            foreach (ControllerControl control in All)
            {
                if (IsAxis(control)) GameSettings.Store.DeleteKey(InvertKey(control));
                foreach (ControllerScheme scheme in Schemes)
                    GameSettings.Store.DeleteKey(BindingKey(control, scheme));
            }
            Commit();
        }

        /// <summary>
        /// Shapes a raw axis reading in [-1, 1] for live preview bars, using the saved inversion:
        /// throttle maps to [0, 1] (-1 idle, +1 full), centered axes stay in [-1, 1].
        /// </summary>
        public static float PreviewAxis(ControllerControl axis, float raw) =>
            PreviewAxis(axis, raw, Inverted(axis));

        public static float PreviewAxis(ControllerControl axis, float raw, bool inverted)
        {
            if (!float.IsFinite(raw)) return 0f;
            float clamped = Mathf.Clamp(raw, -1f, 1f);
            float oriented = inverted ? -clamped : clamped;
            return axis == ControllerControl.Throttle ? (oriented + 1f) * 0.5f : oriented;
        }

        static string BindingKey(ControllerControl control, ControllerScheme scheme) =>
            BindingKeyPrefix + scheme + "." + control;

        static string InvertKey(ControllerControl control) =>
            InvertKeyPrefix + control;

        static void Commit()
        {
            GameSettings.Store.Save();
            Changed?.Invoke();
        }
    }
}
