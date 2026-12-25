using System;
using FlyZone.Core;
using FlyZone.Core.Assistant;
using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.UI.Learning;
using FlyZone.UI.Missions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Language = FlyZone.Core.Text.Language;

namespace FlyZone.UI.Hangar
{
    /// <summary>
    /// The first screen of the game, in front of the garage: build, fly now, settings, quit, and the languages. "Fly now" asks
    /// which flight: the choice takes the place of the menu. The screen comes by itself only once, when the game opens; later
    /// Esc in the garage's view from afar brings it back.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class StartScreenPresenter : MonoBehaviour
    {
        const long CurtainMs = 280;
        const float DoubleClickSeconds = .4f;

        [SerializeField] StartStage stage;
        [SerializeField] AssemblyBench bench;
        [SerializeField] SettingsPresenter settings;
        [SerializeField] QuizPresenter quiz;

        /// <summary>Starts the flight. Tests swap it, because the editor loads no scene outside Play mode.</summary>
        internal static Func<AssemblyBench, bool> TakeOff = bench => bench.FlyNow();

        static bool seen;

        static readonly (string name, Language value)[] Languages =
            { ("start-tr", Language.Turkish), ("start-en", Language.English), ("start-ar", Language.Arabic) };

        VisualElement root;
        readonly Button[] items = new Button[StartMenu.Items.Length], flights = new Button[StartMenu.Flights.Length];
        QuitButton quit;
        LearnerCard who;
        SurveyCard survey;
        bool leaving;
        float turnedAt = float.NegativeInfinity;

        public bool IsOpen { get; private set; }
        /// <summary>"Fly now" was pressed: the flights stand where the menu was.</summary>
        public bool ChoosesFlight { get; private set; }
        /// <summary>The line that Enter opens, in the menu or among the flights.</summary>
        public int Current { get; private set; }
        Button[] Lines => ChoosesFlight ? flights : items;

        public void Configure(StartStage behind, AssemblyBench target, SettingsPresenter settingsMenu, QuizPresenter quizCard = null) =>
            (stage, bench, settings, quiz) = (behind, target, settingsMenu, quizCard);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Forget() => seen = false;

        void OnEnable()
        {
            Bind(GetComponent<UIDocument>().rootVisualElement);
            Loc.Changed += Redraw;
            GameSettings.Changed += Redraw;
            bool first = !seen, surveyDue = SurveySession.Current.Due;
            if (first || surveyDue) Open();
            else Hide();
            if (surveyDue) survey.Open();
            else if (first && AssistantSettings.AsksWhoPlays(AssistantSettings.Endpoint)) who.Open();
            ClassService.Shared.CatchUp();
        }

        void OnDisable()
        {
            Loc.Changed -= Redraw;
            GameSettings.Changed -= Redraw;
            who.Close();
            survey.Close();
            Menus.Close(this);
            IsOpen = false;
        }

        internal void Bind(VisualElement tree)
        {
            root = tree.Q("start-root");
            root.Q("start-shade").style.backgroundImage = Shade();
            var list = root.Q("start-items");
            list.Clear();
            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                var item = items[i] = Line(list, StartMenu.Items[i].ToString(), i, large: i < 2);
                if (StartMenu.Items[i] == StartItem.Quit) quit = new QuitButton(item, item.Q<Label>("label"), AskSurveyFirst);
                else item.clicked += () => Click(index);
            }
            list = root.Q("start-flights");
            list.Clear();
            for (int i = 0; i < flights.Length; i++)
            {
                int index = i;
                flights[i] = Line(list, StartMenu.Flights[i]?.ToString() ?? "Back", i, large: StartMenu.Flights[i].HasValue);
                flights[i].clicked += () => Click(index);
            }
            who = new LearnerCard(root.Q("learner-card"), ClassService.Shared, Redraw);
            survey = new SurveyCard(root.Q("survey-card"), ClassService.Shared, Redraw);
            foreach (var (name, press) in new (string, Action)[] { ("start-who", AskWho), ("start-survey", OpenSurvey) })
            {
                var button = root.Q<Button>(name);
                button.focusable = false;
                button.clicked += press;
            }
            foreach (var (name, language) in Languages)
            {
                var button = root.Q<Button>(name);
                button.focusable = false;
                button.clicked += () => Loc.SetAndSave(language);
            }
        }

        // A line like a price tag: the key to press and what it opens, on a large one with a note under it.
        Button Line(VisualElement list, string name, int index, bool large)
        {
            var line = new Button { name = name, focusable = false };
            line.AddToClassList("start-item");
            line.EnableInClassList("is-small", !large);
            line.Add(new Label((index + 1).ToString()) { name = "number", pickingMode = PickingMode.Ignore });
            var words = new VisualElement { name = "words", pickingMode = PickingMode.Ignore };
            words.Add(new Label { name = "label", pickingMode = PickingMode.Ignore });
            if (large) words.Add(new Label { name = "note", pickingMode = PickingMode.Ignore });
            line.Add(words);
            line.RegisterCallback<PointerEnterEvent>(_ => Choose(index));
            list.Add(line);
            return line;
        }

