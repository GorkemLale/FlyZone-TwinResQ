using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FlyZone.Core.Assistant;
using FlyZone.Core.Text;
using UnityEngine;

namespace FlyZone.UI.Learning
{
    /// <summary>One question of the survey: a sentence and how true it is, or a few answers to pick from.</summary>
    public sealed class SurveyQuestion
    {
        public readonly string Id;
        readonly string text;
        readonly (string Id, string Text)[] choices;

        public SurveyQuestion(string id, string text, params (string, string)[] choices) => (Id, this.text, this.choices) = (id, text, choices);

        /// <summary>Answered on <see cref="SurveyBank.Scale"/>.</summary>
        public bool IsRating => choices.Length == 0;
        public int Count => IsRating ? SurveyBank.Scale.Length : choices.Length;
        public string Shown => Loc.T(text);
        public string Label(int option) => Loc.T(IsRating ? SurveyBank.Scale[option] : choices[option].Text);

        /// <summary>The answer as the server counts it: 1 to 5, or the choice's id.</summary>
        public string Value(int option) => IsRating ? (option + 1).ToString(CultureInfo.InvariantCulture) : choices[option].Id;
    }

    /// <summary>What the learners are asked about the game. Buttons only: nobody can write a name into it.</summary>
    public static class SurveyBank
    {
        public static readonly string[] Scale = { "Not at all", "Not really", "So-so", "Yes", "Yes, a lot" };

        public static readonly SurveyQuestion[] Questions =
        {
            new SurveyQuestion("fun", "I enjoyed the game."),
            new SurveyQuestion("learned", "I learned what the parts of a drone do."),
            new SurveyQuestion("build", "Building the drone was easy."),
            new SurveyQuestion("fly", "Flying the drone was easy."),
            new SurveyQuestion("again", "I want to play again."),
            new SurveyQuestion("best", "What did you like most?", ("build", "Building the drone"), ("fly", "Flying"),
                ("search", "Finding the missing people"), ("quiz", "The quiz"), ("helper", "Asking the helper")),
            new SurveyQuestion("change", "What should we change first?", ("easier", "Make it easier"), ("harder", "Make it harder"),
                ("missions", "Add more missions"), ("faster", "Make it run faster"), ("nothing", "Nothing, it is good as it is")),
        };

        /// <summary>The questions as the server and the class panel read them (data/survey/questions.json).</summary>
        public static string Export()
        {
            var before = Loc.Current;
            try
            {
                string Quoted(string english) => QuizBank.Words(Loc.T(english));
                var rows = Questions.Select(q => QuizBank.Row(("id", AssistantRequest.Quote(q.Id)), QuizBank.InEachLanguage(() => QuizBank.Words(q.Shown)),
                    ("choices", q.IsRating ? null : "[" + string.Join(", ", Enumerable.Range(0, q.Count).Select(i =>
                        QuizBank.Row(("id", AssistantRequest.Quote(q.Value(i))), QuizBank.InEachLanguage(() => QuizBank.Words(q.Label(i)))))) + "]")));
                return "{\n  \"note\": \"Written by the game's EditMode test SurveyTests with UPDATE_ASSISTANT=1, from SurveyBank.Questions: do not edit by hand.\",\n" +
                    "  \"scale\": " + QuizBank.InEachLanguage(() => "[" + string.Join(", ", Scale.Select(Quoted)) + "]").value + ",\n" +
                    "  \"questions\": [\n    " + string.Join(",\n    ", rows) + "\n  ]\n}\n";
            }
            finally
            {
                Loc.Set(before);
            }
        }
    }

    /// <summary>
    /// One learner's way through the survey. It outlives the garage, so that a flight in between loses nothing; the next
    /// learner at the computer starts a new one.
    /// </summary>
    public sealed class SurveySession
    {
        readonly Dictionary<string, string> answers = new Dictionary<string, string>();

        static SurveySession current;
        static int turn;

        /// <summary>The survey of the learner who sits here now.</summary>
        public static SurveySession Current
        {
            get
            {
                if (current == null || turn != Learner.Turn) (current, turn) = (new SurveySession(), Learner.Turn);
                return current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Forget() => current = null;

        public int Index { get; private set; }
        public bool Finished => Index == SurveyBank.Questions.Length;
        public SurveyQuestion Question => Finished ? null : SurveyBank.Questions[Index];
        public IReadOnlyDictionary<string, string> Answers => answers;

        /// <summary>The learner has built, flown or done the quiz, so there is something to ask about.</summary>
        public bool Played { get; set; }
        /// <summary>The learner was on the way out when the survey opened.</summary>
        public bool Leaving { get; private set; }
        /// <summary>The flight was left for the survey: the garage opens with it.</summary>
        public bool Due { get; set; }
        /// <summary>Whether the sheet has arrived; null while it is on its way.</summary>
        public bool? Arrived { get; set; }

        /// <summary>Before leaving the game: true, once, if the learner should be asked for the survey first.</summary>
        public bool AskBeforeLeaving(ClassService service)
        {
            if (Leaving || Finished || !Played || !service.HasSurvey) return false;
            return Leaving = true;
        }

        public bool Picked(int option) => !Finished && answers.TryGetValue(Question.Id, out var value) && value == Question.Value(option);

        public bool Pick(int option)
        {
            if (Finished || option < 0 || option >= Question.Count) return false;
            answers[Question.Id] = Question.Value(option);
            return true;
        }

        /// <summary>On to the next question (1), answered or not, or back to the one before (-1).</summary>
        public bool Step(int by)
        {
            if (Finished || Index + by < 0) return false;
            Index += by;
            return true;
        }

        /// <summary>Everything was skipped: there is nothing to send, and the survey can still be answered.</summary>
        public void Restart() => Index = 0;
    }
}
