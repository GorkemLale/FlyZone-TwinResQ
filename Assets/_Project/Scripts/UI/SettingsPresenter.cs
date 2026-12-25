using System;
using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Assistant;
using FlyZone.Core.Text;
using FlyZone.UI.Learning;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Language = FlyZone.Core.Text.Language;

namespace FlyZone.UI.Missions
{
    /// <summary>
    /// The settings menu, the same one in the flight, in the garage and on the start screen. In flight Esc opens it: the
    /// game pauses and the drone will not arm until it closes. Every control writes straight to <see cref="GameSettings"/>,
    /// which the game follows live. The mouse works on the controls; the arrow keys walk over the rows and change them, then
    /// over the buttons under them, which Enter presses.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class SettingsPresenter : MonoBehaviour
    {
        internal const string ToggleBinding = "<Keyboard>/escape";
        const float SliderStep = .1f;

        /// <summary>The game clock's speed. Tests swap it, because setting Time.timeScale in the editor rewrites ProjectSettings.</summary>
        internal static Func<float> GetTimeScale = () => Time.timeScale;
        internal static Action<float> SetTimeScale = scale => Time.timeScale = scale;
        internal static Action LeaveForHangar = () => CompanionScenes.ReturnToHangar();

        [SerializeField, Tooltip("The drone component that implements IDroneArming (its FlightInput). Empty in the garage.")]
        MonoBehaviour drone;

        // A line that the arrow keys can stand on: Change gets -1 or 1, or 0 for Enter.
        sealed class Row
        {
            public VisualElement Element;
            public Action<int> Change;
        }

        IDroneArming arming;
        InputAction toggleAction;
        float timeScaleBefore = 1f;
        VisualElement panel;
        QuitButton quit;
        readonly ControllerPage controller = new ControllerPage();
        readonly Dictionary<SettingsGroup, List<Row>> rows = new Dictionary<SettingsGroup, List<Row>>();
        readonly List<Row> buttons = new List<Row>(); // under the pages, from the first to the last
        int row = -1; // in the group's rows, then in the buttons

        /// <summary>True while the menu is open (and the flight paused).</summary>
        public bool IsOpen { get; private set; }
        public SettingsGroup Group { get; private set; }
        bool InFlight => drone != null;

        /// <param name="arm">The drone's arm switch; null for the menu in the garage, where nothing has to pause.</param>
        public void Configure(MonoBehaviour arm) => drone = arm;

        void Awake() => Init();

        internal void Init()
        {
            if (toggleAction != null) return;
            arming = drone as IDroneArming;
            toggleAction = new InputAction("Settings", InputActionType.Button, ToggleBinding);
            toggleAction.performed += _ => OnEscape();
            controller.Init(Redraw);
        }

        void OnEnable()
        {
            Init();
            BindUi();
            Loc.Changed += Redraw;
            GameSettings.Changed += Redraw;
            ControllerSettings.Changed += OnControllerSettingsChanged;
            toggleAction.Enable();
            Redraw();
        }

        void OnDisable()
        {
            Loc.Changed -= Redraw;
            GameSettings.Changed -= Redraw;
            ControllerSettings.Changed -= OnControllerSettingsChanged;
            toggleAction?.Disable();
            Close();
        }

        void OnDestroy()
        {
            toggleAction?.Dispose();
            controller.Dispose();
        }

        // In the garage Esc walks back through the views, so there it only closes the menu.
        internal void OnEscape()
        {
            if (controller.IsRebinding)
            {
                controller.CancelRebind();
                return;
            }
            if (controller.RebindEndedThisFrame) return;
            if (IsOpen) Close();
            else if (InFlight) Open();
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>Opens the menu; in flight it pauses the game and holds the arm switch.</summary>
        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            Menus.Open(this);
            if (InFlight)
            {
                float now = GetTimeScale();
                timeScaleBefore = now > 0f ? now : 1f;
                SetTimeScale(0f);
                if (arming != null) arming.ArmingPaused = true;
            }
            controller.SetActive(Group == SettingsGroup.Controller);
            StandOn(-1);
        }

        /// <summary>Closes the menu and lets the game run again.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            controller.SetActive(false);
            Menus.Close(this);
            if (InFlight)
            {
                SetTimeScale(timeScaleBefore);
                if (arming != null) arming.ArmingPaused = false;
            }
            Redraw();
        }