        // The class's list is on the internet, beside the helper.
        bool CanSignIn => ClassService.Shared.SetUp && !survey.IsOpen;

        // The first learner on this computer, the next one, or a slip to put right.
        internal void AskWho()
        {
            if (!leaving && CanSignIn) who.Open();
        }

        bool CanAnswer => ClassService.Shared.HasSurvey && !SurveySession.Current.Finished && !who.IsOpen && !survey.IsOpen;

        internal void OpenSurvey()
        {
            if (!leaving && CanAnswer) survey.Open();
        }

        // A lesson ends here for most: whoever has played is asked once before the game closes.
        bool AskSurveyFirst()
        {
            if (!SurveySession.Current.AskBeforeLeaving(ClassService.Shared)) return false;
            survey.Open();
            return true;
        }

        public void Open()
        {
            if (IsOpen) return;
            seen = IsOpen = true;
            leaving = ChoosesFlight = false;
            Current = 0;
            Menus.Open(this);
            stage.Show();
            quit.Reset();
            root.style.display = DisplayStyle.Flex;
            root.RemoveFromClassList("is-leaving");
            CoverGarage(true);
            Redraw();
        }

        /// <summary>Into the garage: a short curtain covers the change from the finished drone to the learner's own.</summary>
        void Leave()
        {
            if (leaving) return;
            leaving = true;
            root.AddToClassList("is-leaving");
            root.schedule.Execute(() =>
            {
                stage.Hide();
                CoverGarage(false);
                root.RemoveFromClassList("is-leaving");
                root.Q("start-menu").style.display = root.Q("start-shade").style.display = root.Q("start-languages").style.display = DisplayStyle.None;
            }).StartingIn(CurtainMs);
            root.schedule.Execute(Hide).StartingIn(2 * CurtainMs);
        }

        internal void Hide()
        {
            stage.Hide();
            CoverGarage(false);
            IsOpen = leaving = false;
            Menus.Close(this);
            root.style.display = DisplayStyle.None;
            root.Q("start-menu").style.display = root.Q("start-shade").style.display = root.Q("start-languages").style.display = DisplayStyle.Flex;
        }

        // The garage's panel shares the screen: it goes away while the start screen shows (BenchPanel.uss).
        void CoverGarage(bool cover) => root.panel?.visualTree.EnableInClassList("start-open", cover);

