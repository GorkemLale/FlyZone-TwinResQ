using System;
using System.Collections.Generic;
using System.Linq;
using FlyZone.Core.Assistant;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.UI.Learning
{
    /// <summary>The helper's words, in the player's language. Plain C#, so it is unit-tested (#203).</summary>
    public static class AssistantText
    {
        public static string Heading => Loc.T("ASK THE HELPER");
        public static string Why => Loc.T("Why does it matter?");
        public static string Fix => Loc.T("How do I fix it?");
        public static string Part => Loc.T("What does this part do?");
        public static string Quiz => Loc.T("Ask the helper why   (H)");
        public static string Thinking => Loc.T("The helper is thinking…");
        /// <summary>The same words with one, two or three dots; the rest are there but unseen, so the line does not jump.</summary>
        public static string Waiting(int beat)
        {
            int dots = (beat + 2) % 3 + 1;
            return Thinking.TrimEnd('…') + new string('.', dots) + new string('\u2008', 3 - dots);
        }
        /// <summary>Under every answer: an AI wrote it, and the game's own checks decide.</summary>
        public static string Note => Loc.T("An AI wrote this answer and it can be wrong. The game's checks decide.");

        public static string Problem(AssistantProblem problem) => problem switch
        {
            AssistantProblem.NotSetUp => Loc.T("The helper is not set up on this computer. Everything else works without it."),
            AssistantProblem.Offline => Loc.T("The helper needs the internet and cannot be reached. Everything else works without it."),
            AssistantProblem.NotRunning => Loc.T("The helper of this computer is not running. Everything else works without it."),
            AssistantProblem.Busy => Loc.T("The helper has had many questions. Ask again in a minute."),
            AssistantProblem.NoName => Loc.T("The helper wants to know who asks. Write your name on the start screen (key N)."),
            AssistantProblem.WrongCode => Loc.T("The class code is not right. Correct it on the start screen (key N)."),
            AssistantProblem.UsedUp => Loc.T("You have had all your answers for today. Tomorrow you can ask again. Everything else works."),
            _ => Loc.T("The helper could not answer this time. Try again later."),
        };

        /// <summary>A part the helper suggests, under its game name.</summary>
        public static string Suggestion(string name, string reason) => Loc.Isolate(name) + " — " + reason;

        /// <summary>The bench asks the helper only about something to put right: an error or a warning.</summary>
        public static bool Worth(IEnumerable<Finding> findings) => findings != null && findings.Any(f => f.Severity != "info");
    }

    /// <summary>
    /// The helper under a card (#203): buttons only, so the learner never types and the helper keeps to the game. An answer
    /// belongs to what it was asked about; when that changes (<see cref="About"/>), the answer goes.
    /// </summary>
    public sealed class AssistantBox
    {
        public readonly VisualElement Root = new VisualElement { name = "assistant" };
        readonly AssistantService service;
        readonly Func<string, string> partName;
        readonly (Func<string> label, Func<string> request)[] asks;
        readonly List<Button> buttons = new List<Button>();
        readonly Label title, answer, note;
        readonly VisualElement suggestions;
        readonly IVisualElementScheduledItem pulse;
        string context;
        int asked, beat;

        const long PulseMs = 450;

        /// <param name="partName">The game name of a catalog part, for the suggestions.</param>
        /// <param name="focusable">False where the keyboard belongs to the screen (the quiz's Enter and 1–4).</param>
        /// <param name="scroll">The answer scrolls in its own box, where the screen around it cannot (the quiz card).</param>
        public AssistantBox(AssistantService service, Func<string, string> partName, bool focusable, bool scroll,
            params (Func<string> label, Func<string> request)[] asks)
        {
            (this.service, this.partName, this.asks) = (service, partName, asks);
            Root.Add(title = new Label { name = "assistant-title" });
            var row = new VisualElement { name = "assistant-buttons" };
            foreach (var ask in asks)
            {
                var button = new Button(() => Ask(ask.request())) { focusable = focusable };
                button.AddToClassList("assistant-button");
                row.Add(button);
                buttons.Add(button);
            }
            Root.Add(row);
            VisualElement words = Root;
            if (scroll) Root.Add(words = new ScrollView(ScrollViewMode.Vertical) { name = "assistant-scroll" });
            // The model's words are shown as they are: no rich text, so no link and no hidden name.
            words.Add(answer = new Label { name = "assistant-answer", enableRichText = false });
            words.Add(suggestions = new VisualElement { name = "assistant-suggestions" });
            words.Add(note = new Label { name = "assistant-note", enableRichText = false });
            pulse = Root.schedule.Execute(Pulse).Every(PulseMs);
            Relabel();
            Clear();
            if (Ready) return;
            title.style.display = DisplayStyle.None;
            foreach (var button in buttons) button.style.display = DisplayStyle.None;
        }

        /// <summary>
        /// False while no address is set: then the game does not offer the helper. In a class without one, every learner
        /// would press a button that only says it does not work.
        /// </summary>
        public bool Ready => service.SetUp;

        /// <summary>Shows the box where it is wanted, if there is a helper to ask.</summary>
        public void Show(bool wanted) => Root.style.display = wanted && Ready ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>The answer shown, or the reason there is none; empty before a press.</summary>
        public string Shown => answer.text;
        public bool Busy { get; private set; }

        // Put the helper immediately before its choice in tab order, beside it on screen.
        // Both controls preview the same shelf part. The question never depends on the last hover.
        internal AssistantBox ForChoice(Button choice, string id, Action<string> lookAt)
        {
            var box = new AssistantBox(service, _ => null, true, false,
                (() => AssistantText.Part, () => AssistantRequest.Part(id, Loc.Current)));
            var row = box.Root.Q("assistant-buttons");
            row.Add(choice);
            row.RegisterCallback<PointerEnterEvent>(_ => lookAt(id));
            row.RegisterCallback<FocusInEvent>(_ => lookAt(id));
            row.RegisterCallback<FocusOutEvent>(e =>
            {
                if (!(e.relatedTarget is VisualElement next && row.Contains(next))) lookAt(null);
            });
            return box;
        }

        /// <summary>What the answers are about, in the player's language: a new key takes the old answer away.</summary>
        public void About(string key)
        {
            if (key == context) return;
            context = key;
            Clear();
        }

        public void Relabel()
        {
            title.text = AssistantText.Heading;
            for (int i = 0; i < buttons.Count; i++) buttons[i].text = asks[i].label();
            note.text = AssistantText.Note;
        }

        /// <summary>Presses the button at <paramref name="index"/>, as a click does.</summary>
        public void Press(int index) => Ask(asks[index].request());

        void Clear()
        {
            asked++;
            SetBusy(false);
            Say("", problem: false);
            suggestions.Clear();
            note.style.display = DisplayStyle.None;
        }

        void Ask(string request)
        {
            if (Busy || request == null || !Ready) return;
            int token = ++asked;
            suggestions.Clear();
            note.style.display = DisplayStyle.None;
            SetBusy(true);
            Say(AssistantText.Thinking, problem: false);
            Reveal();
            service.Ask(request, (reply, problem) =>
            {
                if (token != asked) return; // Asked about something that is no longer on the screen.
                SetBusy(false);
                if (reply == null)
                {
                    Say(AssistantText.Problem(problem), problem: true);
                    Reveal();
                    return;
                }
                Say(reply.Answer, problem: false);
                foreach (var (id, reason) in reply.Suggestions)
                {
                    var name = partName(id);
                    if (!string.IsNullOrEmpty(name)) suggestions.Add(new Label(AssistantText.Suggestion(name, reason)) { enableRichText = false });
                }
                note.style.display = DisplayStyle.Flex;
                Reveal();
            });
        }

        // The words come in below the buttons: the list around them scrolls there, their start first, once they are laid out.
        void Reveal()
        {
            var scroll = answer.GetFirstAncestorOfType<ScrollView>();
            if (scroll == null) return;
            Root.schedule.Execute(() => ShowStart(scroll)).ExecuteLater(30);
        }

        internal void ShowStart(ScrollView scroll)
        {
            scroll.ScrollTo(note.resolvedStyle.display == DisplayStyle.Flex ? note : answer);
            scroll.ScrollTo(answer);
            // An answer taller than the list: ScrollTo leaves its end or its middle on the screen.
            float above = scroll.contentViewport.worldBound.yMin - answer.worldBound.yMin;
            if (above > 0f) scroll.scrollOffset -= new Vector2(0f, above);
        }

        void SetBusy(bool busy)
        {
            Busy = busy;
            beat = 0;
            Root.EnableInClassList("is-lit", busy);
            if (busy) pulse.Resume();
            else pulse.Pause();
            foreach (var button in buttons) button.SetEnabled(!busy);
        }

        // A small model needs a few seconds: the dots walk and the edge glows, so nobody takes the wait for a frozen game.
        internal void Pulse()
        {
            if (!Busy) return;
            beat++;
            Root.EnableInClassList("is-lit", beat % 2 == 0);
            answer.text = AssistantText.Waiting(beat);
        }

        void Say(string text, bool problem)
        {
            answer.text = text;
            answer.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            answer.EnableInClassList("is-problem", problem);
        }
    }
}
