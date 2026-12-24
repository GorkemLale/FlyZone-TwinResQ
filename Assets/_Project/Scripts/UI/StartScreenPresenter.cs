using System;
using FlyZone.Core;
using FlyZone.Core.Assistant;
using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.UI.Missions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Language = FlyZone.Core.Text.Language;

namespace FlyZone.UI.Hangar
{
    /// <summary>
    /// The first screen of the game, in front of the garage: build, fly now, settings, quit, and the languages. It comes by
    /// itself only once, when the game opens; later Esc in the garage's view from afar brings it back.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class StartScreenPresenter : MonoBehaviour
    {
        const long CurtainMs = 280;

        [SerializeField] StartStage stage;
        [SerializeField] AssemblyBench bench;
        [SerializeField] SettingsPresenter settings;
        [SerializeField] QuizPresenter quiz;

        static bool seen;

        static readonly (string name, Language value)[] Languages =
            { ("start-tr", Language.Turkish), ("start-en", Language.English), ("start-ar", Language.Arabic) };

        VisualElement root;
        readonly Button[] items = new Button[StartMenu.Items.Length];
        QuitButton quit;
        LearnerCard who;
        bool leaving;

        public bool IsOpen { get; private set; }
        /// <summary>The item that Enter opens.</summary>
        public int Current { get; private set; }

        public void Configure(StartStage behind, AssemblyBench target, SettingsPresenter settingsMenu, QuizPresenter quizCard = null) =>
            (stage, bench, settings, quiz) = (behind, target, settingsMenu, quizCard);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Forget() => seen = false;

        void OnEnable()
        {
            Bind(GetComponent<UIDocument>().rootVisualElement);
            Loc.Changed += Redraw;
            GameSettings.Changed += Redraw;
            Learner.Asked += Redraw;
            if (seen) Hide();
            else
            {
                Open();
                if (AssistantSettings.AsksWhoPlays(AssistantSettings.Endpoint)) who.Open();
            }
        }

        void OnDisable()
        {
            Loc.Changed -= Redraw;
            GameSettings.Changed -= Redraw;
            Learner.Asked -= Redraw;
            who.Close();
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
                var item = items[i] = new Button { name = StartMenu.Items[i].ToString(), focusable = false };
                item.AddToClassList("start-item");
                item.EnableInClassList("is-small", i > 1);
                item.Add(new Label((i + 1).ToString()) { name = "number", pickingMode = PickingMode.Ignore });
                var words = new VisualElement { name = "words", pickingMode = PickingMode.Ignore };
                words.Add(new Label { name = "label", pickingMode = PickingMode.Ignore });
                if (i < 2) words.Add(new Label { name = "note", pickingMode = PickingMode.Ignore });
                item.Add(words);
                item.RegisterCallback<PointerEnterEvent>(_ => Choose(index));
                if (StartMenu.Items[i] == StartItem.Quit) quit = new QuitButton(item, words.Q<Label>("label"));
                else item.clicked += () => Activate(index);
                list.Add(item);
            }
            who = new LearnerCard(root.Q("learner-card"), Redraw);
            var whoPlays = root.Q<Button>("start-who");
            whoPlays.focusable = false;
            whoPlays.clicked += AskWho;
            foreach (var (name, language) in Languages)
            {
                var button = root.Q<Button>(name);
                button.focusable = false;
                button.clicked += () => Loc.SetAndSave(language);
            }
        }

        // Only a class with a helper needs names.
        static bool NamesCount => AssistantService.Shared.SetUp && Learner.Wanted;

        // The next learner at the same computer, or a slip to put right.
        internal void AskWho()
        {
            if (!leaving && NamesCount) who.Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            seen = IsOpen = true;
            leaving = false;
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
            if (keys == null || leaving || !Menus.HasInput(this)) return;
            if (keys.downArrowKey.wasPressedThisFrame) Choose(StartMenu.Step(Current, 1));
            else if (keys.upArrowKey.wasPressedThisFrame) Choose(StartMenu.Step(Current, -1));
            else if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) Activate(Current);
            else if (keys.lKey.wasPressedThisFrame) Loc.ToggleAndSave();
            else if (keys.nKey.wasPressedThisFrame) AskWho();
            else if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) Activate(0);
            else if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) Activate(1);
            else if (keys.digit3Key.wasPressedThisFrame || keys.numpad3Key.wasPressedThisFrame) Activate(2);
            else if (keys.digit4Key.wasPressedThisFrame || keys.numpad4Key.wasPressedThisFrame) Activate(3);
            else if (keys.digit5Key.wasPressedThisFrame || keys.numpad5Key.wasPressedThisFrame) Activate(4);
        }

        internal void Choose(int index)
        {
            if (Current != index) quit.Reset();
            Current = index;
            Redraw();
        }

        internal void Activate(int index)
        {
            if (leaving) return;
            Choose(index);
            switch (StartMenu.Items[index])
            {
                case StartItem.Build: Leave(); break;
                case StartItem.Fly: bench.FlyNow(); break;
                case StartItem.Quiz: if (quiz) quiz.Open(); break;
                case StartItem.Settings: settings.Open(); break;
                case StartItem.Quit: quit.Click(); break;
            }
        }

        void Redraw()
        {
            if (!IsOpen) return;
            root.Q<Label>("start-tagline").text = StartMenu.Tagline;
            root.Q<Label>("start-hint").text = StartMenu.Hint;
            root.Q("start-shade").style.scale = new Scale(new Vector3(Loc.RightToLeft ? -1 : 1, 1, 1));
            for (int i = 0; i < items.Length; i++)
            {
                var item = StartMenu.Items[i];
                if (item != StartItem.Quit) items[i].Q<Label>("label").text = StartMenu.Text(item);
                var note = items[i].Q<Label>("note");
                if (note != null) note.text = StartMenu.Note(item, bench.FlyBlocker == null);
                items[i].EnableInClassList("is-current", i == Current);
            }
            quit.Redraw();
            root.EnableInClassList("is-asking-who", who.IsOpen);
            who.Redraw();
            root.Q<Button>("start-who").text = LearnerText.Button(Learner.Current);
            root.Q("start-who").style.display = NamesCount ? DisplayStyle.Flex : DisplayStyle.None;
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

        public static int Step(int from, int step) => (from + step + Items.Length) % Items.Length;

        public static string Tagline => Loc.T("Build a drone. Fly it. Find the missing people.");
        public static string Hint => Loc.Keys("↑ ↓  Choose     Enter  Open") + "     " + Loc.SwitchHint;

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
