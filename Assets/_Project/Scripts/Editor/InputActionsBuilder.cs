using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using FlyZone.Core;
using FlyZone.Drone.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Idempotent editor builder for the <c>FlyZone</c> Input System actions asset.
    /// Constructs the <c>Flight</c> action map using the <see cref="UnityEngine.InputSystem"/> API
    /// and writes its JSON representation to disk.
    /// </summary>
    public static class InputActionsBuilder
    {
        public const string DefaultAssetPath = "Assets/_Project/Settings/Input/FlyZone.inputactions";
        public const string AssetName = "FlyZone";
        public const string GamepadSchemeName = "Gamepad";
        public const string JoystickSchemeName = "Joystick";
        public const string KeyboardSchemeName = "Keyboard";

        // Gamepad bindings follow RC Mode 2 (left stick: throttle/yaw, right stick: pitch/roll).
        public const string GamepadThrottlePath = "<Gamepad>/leftStick/y";
        public const string GamepadYawPath = "<Gamepad>/leftStick/x";
        public const string GamepadPitchPath = "<Gamepad>/rightStick/y";
        public const string GamepadRollPath = "<Gamepad>/rightStick/x";
        public const string GamepadArmPath = "<Gamepad>/start";
        public const string GamepadCameraTogglePath = "<Gamepad>/buttonNorth";
        public const string GamepadResetPath = "<Gamepad>/select";

        // Generic USB HID joystick axes assuming default AETR channel order (Ch1=Roll, Ch2=Pitch,
        // Ch3=Throttle, Ch4=Yaw). EdgeTX/OpenTX in joystick mode send CH1-CH8 as X, Y, Z, Rx, Ry, Rz and two sliders.
        // Each joystick binding is doubled with its Linux name (ControllerSettings.LinuxPath): SDL names Rx "RotateX".
        // TODO(human): verify axis and button paths against the team's actual RC transmitter model
        // (and record the model name in the PR).
        public const string JoystickThrottlePath = "<Joystick>/z";
        public const string JoystickYawPath = "<Joystick>/rx";
        public const string JoystickPitchPath = "<Joystick>/stick/y";
        public const string JoystickRollPath = "<Joystick>/stick/x";
        public const string JoystickArmPath = "<Joystick>/trigger";
        public const string JoystickCameraTogglePath = "<Joystick>/button2";
        public const string JoystickResetPath = "<Joystick>/button3";

        // Keyboard: W/S step the throttle, A/D yaw, arrows pitch/roll (mode-2-like split across both hands).
        public const string KeyThrottleUpPath = "<Keyboard>/w";
        public const string KeyThrottleDownPath = "<Keyboard>/s";
        public const string KeyYawLeftPath = "<Keyboard>/a";
        public const string KeyYawRightPath = "<Keyboard>/d";
        public const string KeyPitchForwardPath = "<Keyboard>/upArrow";
        public const string KeyPitchBackPath = "<Keyboard>/downArrow";
        public const string KeyRollLeftPath = "<Keyboard>/leftArrow";
        public const string KeyRollRightPath = "<Keyboard>/rightArrow";
        public const string KeyArmPath = "<Keyboard>/space";
        public const string KeyCameraTogglePath = "<Keyboard>/c";
        public const string KeyResetPath = "<Keyboard>/r";

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly Regex IdFieldRegex = new Regex(
            "\"id\"\\s*:\\s*\"[^\"]*\"",
            RegexOptions.Compiled);

        /// <summary>
        /// Builds <see cref="DefaultAssetPath"/> and imports it into the Unity asset database.
        /// Suitable for Unity batch mode via
        /// <c>-executeMethod FlyZone.EditorTools.InputActionsBuilder.Build</c>.
        /// </summary>
        [MenuItem("FlyZone/Build/Input Actions")]
        public static void Build()
        {
            BuildAtPath(DefaultAssetPath);
        }

        internal static InputActionAsset BuildAtPath(string assetPath)
        {
            EnsureParentFolderExists(assetPath);

            string json;
            InputActionAsset tempAsset = CreateAssetInMemory(Path.GetFileNameWithoutExtension(assetPath));
            try
            {
                json = tempAsset.ToJson();
            }
            finally
            {
                Object.DestroyImmediate(tempAsset);
            }

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string fullPath = Path.Combine(projectRoot, assetPath);

            bool shouldWrite = true;
            if (File.Exists(fullPath))
            {
                string existingJson = File.ReadAllText(fullPath, Utf8NoBom);
                if (NormalizeForComparison(existingJson) == NormalizeForComparison(json))
                {
                    shouldWrite = false;
                }
            }

            if (shouldWrite)
            {
                File.WriteAllText(fullPath, json, Utf8NoBom);
                AssetDatabase.ImportAsset(
                    assetPath,
                    ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"[FlyZone] Wrote InputActionAsset at {assetPath}.");
            }
            else
            {
                if (AssetDatabase.LoadAssetAtPath<InputActionAsset>(assetPath) == null)
                {
                    AssetDatabase.ImportAsset(
                        assetPath,
                        ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                }

                Debug.Log($"[FlyZone] InputActionAsset at {assetPath} is already up to date.");
            }

            return AssetDatabase.LoadAssetAtPath<InputActionAsset>(assetPath);
        }

        // The Input System importer rewrites the JSON "name" to match the file name,
        // so the asset is named after its file to keep reruns byte-identical.
        private static InputActionAsset CreateAssetInMemory(string assetName)
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = assetName;

            InputActionMap flightMap = asset.AddActionMap(FlightInput.ActionMapName);

            AddAxisAction(flightMap, FlightInput.ThrottleActionName, GamepadThrottlePath, JoystickThrottlePath);
            AddAxisAction(flightMap, FlightInput.YawActionName, GamepadYawPath, JoystickYawPath);
            AddAxisAction(flightMap, FlightInput.PitchActionName, GamepadPitchPath, JoystickPitchPath);
            AddAxisAction(flightMap, FlightInput.RollActionName, GamepadRollPath, JoystickRollPath);

            AddButtonAction(flightMap, FlightInput.ArmActionName, GamepadArmPath, JoystickArmPath, KeyArmPath);
            AddButtonAction(flightMap, FlightInput.CameraToggleActionName, GamepadCameraTogglePath, JoystickCameraTogglePath, KeyCameraTogglePath);
            AddButtonAction(flightMap, FlightInput.ResetActionName, GamepadResetPath, JoystickResetPath, KeyResetPath);

            AddKeyAxisAction(flightMap, FlightInput.KeyThrottleActionName, KeyThrottleDownPath, KeyThrottleUpPath);
            AddKeyAxisAction(flightMap, FlightInput.KeyYawActionName, KeyYawLeftPath, KeyYawRightPath);
            AddKeyAxisAction(flightMap, FlightInput.KeyPitchActionName, KeyPitchBackPath, KeyPitchForwardPath);
            AddKeyAxisAction(flightMap, FlightInput.KeyRollActionName, KeyRollLeftPath, KeyRollRightPath);

            asset.AddControlScheme(GamepadSchemeName).WithRequiredDevice("<Gamepad>");
            asset.AddControlScheme(JoystickSchemeName).WithRequiredDevice("<Joystick>");
            asset.AddControlScheme(KeyboardSchemeName).WithRequiredDevice("<Keyboard>");

            return asset;
        }

        private static void AddAxisAction(
            InputActionMap map,
            string name,
            string gamepadPath,
            string joystickPath)
        {
            InputAction action = map.AddAction(name, type: InputActionType.Value);
            action.expectedControlType = "Axis";
            action.wantsInitialStateCheck = true;
            action.AddBinding(path: gamepadPath, groups: GamepadSchemeName);
            AddJoystickBindings(action, joystickPath);
        }

        // The joystick path, and the same control under its Linux name where that differs.
        private static void AddJoystickBindings(InputAction action, string joystickPath)
        {
            string processors = null;
            foreach (ControllerControl control in ControllerSettings.All)
                if (ControllerSettings.ActionName(control) == action.name)
                    processors = ControllerSettings.DefaultProcessors(control, ControllerScheme.Joystick);
            action.AddBinding(path: joystickPath, groups: JoystickSchemeName, processors: processors);
            foreach (ControllerControl control in ControllerSettings.All)
                if (ControllerSettings.ActionName(control) == action.name &&
                    ControllerSettings.LinuxPath(control, ControllerScheme.Joystick) is string linux)
                    action.AddBinding(path: linux, groups: JoystickSchemeName, processors: processors);
        }

        private static void AddButtonAction(
            InputActionMap map,
            string name,
            string gamepadPath,
            string joystickPath,
            string keyboardPath)
        {
            InputAction action = map.AddAction(name, type: InputActionType.Button);
            action.expectedControlType = "Button";
            action.AddBinding(path: gamepadPath, groups: GamepadSchemeName);
            AddJoystickBindings(action, joystickPath);
            action.AddBinding(path: keyboardPath, groups: KeyboardSchemeName);
        }

        // Keyboard axes are separate actions so FlightInput can ramp them; the gamepad sticks stay unramped.
        private static void AddKeyAxisAction(InputActionMap map, string name, string negativePath, string positivePath)
        {
            InputAction action = map.AddAction(name, type: InputActionType.Value);
            action.expectedControlType = "Axis";
            action.AddCompositeBinding("1DAxis")
                .With("Negative", negativePath, groups: KeyboardSchemeName)
                .With("Positive", positivePath, groups: KeyboardSchemeName);
        }

        private static string NormalizeForComparison(string json)
        {
            string unix = json.Replace("\r\n", "\n").Trim();
            return IdFieldRegex.Replace(unix, "\"id\": \"\"");
        }

        private static void EnsureParentFolderExists(string assetPath)
        {
            int lastSlash = assetPath.LastIndexOf('/');
            if (lastSlash <= 0)
            {
                return;
            }

            string folderPath = assetPath.Substring(0, lastSlash);
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
