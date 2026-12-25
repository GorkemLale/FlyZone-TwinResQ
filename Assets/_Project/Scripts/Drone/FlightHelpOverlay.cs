using FlyZone.Core;
using FlyZone.Core.Text;
using FlyZone.Drone.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlyZone.Drone
{
    /// <summary>
    /// The panel with the live status (motors, throttle, height) and the keys, top left in flight. F1 hides the keys.
    /// It also listens for the keys that belong to no other part of the flight: L (language) and H (workshop).
    /// </summary>
    [RequireComponent(typeof(FlightInput), typeof(QuadBody))]
    public sealed class FlightHelpOverlay : MonoBehaviour
    {
        [SerializeField, Tooltip("Show the list of keys on start (F1 toggles it in Play mode).")]
        private bool showControls = true;
        [SerializeField, Tooltip("The document with FlightHelp.uxml; without one only the keys work.")]
        private UIDocument document;

        private FlightInput _input;
        private QuadBody _body;
        private DronePilot _pilot;
        private Label _status, _assist, _hidden;
        private VisualElement _keys;
        private Menus.GamePress helpKey, languageKey, hangarKey;

        /// <summary>The panel's contents; empty in the game, where they come from the document. Tests put them here.</summary>
        internal VisualElement Tree;

        /// <summary>Loads the hangar. Tests swap it.</summary>
        internal static System.Action LeaveForHangar = () => CompanionScenes.ReturnToHangar();

        public void Configure(UIDocument panel) => document = panel;

        private void Awake()
        {
            _input = GetComponent<FlightInput>();
            _body = GetComponent<QuadBody>();
            _pilot = GetComponent<DronePilot>();
        }

        private void OnEnable()
        {
            Loc.Changed += ShowKeys;
            ShowKeys();
        }

        private void OnDisable() => Loc.Changed -= ShowKeys;

        private void ShowKeys()
        {
            VisualElement root = Tree ?? (document != null ? document.rootVisualElement : null);
            _status = root?.Q<Label>("help-status");
            _assist = root?.Q<Label>("help-assist");
            _hidden = root?.Q<Label>("help-hidden");
            _keys = root?.Q("help-keys");
            if (_keys == null) return;
            _keys.Clear();
            foreach (var row in KeyList.Flight) _keys.Add(Row(row));
            if (Gamepad.current != null)
            {
                VisualElement gamepad = Row(KeyList.Gamepad);
                gamepad.AddToClassList("is-long");
                _keys.Add(gamepad);
            }
            Show(_keys, showControls);
            Show(_hidden, !showControls);
            _hidden.text = FlightHelpText.KeysHidden;
        }

        private static void Show(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        private static VisualElement Row((string keys, string meaning) text)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("help-row");
            row.Add(new Label(text.keys) { name = "key" });
            row.Add(new Label(text.meaning) { name = "meaning" });
            return row;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f1Key.wasPressedThisFrame) helpKey.Record();
            if (keyboard.lKey.wasPressedThisFrame) languageKey.Record();
            if (keyboard.hKey.wasPressedThisFrame) hangarKey.Record();
        }

        private void LateUpdate()
        {
            if (helpKey.Consume())
            {
                showControls = !showControls;
                ShowKeys();
            }

            if (languageKey.Consume()) Loc.ToggleAndSave();
            if (hangarKey.Consume()) LeaveForHangar();

            // The document builds its panel anew when it is switched off and on.
            if (Tree == null && document != null && (_status == null || _status.panel == null)) ShowKeys();
            if (_status == null) return;
            float altitude = _body != null ? _body.AltitudeAgl : float.NaN;
            DroneConfig config = _body != null ? _body.Config : null;
            float hover = config != null ? DroneConfigMath.HoverThrottle(config.TotalMass, config.MotorMaxThrust) : 0f;
            IPilotSticks sticks = _pilot;
            bool assist = sticks != null && sticks.HoverAssistOn, acro = sticks != null && sticks.Acro;
            _status.text = FlightHelpText.Status(_input.Armed, _input.Throttle, _input.UsingKeyboardThrottle,
                altitude, _input.ArmThrottleThreshold, hover, _input.ArmingLocked,
                _body != null && _body.HasCrashed, assist ? sticks.MotorThrottle : (float?)null, _input.Grounded);
            Show(_assist, sticks != null);
            _assist.text = FlightHelpText.Assist(assist, acro);
            _assist.EnableInClassList("is-off", !assist && !acro);
        }
    }
}