        // ---- keyboard ----

        void Update()
        {
            if (IsOpen && Group == SettingsGroup.Controller) controller.Tick();
            var keys = Keyboard.current;
            if (keys == null || !Menus.HasInput(this)) return;
            if (controller.IsRebinding || controller.RebindEndedThisFrame) return;
            if (keys.tabKey.wasPressedThisFrame) NextGroup(keys.shiftKey.isPressed ? -1 : 1);
            else if (keys.downArrowKey.wasPressedThisFrame) MoveRow(1);
            else if (keys.upArrowKey.wasPressedThisFrame) MoveRow(-1);
            else if (keys.rightArrowKey.wasPressedThisFrame) ChangeRow(1);
            else if (keys.leftArrowKey.wasPressedThisFrame) ChangeRow(-1);
            else if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) ChangeRow(0);
            else if (keys.lKey.wasPressedThisFrame) Loc.ToggleAndSave();
        }

        internal void NextGroup(int step)
        {
            int count = Enum.GetValues(typeof(SettingsGroup)).Length;
            Show((SettingsGroup)(((int)Group + step + count) % count));
        }

        public void Show(SettingsGroup group)
        {
            Group = group;
            controller.SetActive(IsOpen && Group == SettingsGroup.Controller);
            StandOn(-1);
        }

        void OnControllerSettingsChanged()
        {
            controller.SyncOverrides();
            Redraw();
        }

        internal void MoveRow(int step)
        {
            int count = PageRows + buttons.Count;
            if (count == 0) return;
            StandOn(row < 0 ? (step > 0 ? 0 : count - 1) : (row + step + count) % count);
        }

        internal void ChangeRow(int step)
        {
            if (row < 0) return;
            int button = row - PageRows;
            if (button < 0) rows[Group][row].Change(step);
            else if (step == 0) buttons[button].Change(0);
            // The buttons stand side by side: left and right only walk along them, and in Arabic they follow the eye.
            else StandOn(PageRows + Mathf.Clamp(button + (Loc.RightToLeft ? -step : step), 0, buttons.Count - 1));
        }

        int PageRows => rows.TryGetValue(Group, out var list) ? list.Count : 0;

        // Walking away from the quit button takes its question back.
        void StandOn(int next)
        {
            row = next;
            quit?.Reset();
            Redraw();
        }

        // ---- the controls ----

        internal void BindUi(VisualElement tree = null)
        {
            var document = GetComponent<UIDocument>();
            var root = tree ?? (document != null ? document.rootVisualElement : null);
            panel = root?.Q("settings-root");
            if (panel == null) return;
            foreach (SettingsGroup group in Enum.GetValues(typeof(SettingsGroup)))
            {
                rows[group] = new List<Row>();
                Click(GroupButton(group), () => Show(group));
            }

            Switch(SettingsGroup.Flight, "althold", () => GameSettings.AltitudeHoldOn, GameSettings.SetAltitudeHold);
            Switch(SettingsGroup.Flight, "acro", () => GameSettings.AcroAllowed, GameSettings.SetAcroAllowed);
            Choices(SettingsGroup.Flight, "wind", Winds, () => GameSettings.Wind, GameSettings.SetWind);
            Amount(SettingsGroup.Flight, "sensitivity", GameSettings.MinSensitivity, GameSettings.MaxSensitivity, () => GameSettings.Sensitivity, GameSettings.SetSensitivity);
            controller.BindUi(panel, (element, change) =>
                rows[SettingsGroup.Controller].Add(new Row { Element = element, Change = change }));
            Amount(SettingsGroup.Picture, "volume", 0f, 1f, () => GameSettings.Volume, GameSettings.SetVolume);
            Switch(SettingsGroup.Picture, "fullscreen", () => GameSettings.FullScreen, GameSettings.SetFullScreen);
            Choices(SettingsGroup.Picture, "quality", Qualities, () => GameSettings.Quality, GameSettings.SetQuality);
            foreach (var (name, language) in Languages)
            {
                Click(name, () => Loc.SetAndSave(language));
                rows[SettingsGroup.Language].Add(new Row { Element = panel.Q(name), Change = _ => Loc.SetAndSave(language) });
            }

            quit = new QuitButton(panel.Q<Button>("set-quit"), first: AskSurveyFirst);
            Click("set-defaults", GameSettings.ResetToDefaults);
            Click("set-hangar", BackToTheHangar);
            Click("set-resume", Close);
            buttons.Clear();
            if (InFlight) AddButton("set-quit", quit.Click); // the garage hides these two
            AddButton("set-defaults", GameSettings.ResetToDefaults);
            if (InFlight) AddButton("set-hangar", BackToTheHangar);
            AddButton("set-resume", Close);
        }

        // Many a lesson ends in the air; the survey is on the start screen.
        bool AskSurveyFirst()
        {
            var survey = SurveySession.Current;
            if (!survey.AskBeforeLeaving(ClassService.Shared)) return false;
            survey.Due = true;
            BackToTheHangar();
            return true;
        }

        void BackToTheHangar()
        {
            Close();
            LeaveForHangar();
        }

        void AddButton(string name, Action press) => buttons.Add(new Row { Element = panel.Q(name), Change = _ => press() });

        static readonly (string name, WindStrength value)[] Winds =
            { ("wind-off", WindStrength.Off), ("wind-light", WindStrength.Light), ("wind-strong", WindStrength.Strong) };
        static readonly (string name, PictureQuality value)[] Qualities =
            { ("quality-fast", PictureQuality.Fast), ("quality-balanced", PictureQuality.Balanced), ("quality-beautiful", PictureQuality.Beautiful) };
        static readonly (string name, Language value)[] Languages =
            { ("lang-tr", Language.Turkish), ("lang-en", Language.English), ("lang-ar", Language.Arabic) };

        static string GroupButton(SettingsGroup group) => "group-" + group.ToString().ToLowerInvariant();

        void Click(string name, Action action)
        {
            var button = panel.Q<Button>(name);
            button.focusable = false; // Enter and the arrow keys are read here, not by the focused control
            button.clicked += action;
        }

        void Switch(SettingsGroup group, string name, Func<bool> get, Action<bool> set)
        {
            var toggle = panel.Q<Toggle>("set-" + name);
            toggle.focusable = false;
            toggle.RegisterValueChangedCallback(e => set(e.newValue));
            AddRow(group, name, step => set(step == 0 ? !get() : step > 0));
        }

        void Amount(SettingsGroup group, string name, float low, float high, Func<float> get, Action<float> set)
        {
            var slider = panel.Q<Slider>("set-" + name);
            slider.focusable = false;
            slider.lowValue = low;
            slider.highValue = high;
            slider.RegisterValueChangedCallback(e => set(e.newValue));
            AddRow(group, name, step => set(Mathf.Clamp(Mathf.Round((get() + step * SliderStep) / SliderStep) * SliderStep, low, high)));
        }

        void Choices<T>(SettingsGroup group, string name, (string name, T value)[] choices, Func<T> get, Action<T> set)
        {
            foreach (var choice in choices) Click(choice.name, () => set(choice.value));
            AddRow(group, name, step =>
            {
                int now = Array.FindIndex(choices, c => EqualityComparer<T>.Default.Equals(c.value, get()));
                // In Arabic the choices stand from right to left, and the arrow keys follow the eye. Enter goes round.
                int next = step == 0 ? (now + 1) % choices.Length : Mathf.Clamp(now + (Loc.RightToLeft ? -step : step), 0, choices.Length - 1);
                set(choices[next].value);
            });
        }

        void AddRow(SettingsGroup group, string name, Action<int> change) =>
            rows[group].Add(new Row { Element = panel.Q("row-" + name), Change = change });

        // ---- showing ----

        void Redraw()
        {
            if (panel == null) return;
            panel.style.display = IsOpen ? DisplayStyle.Flex : DisplayStyle.None;
            if (!IsOpen) return;

            panel.Q("settings").EnableInClassList("is-in-garage", !InFlight);
            Text("settings-title", SettingsViewModel.Title);
            Text("settings-paused", SettingsViewModel.Paused);
            panel.Q("settings-paused").style.display = InFlight ? DisplayStyle.Flex : DisplayStyle.None;
            Text("settings-hint", SettingsViewModel.Hint);
            Text("label-althold", SettingsViewModel.AltitudeHold);
            Text("note-althold", SettingsViewModel.AltitudeHoldNote);
            Text("label-acro", SettingsViewModel.Acro);
            Text("note-acro", SettingsViewModel.AcroNote);
            Text("label-wind", SettingsViewModel.Wind);
            Text("label-volume", SettingsViewModel.Volume(GameSettings.Volume));
            Text("label-sensitivity", SettingsViewModel.Sensitivity(GameSettings.Sensitivity));
            Text("label-fullscreen", SettingsViewModel.FullScreen);
            Text("label-quality", SettingsViewModel.Quality);
            Text("note-quality", SettingsViewModel.QualityNote);
            Text("set-defaults", SettingsViewModel.Defaults);
            Text("set-hangar", SettingsViewModel.Hangar);
            Text("set-resume", SettingsViewModel.Resume(InFlight));
            quit.Redraw();

            foreach (SettingsGroup group in Enum.GetValues(typeof(SettingsGroup)))
            {
                var button = panel.Q<Button>(GroupButton(group));
                button.text = SettingsViewModel.Group(group);
                button.EnableInClassList("is-selected", group == Group);
                panel.Q("page-" + group.ToString().ToLowerInvariant()).EnableInClassList("is-shown", group == Group);
                for (int i = 0; i < rows[group].Count; i++)
                    rows[group][i].Element.EnableInClassList("is-current", group == Group && i == row);
            }
            for (int i = 0; i < buttons.Count; i++) buttons[i].Element.EnableInClassList("is-current", i == row - PageRows);

            panel.Q<Toggle>("set-althold").SetValueWithoutNotify(GameSettings.AltitudeHoldOn);
            panel.Q<Toggle>("set-acro").SetValueWithoutNotify(GameSettings.AcroAllowed);
            panel.Q<Toggle>("set-fullscreen").SetValueWithoutNotify(GameSettings.FullScreen);
            panel.Q<Slider>("set-volume").SetValueWithoutNotify(GameSettings.Volume);
            panel.Q<Slider>("set-sensitivity").SetValueWithoutNotify(GameSettings.Sensitivity);
            foreach (var (name, wind) in Winds) Choice(name, SettingsViewModel.WindChoice(wind), wind == GameSettings.Wind);
            foreach (var (name, quality) in Qualities) Choice(name, SettingsViewModel.QualityChoice(quality), quality == GameSettings.Quality);
            foreach (var (name, language) in Languages) Choice(name, Loc.NameOf(language), language == Loc.Current);

            var flight = Gamepad.current == null ? KeyList.Flight : KeyList.Flight.Append(KeyList.Gamepad);
            ShowKeys("keys-flight", SettingsViewModel.KeysInFlight, flight);
            ShowKeys("keys-workshop", SettingsViewModel.KeysInWorkshop, KeyList.Workshop);
            controller.Redraw();
        }

        void Text(string name, string text) => panel.Q<TextElement>(name).text = text;

        void Choice(string name, string text, bool selected)
        {
            Text(name, text);
            panel.Q(name).EnableInClassList("is-selected", selected);
        }

        void ShowKeys(string name, string title, IEnumerable<(string keys, string meaning)> list)
        {
            var column = panel.Q(name);
            column.Clear();
            var head = new Label(title);
            head.AddToClassList("keys-title");
            column.Add(head);
            foreach (var (keys, meaning) in list)
            {
                var line = new VisualElement();
                line.AddToClassList("keys-row");
                line.Add(new Label(keys) { name = "key" });
                line.Add(new Label(meaning) { name = "meaning" });
                column.Add(line);
            }
        }
    }
}
