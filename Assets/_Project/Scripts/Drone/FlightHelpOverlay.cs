using FlyZone.Drone.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.Drone
{
    /// <summary>
    /// Temporary IMGUI panel with the controls and live status (armed, throttle, height) so the drone can be
    /// flown before the real HUD exists. Not uGUI; remove when the HUD issue lands. F1 toggles the control list.
    /// </summary>
    [RequireComponent(typeof(FlightInput), typeof(QuadBody))]
    public sealed class FlightHelpOverlay : MonoBehaviour
    {
        [SerializeField, Tooltip("Show the control list on start (F1 toggles it in Play mode).")]
        private bool showControls = true;

        private FlightInput _input;
        private QuadBody _body;
        private DronePilot _pilot;
        private GUIStyle _style;

        private void Awake()
        {
            _input = GetComponent<FlightInput>();
            _body = GetComponent<QuadBody>();
            _pilot = GetComponent<DronePilot>();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
            {
                showControls = !showControls;
            }

            if (keyboard != null && keyboard.lKey.wasPressedThisFrame)
            {
                FlyZone.Core.Text.Loc.ToggleAndSave();
            }

            if (keyboard != null && keyboard.hKey.wasPressedThisFrame)
            {
                FlyZone.Core.CompanionScenes.ReturnToHangar();
            }
        }

        private void OnGUI()
        {
            if (_input == null)
            {
                return;
            }

            _style ??= new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 15,
                richText = false,
                padding = new RectOffset(12, 12, 10, 10),
            };

            float altitude = _body != null ? _body.AltitudeAgl : float.NaN;
            DroneConfig config = _body != null ? _body.Config : null;
            float hover = config != null ? DroneConfigMath.HoverThrottle(config.TotalMass, config.MotorMaxThrust) : 0f;
            string text = FlightHelpText.Status(_input.Armed, _input.Throttle, _input.UsingKeyboardThrottle,
                altitude, _input.ArmThrottleThreshold, hover, _input.ArmingLocked,
                _body != null && _body.HasCrashed, _pilot != null ? _pilot.AltitudeHoldOn : (bool?)null,
                _pilot != null && _pilot.Mode == FlightMode.Acro);
            if (showControls)
            {
                text += "\n\n" + FlightHelpText.Controls;
            }

            var content = new GUIContent(text);
            Vector2 size = _style.CalcSize(content);
            GUI.Box(new Rect(12f, 12f, size.x, size.y), content, _style);
        }
    }
}
