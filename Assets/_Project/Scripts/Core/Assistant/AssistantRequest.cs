using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;

namespace FlyZone.Core.Assistant
{
    /// <summary>
    /// The JSON the game sends to the helper (#203): which button was pressed and what it is about. The learner never
    /// types, so a request carries no free question. The server checks the same shape
    /// (web/netlify/functions/lib/contract.ts) and looks a part up by its id.
    /// </summary>
    public static class AssistantRequest
    {
        public const string Why = "why", Fix = "fix", About = "part", Quiz = "quiz";
        // The server's limits; longer texts are cut here rather than refused there.
        public const int QuestionLimit = 300, ChoiceLimit = 120, LessonLimit = 600;

        public static string Code(Language language) =>
            language == Language.Turkish ? "tr" : language == Language.Arabic ? "ar" : "en";

        /// <summary>Why the bench's findings matter (<see cref="Why"/>), or how to fix them (<see cref="Fix"/>).</summary>
        public static string Bench(string ask, IReadOnlyDictionary<string, string> build, IEnumerable<Finding> findings,
            Metrics metrics, Language language)
        {
            var slots = build.Where(pair => !string.IsNullOrEmpty(pair.Value)).OrderBy(pair => pair.Key, System.StringComparer.Ordinal)
                .Select(pair => (pair.Key, Text(pair.Value)));
            var found = findings.Select(f => Object(
                ("ruleId", Text(f.RuleId)), ("severity", Text(f.Severity)), ("message", Text(f.Message)),
                ("slots", List(f.Slots)), ("partIds", List(f.PartIds))));
            var numbers = Object(
                ("allUpWeightG", Number(metrics?.AllUpWeightG)), ("totalMaxThrustG", Number(metrics?.TotalMaxThrustG)),
                ("thrustToWeight", Number(metrics?.ThrustToWeight)), ("hoverThrottle", Number(metrics?.HoverThrottle)),
                ("flightTimeMin", Number(metrics?.FlightTimeMin)), ("payloadPowerW", Number(metrics?.PayloadPowerW)));
            return Object(("ask", Text(ask)), ("build", Object(slots.ToArray())), ("findings", "[" + string.Join(",", found) + "]"),
                ("metrics", numbers), ("language", Text(Code(language))));
        }

        /// <summary>What a part does: only its catalog id travels, the server reads the rest from the catalog.</summary>
        public static string Part(string id, Language language) =>
            Object(("ask", Text(About)), ("part", Text(id)), ("language", Text(Code(language))));

        /// <summary>An answered quiz question, in English, with the lesson that teaches it.</summary>
        public static string Question(string question, IReadOnlyList<string> choices, int answer, int? picked, string lesson,
            Language language) =>
            Object(("ask", Text(Quiz)), ("quiz", Object(
                    ("question", Text(Cut(question, QuestionLimit))),
                    ("choices", "[" + string.Join(",", choices.Select(c => Text(Cut(c, ChoiceLimit)))) + "]"),
                    ("answer", answer.ToString(CultureInfo.InvariantCulture)),
                    ("picked", picked.HasValue ? picked.Value.ToString(CultureInfo.InvariantCulture) : "null"),
                    ("lesson", string.IsNullOrWhiteSpace(lesson) ? null : Text(Cut(lesson, LessonLimit))))),
                ("language", Text(Code(language))));

        static string Cut(string text, int limit) => text.Length <= limit ? text : text.Substring(0, limit - 1) + "…";

        // A field whose value is null is left out.
        static string Object(params (string key, string value)[] fields) =>
            "{" + string.Join(",", fields.Where(f => f.value != null).Select(f => Text(f.key) + ":" + f.value)) + "}";

        static string List(IEnumerable<string> items) => "[" + string.Join(",", (items ?? Enumerable.Empty<string>()).Select(Text)) + "]";

        // JSON has no infinity: a value that is not a finite number is unknown.
        static string Number(double? value) =>
            value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value)
                ? value.Value.ToString("R", CultureInfo.InvariantCulture) : "null";

        internal static string Text(string text)
        {
            var json = new StringBuilder("\"");
            foreach (char c in text ?? "")
            {
                switch (c)
                {
                    case '"': json.Append("\\\""); break;
                    case '\\': json.Append("\\\\"); break;
                    case '\n': json.Append("\\n"); break;
                    case '\r': json.Append("\\r"); break;
                    case '\t': json.Append("\\t"); break;
                    default:
                        if (c < ' ' || c == '\u2028' || c == '\u2029') json.Append("\\u").Append(((int)c).ToString("x4"));
                        else json.Append(c);
                        break;
                }
            }
            return json.Append('"').ToString();
        }
    }
}
