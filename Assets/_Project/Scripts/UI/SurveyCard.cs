using System;
using FlyZone.Core;
using FlyZone.Core.Assistant;
using FlyZone.Core.Text;
using FlyZone.UI.Learning;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FlyZone.UI.Hangar
{
    /// <summary>The survey's words around its questions, in the player's language. Plain C#, so it is unit-tested.</summary>
    public static class SurveyText
    {
        /// <summary>The button on the start screen.</summary>
        public static string Button => Loc.T("Survey") + "   (A)";
        public static string Title => Loc.T("How was the game?");
        public static string Thanks => Loc.T("Thank you!");
        public static string Count(int index) => Loc.F("Question {0} of {1}", index + 1, SurveyBank.Questions.Length);
        public static string Ask(bool rating) => rating ? Loc.T("How true is this for you?") : Loc.T("Choose one.");
        /// <summary>What a child has to know before the first answer.</summary>
        public static string Note => Loc.T("Your answers are sent without your name.");
        // The arrow keys follow the eye: in Arabic the next question comes from the left.
        static (string back, string on) Arrows => Loc.RightToLeft ? ("→", "←") : ("←", "→");
        public static string Back => Loc.F("Back   ({0})", Arrows.back);
        public static string Forward(bool answered) => Loc.F(answered ? "Next   ({0})" : "Skip   ({0})", Arrows.on);
        public static string Close => Loc.T("Close   (Esc)");
        public static string Quit(bool finished) => QuitButton.Text(false) + (finished ? "   (Enter)" : "");
        public static string Sent(bool? arrived) => arrived == null ? Loc.T("Your answers are on their way…")
            : arrived.Value ? Loc.T("Your answers have arrived.") : Loc.T("Your answers could not be sent just now. The game sends them later.");
    }

    /// <summary>A face for an answer on the survey's scale, from sad (0) to very happy (4), drawn with Painter2D.</summary>
    public sealed class SurveyFace : VisualElement
    {
        static readonly Color Skin = new Color32(0xf5, 0xb4, 0x00, 0xff), Ink = new Color32(0x14, 0x20, 0x2a, 0xff);
        readonly int mood;

        public SurveyFace(int mood)
        {
            this.mood = mood;
            pickingMode = PickingMode.Ignore;
            AddToClassList("survey-face");
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            Rect box = contentRect;
            float radius = Mathf.Min(box.width, box.height) / 2;
            if (radius <= 1f) return;
            Vector2 At(float x, float y) => box.center + new Vector2(x, y) * radius;
            var pen = context.painter2D;
            void Dot(Vector2 centre, float size, Color color)
            {
                pen.fillColor = color;
                pen.BeginPath();
                pen.Arc(centre, size, 0f, 360f);
                pen.Fill();
            }
            Dot(At(0, 0), radius, Skin);
            Dot(At(-.34f, -.22f), radius * .11f, Ink);
            Dot(At(.34f, -.22f), radius * .11f, Ink);

            pen.BeginPath();
            if (mood == 4)
            {
                pen.Arc(At(0, .12f), radius * .48f, 0f, 180f); // an open smile
                pen.ClosePath();
                pen.Fill();
                return;
            }
            // Screen y grows downwards: a smile hangs below its corners.
            float smile = (mood - 2) * .3f;
            pen.MoveTo(At(-.45f, .36f - smile * .35f));
            pen.QuadraticCurveTo(At(0, .36f + smile), At(.45f, .36f - smile * .35f));
            pen.strokeColor = Ink;
            pen.lineWidth = radius * .11f;
            pen.lineCap = LineCap.Round;
            pen.Stroke();
        }
    }

    /// <summary>
    /// The survey in front of the start screen: one question at a time, answered with a click or a number key. The sheet
    /// goes to the class panel without a name. It can be left at any time, and answers picked so far stay.
    /// </summary>
    public sealed class SurveyCard
    {
        /// <summary>The picked answer stays in sight for a moment, and a double click does not answer the next question too.</summary>
        const long PauseMs = 350;

        readonly VisualElement root;
        readonly ClassService service;
        readonly Action changed;
        Button[] options = Array.Empty<Button>();
        SurveySession session;
        IVisualElementScheduledItem next;

        public bool IsOpen { get; private set; }

        public SurveyCard(VisualElement root, ClassService service, Action changed)
        {
            (this.root, this.service, this.changed) = (root, service, changed);
            foreach (var (name, press) in new (string, Action)[]
                         { ("survey-back", () => Step(-1)), ("survey-next", () => Step(1)), ("survey-close", Close), ("survey-quit", GameExit.Quit) })
            {
                var button = root.Q<Button>(name);
                button.focusable = false; // the keys are read in ReadKeys
                button.clicked += press;
            }
            root.style.display = DisplayStyle.None;
        }

        public void Open()
        {
            session = SurveySession.Current;
            session.Due = false;
            if (IsOpen) return;
            IsOpen = true;
            Menus.Open(this);
            root.panel?.focusController?.focusedElement?.Blur();
            root.style.display = DisplayStyle.Flex;
            Show();
            changed();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Settle();
            Menus.Close(this);
            root.style.display = DisplayStyle.None;
            changed();
        }

        internal void Pick(int option)
        {
            if (next != null || !session.Pick(option)) return;
            next = root.schedule.Execute(Forward);
            next.ExecuteLater(PauseMs);
            Redraw();
        }

        // A button or an arrow key; not while a picked answer is still in sight.
        internal void Step(int by)
        {
            if (next != null) return;
            if (by > 0) Forward();
            else if (session.Step(by)) Show();
        }

        /// <summary>The next question; after the last one the sheet goes out.</summary>
        internal void Forward()
        {
            Settle();
            if (!session.Step(1)) return;
            if (session.Finished)
            {
                if (session.Answers.Count == 0)
                {
                    session.Restart();
                    Close();
                    return;
                }
                var sent = session;
                service.SendSurvey(sent.Answers, arrived => { sent.Arrived = arrived; Redraw(); });
            }
            Show();
        }

        void Settle()
        {
            next?.Pause();
            next = null;
        }

        /// <summary>The start screen calls this while the survey is on top.</summary>
        public void ReadKeys(Keyboard keys)
        {
            bool left = keys.leftArrowKey.wasPressedThisFrame, right = keys.rightArrowKey.wasPressedThisFrame;
            if (keys.escapeKey.wasPressedThisFrame) Close();
            else if (keys.lKey.wasPressedThisFrame) Loc.ToggleAndSave();
            else if (left || right) Step(right != Loc.RightToLeft ? 1 : -1);
            else if (session.Finished && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame))
            {
                if (session.Leaving) GameExit.Quit();
                else Close();
            }
            else
                for (int i = 0; i < options.Length; i++)
                    if (keys[Key.Digit1 + i].wasPressedThisFrame || keys[Key.Numpad1 + i].wasPressedThisFrame) Pick(i);
        }

        // A new question and its answers.
        void Show()
        {
            var list = root.Q("survey-options");
            list.Clear();
            var question = session.Question;
            options = new Button[question?.Count ?? 0];
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var button = options[i] = new Button(() => Pick(index)) { focusable = false };
                button.AddToClassList(question.IsRating ? "survey-rating" : "survey-choice");
                if (question.IsRating) button.Add(new SurveyFace(i));
                button.Add(new Label((i + 1).ToString()) { name = "number", pickingMode = PickingMode.Ignore });
                button.Add(new Label { name = "answer", pickingMode = PickingMode.Ignore });
                list.Add(button);
            }
            list.EnableInClassList("is-scale", question != null && question.IsRating);
            Redraw();
        }

        public void Redraw()
        {
            if (!IsOpen) return;
            var question = session.Question;
            bool finished = session.Finished;
            root.EnableInClassList("is-finished", finished);
            Say("survey-title", SurveyText.Title);
            Say("survey-count", finished ? "" : SurveyText.Count(session.Index));
            root.Q("survey-progress-fill").style.width = Length.Percent(100f * session.Index / SurveyBank.Questions.Length);
            Say("survey-ask", finished ? "" : SurveyText.Ask(question.IsRating));
            Say("survey-question", finished ? SurveyText.Thanks : question.Shown);
            Say("survey-note", finished ? SurveyText.Sent(session.Arrived) : SurveyText.Note);
            bool answered = false;
            for (int i = 0; i < options.Length; i++)
            {
                options[i].Q<Label>("answer").text = question.Label(i);
                options[i].EnableInClassList("is-picked", session.Picked(i));
                answered |= session.Picked(i);
            }
            Offer("survey-back", SurveyText.Back, !finished && session.Index > 0);
            Offer("survey-next", SurveyText.Forward(answered), !finished);
            Offer("survey-close", SurveyText.Close, true);
            Offer("survey-quit", SurveyText.Quit(finished), session.Leaving);
        }

        void Say(string name, string text) => root.Q<Label>(name).text = text;

        void Offer(string name, string text, bool shown)
        {
            var button = root.Q<Button>(name);
            button.text = text;
            button.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