        void Update()
        {
            root.EnableInClassList("is-behind", settings.IsOpen || quiz && quiz.IsOpen);
            var keys = Keyboard.current;
            if (keys == null || leaving) return;
            if (Menus.HasInput(survey)) survey.ReadKeys(keys);
            if (!Menus.HasInput(this)) return;
            if (keys.downArrowKey.wasPressedThisFrame) Choose(StartMenu.Step(Current, 1, Lines.Length));
            else if (keys.upArrowKey.wasPressedThisFrame) Choose(StartMenu.Step(Current, -1, Lines.Length));
            else if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) Activate(Current);
            else if (keys.lKey.wasPressedThisFrame) Loc.ToggleAndSave();
            else if (keys.nKey.wasPressedThisFrame) AskWho();
            else if (keys.aKey.wasPressedThisFrame) OpenSurvey();
            else if (keys.escapeKey.wasPressedThisFrame) Back();
            else
                for (int i = 0; i < Lines.Length; i++)
                    if (keys[Key.Digit1 + i].wasPressedThisFrame || keys[Key.Numpad1 + i].wasPressedThisFrame)
                    {
                        Activate(i);
                        return; // the lines may be others now
                    }
        }

        internal void Choose(int index)
        {
            if (Current != index) quit.Reset();
            Current = index;
            Redraw();
        }

        // The second click of a double click must not press what has just come into the place of the first.
        internal void Click(int index)
        {
            if (Time.unscaledTime - turnedAt > DoubleClickSeconds) Activate(index);
        }

        internal void Activate(int index)
        {
            if (leaving) return;
            Choose(index);
            if (ChoosesFlight)
            {
                if (StartMenu.Flights[index] is MissionChoice mission) Fly(mission);
                else Back();
                return;
            }
            var item = StartMenu.Items[index];
            if (item == StartItem.Build || item == StartItem.Quiz) SurveySession.Current.Played = true;
            switch (item)
            {
                case StartItem.Build: Leave(); break;
                case StartItem.Fly: Turn(true, (int)GameSettings.Mission); break; // the flight of last time is chosen already
                case StartItem.Quiz: if (quiz) quiz.Open(); break;
                case StartItem.Settings: settings.Open(); break;
                case StartItem.Quit: quit.Click(); break;
            }
        }

        void Fly(MissionChoice mission)
        {
            SurveySession.Current.Played = true;
            GameSettings.SetMission(mission);
            TakeOff(bench);
        }

        /// <summary>From the flights to the menu.</summary>
        internal void Back()
        {
            if (ChoosesFlight) Turn(false, (int)StartItem.Fly);
        }

        void Turn(bool toFlights, int line)
        {
            ChoosesFlight = toFlights;
            turnedAt = Time.unscaledTime;
            Choose(line);
        }

        void Redraw()
        {
            if (!IsOpen) return;
            root.EnableInClassList("is-choosing", ChoosesFlight);
            root.Q<Label>("start-tagline").text = ChoosesFlight ? StartMenu.WhichFlight : StartMenu.Tagline;
            root.Q<Label>("start-hint").text = ChoosesFlight ? StartMenu.FlightHint : StartMenu.Hint;
            root.Q("start-shade").style.scale = new Scale(new Vector3(Loc.RightToLeft ? -1 : 1, 1, 1));
            for (int i = 0; i < items.Length; i++)
            {
                var item = StartMenu.Items[i];
                if (item != StartItem.Quit) items[i].Q<Label>("label").text = StartMenu.Text(item);
                var note = items[i].Q<Label>("note");
                if (note != null) note.text = StartMenu.Note(item, bench.FlyBlocker == null);
                items[i].EnableInClassList("is-current", i == Current);
            }
            for (int i = 0; i < flights.Length; i++)
            {
                var flight = StartMenu.Flights[i];
                flights[i].Q<Label>("label").text = StartMenu.Text(flight);
                if (flight.HasValue) flights[i].Q<Label>("note").text = StartMenu.Note(flight.Value);
                flights[i].EnableInClassList("is-current", i == Current);
            }
            quit.Redraw();
            root.EnableInClassList("has-card", who.IsOpen || survey.IsOpen);
            who.Redraw();
            survey.Redraw();
            root.Q<Button>("start-who").text = LearnerText.Button(Learner.Current);
            root.Q("start-who").style.display = CanSignIn ? DisplayStyle.Flex : DisplayStyle.None;
            root.Q<Button>("start-survey").text = SurveyText.Button;
            root.Q("start-survey").style.display = CanAnswer ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var (name, language) in Languages)
                root.Q<Button>(name).EnableInClassList("is-selected", language == Loc.Current);
        }

        static Texture2D shade;

        // Dark behind the menu, clear over the drone.
        static Texture2D Shade()
        {
            if (shade) return shade;
            const int width = 256;
            shade = new Texture2D(width, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int x = 0; x < width; x++)
                shade.SetPixel(x, 0, new Color(.03f, .08f, .12f, .9f * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.18f, .68f, x / (width - 1f))))));
            shade.Apply();
            return shade;
        }
    }

    public enum StartItem
    {
        Build,
        Fly,
        Quiz,
        Settings,
        Quit,
    }

    /// <summary>What the start screen offers, in the player's language. Plain C#, so it is unit-tested.</summary>
    public static class StartMenu
    {
        public static readonly StartItem[] Items = (StartItem[])Enum.GetValues(typeof(StartItem));

        /// <summary>What "Fly now" offers: every mission in the order of <see cref="MissionChoice"/>, then null, the way back.</summary>
        public static readonly MissionChoice?[] Flights = { MissionChoice.Training, MissionChoice.SearchRescue, null };

        public static int Step(int from, int step, int lines) => (from + step + lines) % lines;

        public static string Tagline => Loc.T("Build a drone. Fly it. Find the missing people.");
        public static string Hint => Loc.Keys("↑ ↓  Choose     Enter  Open") + "     " + Loc.SwitchHint;
        public static string WhichFlight => Loc.T("Which flight do you want?");
        public static string FlightHint => Loc.Keys("↑ ↓  Choose     Enter  Fly     Esc  Back") + "     " + Loc.SwitchHint;

        public static string Text(MissionChoice? flight) =>
            flight is MissionChoice mission ? BenchPanelViewModel.MissionName(mission) : Loc.T("Back   (Esc)");

        public static string Note(MissionChoice flight) => Loc.T(flight == MissionChoice.SearchRescue
            ? "find the missing people with the camera"
            : "take off, fly through the gates, land");

        public static string Text(StartItem item) => item switch
        {
            StartItem.Build => Loc.T("Build your drone"),
            StartItem.Fly => Loc.T("Fly now"),
            StartItem.Quiz => Loc.T("Quiz"),
            StartItem.Settings => Loc.T("Settings"),
            _ => QuitButton.Text(false),
        };

        /// <summary>The small line under an item. "Fly now" takes the learner's own drone once it can fly.</summary>
        public static string Note(StartItem item, bool ownDroneFlies) => item switch
        {
            StartItem.Build => Loc.T("in the garage, part by part"),
            StartItem.Fly => ownDroneFlies ? Loc.T("with the drone you built") : Loc.T("with a ready-made drone"),
            _ => null,
        };
    }
}
