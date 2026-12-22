using System;
using System.Globalization;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Assistant;
using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.UI.Learning;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlyZone.UI.Hangar
{
    /// <summary>
    /// The quiz (#201), opened from the start screen for now; later it will follow the missions. One question at a time:
    /// the learner picks an answer (a click or 1–4), sees whether it was right, why, and where the garage teaches it; the
    /// part the question is about turns beside the card.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class QuizPresenter : MonoBehaviour
    {
        [SerializeField] AssemblyBench bench;
        [SerializeField] QuizStage stage;

        VisualElement root;
        Button[] options = new Button[0];
        QuizSession session;
        AssistantBox assistant;
        int questionsShown;
        bool pictured;

        public bool IsOpen { get; private set; }
        internal QuizSession Session => session;
        /// <summary>The helper under the explanation (#203).</summary>
        internal AssistantBox Assistant => assistant;

        public void Configure(AssemblyBench source, QuizStage picture) => (bench, stage) = (source, picture);

        void OnEnable()
        {
            Bind(GetComponent<UIDocument>().rootVisualElement);
            Loc.Changed += Redraw;
        }

        void OnDisable()
        {
            Loc.Changed -= Redraw;
            if (IsOpen) Close();
        }

        internal void Bind(VisualElement tree)
        {
            root = tree.Q("quiz-root");
            root.Q<Button>("quiz-next").clicked += Next;
            root.Q<Button>("quiz-back").clicked += Close;
            foreach (var button in new[] { root.Q<Button>("quiz-next"), root.Q<Button>("quiz-back") }) button.focusable = false;
            AddAssistant(AssistantService.Shared);
            root.style.display = DisplayStyle.None;
        }

        // After an answer: the helper says why the right one is right, beside the card. Its button never takes the
        // keyboard (H asks).
        internal void AddAssistant(AssistantService service)
        {
            assistant?.Root.RemoveFromHierarchy();
            assistant = new AssistantBox(service, _ => null, false, true, (() => AssistantText.Quiz, Request));
            root.Q("quiz-side").Add(assistant.Root);
        }

        // The question as the helper reads it: in English, with the lesson that teaches it.
        string Request()
        {
            var question = session?.Current;
            if (question == null || session.Picked == null) return null;
            return AssistantRequest.Question(English(question.Prompt, question.Args),
                question.Options.Select(o => English(o.Text, o.Args)).ToArray(), question.Answer, session.Picked,
                Lessons.Get(question.Lesson)?.Text, Loc.Current);
        }

        static string English(string format, object[] args) => string.Format(CultureInfo.InvariantCulture, format, args);

        public void Open()
        {
            if (IsOpen) return;
            session = NewRound();
            IsOpen = true;
            Menus.Open(this);
            // Nothing behind the quiz keeps the keyboard focus (a garage button would take Enter).
            root.panel?.focusController?.focusedElement?.Blur();
            root.style.display = DisplayStyle.Flex;
            Show();
        }

        // Ten questions from the whole bank, a different draw each time.
        QuizSession NewRound() => new QuizSession(QuizBank.Draw(QuizBank.Build(bench.Catalog), QuizBank.RoundSize, Environment.TickCount + rounds++));

        int rounds;

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Menus.Close(this);
            if (stage) stage.Clear();
            root.style.display = DisplayStyle.None;
        }

        internal void Pick(int option)
        {
            if (session == null || !session.Pick(option)) return;
            Redraw();
        }

        /// <summary>On to the next question once this one is answered; at the end, the quiz again.</summary>
        internal void Next()
        {
            if (session == null) return;
            if (session.Finished) session = NewRound();
            else if (!session.Next()) return;
            Show();
        }

        // A new question: its answers, and its part beside it.
        void Show()
        {
            questionsShown++;
            var list = root.Q("quiz-options");
            list.Clear();
            var question = session.Current;
            options = new Button[question?.Options.Length ?? 0];
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var button = options[i] = new Button(() => Pick(index)) { focusable = false };
                button.AddToClassList("quiz-option");
                button.Add(new Label((i + 1).ToString()) { name = "number", pickingMode = PickingMode.Ignore });
                button.Add(new Label { name = "answer", pickingMode = PickingMode.Ignore });
                list.Add(button);
            }
            pictured = question != null && question.Visual && stage && stage.Show(question.Slot, question.PartId);
            if (!pictured && stage) stage.Clear();
            foreach (var name in new[] { "quiz-picture", "quiz-part" })
                root.Q(name).style.display = pictured ? DisplayStyle.Flex : DisplayStyle.None;
            if (pictured) root.Q("quiz-picture").style.backgroundImage = Background.FromRenderTexture(stage.Picture);
            Redraw();
        }

        void Redraw()
        {
            if (!IsOpen || session == null) return;
            var question = session.Current;
            bool answered = session.Picked != null, finished = session.Finished;
            root.EnableInClassList("is-finished", finished);
            root.EnableInClassList("is-wrong", answered && !session.Right);
            root.Q<Label>("quiz-title").text = QuizText.Title;
            root.Q<Label>("quiz-count").text = finished ? "" : QuizText.Count(session.Index, session.Count);
            float done = session.Count == 0 ? 1 : (session.Index + (answered ? 1 : 0)) / (float)session.Count;
            root.Q("quiz-progress-fill").style.width = Length.Percent(100 * done);
            var lesson = question != null ? Lessons.Get(question.Lesson) : null;
            root.Q<Label>("quiz-topic").text = lesson != null ? Loc.T(lesson.Title) : "";
            root.Q<Label>("quiz-prompt").text = finished ? QuizText.Score(session.Score, session.Count) : question.Shown;
            for (int i = 0; i < options.Length; i++)
            {
                options[i].Q<Label>("answer").text = question.Options[i].Shown;
                options[i].EnableInClassList("is-right", answered && i == question.Answer);
                options[i].EnableInClassList("is-wrong", answered && i == session.Picked && !session.Right);
            }
            var feedback = root.Q("quiz-feedback");
            feedback.style.display = answered ? DisplayStyle.Flex : DisplayStyle.None;
            if (answered)
            {
                root.Q<Label>("quiz-verdict").text = QuizText.Verdict(session.Right);
                root.Q<Label>("quiz-explain").text = lesson != null ? Loc.T(lesson.Text) : "";
                root.Q<Label>("quiz-where").text = lesson != null ? Lessons.Where(lesson) : "";
            }
            // Beside the card, under the picture: the card itself has no room left below the explanation.
            root.Q("quiz-side").style.display = pictured || answered ? DisplayStyle.Flex : DisplayStyle.None;
            assistant.Root.style.display = answered ? DisplayStyle.Flex : DisplayStyle.None;
            assistant.Relabel();
            assistant.About(questionsShown + "/" + Loc.Current);
            var next = root.Q<Button>("quiz-next");
            next.style.display = answered || finished ? DisplayStyle.Flex : DisplayStyle.None;
            next.text = QuizText.NextButton(finished, session.Index + 1 >= session.Count);
            root.Q<Button>("quiz-back").text = QuizText.Back;
            root.Q<Label>("quiz-hint").text = QuizText.Hint(answered || finished) + "     " + Loc.SwitchHint;
            if (question != null && question.Visual && stage && stage.ShownId == question.PartId)
                root.Q<Label>("quiz-part").text = QuizText.PartName(bench.Catalog, question.PartId);
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (!IsOpen || keys == null || !Menus.HasInput(this)) return;
            if (keys.escapeKey.wasPressedThisFrame) Close();
            else if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) Next();
            else if (keys.lKey.wasPressedThisFrame) Loc.ToggleAndSave();
            else if (keys.hKey.wasPressedThisFrame && session?.Picked != null) assistant.Press(0);
            else if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) Pick(0);
            else if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) Pick(1);
            else if (keys.digit3Key.wasPressedThisFrame || keys.numpad3Key.wasPressedThisFrame) Pick(2);
            else if (keys.digit4Key.wasPressedThisFrame || keys.numpad4Key.wasPressedThisFrame) Pick(3);
        }
    }

    /// <summary>The quiz's words, in the player's language. Plain C#, so it is unit-tested.</summary>
    public static class QuizText
    {
        public static string Title => Loc.T("QUIZ");
        public static string Count(int index, int count) => Loc.F("Question {0} of {1}", index + 1, count);
        public static string Verdict(bool right) => Loc.T(right ? "Right!" : "Not quite.");
        public static string Score(int score, int count) => Loc.F("You got {0} of {1} right.", score, count);
        public static string NextButton(bool finished, bool last) => Loc.T(finished ? "Again   (Enter)" : last ? "See the score   (Enter)" : "Next question   (Enter)");
        public static string Back => Loc.T("Back   (Esc)");
        public static string Hint(bool answered) => Loc.T(answered ? "Enter  Next     H  Helper     Esc  Back" : "1–4  Answer     Esc  Back");

        public static string PartName(Core.Rules.Catalog catalog, string id)
        {
            foreach (var part in catalog.Parts)
                if (part.Id == id) return part.Name;
            return "";
        }
    }
}
