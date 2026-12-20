using FlyZone.Core;
using FlyZone.Core.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlyZone.UI.Missions
{
    /// <summary>
    /// The settings menu in Gameplay. Esc opens it: the game pauses and the drone will not arm until it closes.
    /// Every control writes straight to <see cref="GameSettings"/>, which the drone follows live.
    /// The controls are mouse-only (not focusable), so Space and the arrows never change a setting by accident.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class SettingsPresenter : MonoBehaviour
    {
        internal const string ToggleBinding = "<Keyboard>/escape";

        /// <summary>The game clock's speed. Tests swap it, because setting Time.timeScale in the editor rewrites ProjectSettings.</summary>
        internal static System.Func<float> GetTimeScale = () => Time.timeScale;
        internal static System.Action<float> SetTimeScale = scale => Time.timeScale = scale;

        [SerializeField, Tooltip("The drone component that implements IDroneArming (its FlightInput).")]
        MonoBehaviour drone;

        IDroneArming arming;
        InputAction toggleAction;
        float timeScaleBefore = 1f;

        VisualElement root, panel;
        Label title, paused, altHoldLabel, acroLabel, windLabel, volumeLabel, sensitivityLabel, languageLabel;
        Toggle altHold, acro;
        Slider volume, sensitivity;
        Button windOff, windLight, windStrong, langTr, langEn, langAr, defaults, hangar, resume;
        QuitButton quit;

        /// <summary>True while the menu is open and the game paused.</summary>
        public bool IsOpen { get; private set; }

        public void Configure(MonoBehaviour arm) => drone = arm;

        void Awake() => Init();

        internal void Init()
        {
            if (toggleAction != null) return;
            arming = drone as IDroneArming;
            toggleAction = new InputAction("Settings", InputActionType.Button, ToggleBinding);
            toggleAction.performed += _ => Toggle();
        }

        void OnEnable()
        {
            Init();
            BindUi();
            Loc.Changed += Redraw;
            GameSettings.Changed += Redraw;
            toggleAction.Enable();
            Redraw();
        }

        void OnDisable()
        {
            Loc.Changed -= Redraw;
            GameSettings.Changed -= Redraw;
            toggleAction?.Disable();
            Close();
        }

        void OnDestroy() => toggleAction?.Dispose();

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>Opens the menu, pauses the game and holds the arm switch.</summary>
        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            float now = GetTimeScale();
            timeScaleBefore = now > 0f ? now : 1f;
            SetTimeScale(0f);
            if (arming != null) arming.ArmingPaused = true;
            quit?.Reset();
            Redraw();
        }

        /// <summary>Closes the menu and lets the game run again.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            SetTimeScale(timeScaleBefore);
            if (arming != null) arming.ArmingPaused = false;
            Redraw();
        }

        void BindUi()
        {
            var document = GetComponent<UIDocument>();
            root = document != null ? document.rootVisualElement : null;
            if (root == null) return;
            panel = root.Q("settings-root");
            title = root.Q<Label>("settings-title");
            paused = root.Q<Label>("settings-paused");
            altHoldLabel = root.Q<Label>("label-althold");
            acroLabel = root.Q<Label>("label-acro");
            windLabel = root.Q<Label>("label-wind");
            volumeLabel = root.Q<Label>("label-volume");
            sensitivityLabel = root.Q<Label>("label-sensitivity");
            languageLabel = root.Q<Label>("label-language");

            altHold = Bind<Toggle>("set-althold");
            altHold?.RegisterValueChangedCallback(e => GameSettings.SetAltitudeHold(e.newValue));
            acro = Bind<Toggle>("set-acro");
            acro?.RegisterValueChangedCallback(e => GameSettings.SetAcroAllowed(e.newValue));
            volume = Bind<Slider>("set-volume");
            volume?.RegisterValueChangedCallback(e => GameSettings.SetVolume(e.newValue));
            sensitivity = Bind<Slider>("set-sensitivity");
            if (sensitivity != null)
            {
                sensitivity.lowValue = GameSettings.MinSensitivity;
                sensitivity.highValue = GameSettings.MaxSensitivity;
                sensitivity.RegisterValueChangedCallback(e => GameSettings.SetSensitivity(e.newValue));
            }

            windOff = Click("wind-off", () => GameSettings.SetWind(WindStrength.Off));
            windLight = Click("wind-light", () => GameSettings.SetWind(WindStrength.Light));
            windStrong = Click("wind-strong", () => GameSettings.SetWind(WindStrength.Strong));
            langTr = Click("lang-tr", () => Loc.SetAndSave(Core.Text.Language.Turkish));
            langEn = Click("lang-en", () => Loc.SetAndSave(Core.Text.Language.English));
            langAr = Click("lang-ar", () => Loc.SetAndSave(Core.Text.Language.Arabic));
            defaults = Click("set-defaults", GameSettings.ResetToDefaults);
            hangar = Click("set-hangar", () =>
            {
                Close();
                CompanionScenes.ReturnToHangar();
            });
            resume = Click("set-resume", Close);
            var leave = root.Q<Button>("set-quit");
            if (leave != null) quit = new QuitButton(leave);
        }

        T Bind<T>(string name) where T : VisualElement
        {
            var element = root.Q<T>(name);
            if (element != null) element.focusable = false;
            return element;
        }

        Button Click(string name, System.Action action)
        {
            var button = Bind<Button>(name);
            if (button != null) button.clicked += action;
            return button;
        }

        void Redraw()
        {
            if (panel == null) return;
            panel.style.display = IsOpen ? DisplayStyle.Flex : DisplayStyle.None;
            if (!IsOpen) return;

            title.text = SettingsViewModel.Title;
            paused.text = SettingsViewModel.Paused;
            altHoldLabel.text = SettingsViewModel.AltitudeHold;
            acroLabel.text = SettingsViewModel.Acro;
            windLabel.text = SettingsViewModel.Wind;
            volumeLabel.text = SettingsViewModel.Volume(GameSettings.Volume);
            sensitivityLabel.text = SettingsViewModel.Sensitivity(GameSettings.Sensitivity);
            languageLabel.text = SettingsViewModel.Language;
            defaults.text = SettingsViewModel.Defaults;
            hangar.text = SettingsViewModel.Hangar;
            resume.text = SettingsViewModel.Resume;
            quit?.Redraw();

            altHold.SetValueWithoutNotify(GameSettings.AltitudeHoldOn);
            acro.SetValueWithoutNotify(GameSettings.AcroAllowed);
            volume.SetValueWithoutNotify(GameSettings.Volume);
            sensitivity.SetValueWithoutNotify(GameSettings.Sensitivity);

            WindStrength wind = GameSettings.Wind;
            Choice(windOff, SettingsViewModel.WindChoice(WindStrength.Off), wind == WindStrength.Off);
            Choice(windLight, SettingsViewModel.WindChoice(WindStrength.Light), wind == WindStrength.Light);
            Choice(windStrong, SettingsViewModel.WindChoice(WindStrength.Strong), wind == WindStrength.Strong);
            langTr.EnableInClassList("is-selected", Loc.Current == Core.Text.Language.Turkish);
            langEn.EnableInClassList("is-selected", Loc.Current == Core.Text.Language.English);
            langAr.EnableInClassList("is-selected", Loc.Current == Core.Text.Language.Arabic);
        }

        static void Choice(Button button, string text, bool selected)
        {
            button.text = text;
            button.EnableInClassList("is-selected", selected);
        }
    }
}
