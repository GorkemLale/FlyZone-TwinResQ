using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using FlyZone.Core.Text;

namespace FlyZone.Core.Assistant
{
    /// <summary>
    /// The JSON the game sends to the helper (#203): which button was pressed and what it is about, by id only. The
    /// learner never types, and the game sends no text of its own: the server runs the rules on the build, reads a part
    /// from the catalog and a quiz question from data/quiz/bank.json (web/netlify/functions/lib/contract.ts).
    /// </summary>
    public static class AssistantRequest
    {
        public const string Why = "why", Fix = "fix", About = "part", Quiz = "quiz";

        public static string Code(Language language) =>
            language == Language.Turkish ? "tr" : language == Language.Arabic ? "ar" : "en";

        /// <summary>Why the bench's findings matter (<see cref="Why"/>), or how to fix them (<see cref="Fix"/>).</summary>
        public static string Bench(string ask, IReadOnlyDictionary<string, string> build, Language language)
        {
            var slots = build.Where(pair => !string.IsNullOrEmpty(pair.Value)).OrderBy(pair => pair.Key, System.StringComparer.Ordinal)
                .Select(pair => (pair.Key, Quote(pair.Value)));
            return Object(("ask", Quote(ask)), ("build", Object(slots.ToArray())), ("language", Quote(Code(language))));
        }

        /// <summary>What a part does, by its catalog id.</summary>
        public static string Part(string id, Language language) =>
            Object(("ask", Quote(About)), ("part", Quote(id)), ("language", Quote(Code(language))));

        /// <summary>An answered quiz question, by its id, and the answer the learner picked.</summary>
        public static string Question(string id, int? picked, int choiceCount, Language language) =>
            !picked.HasValue || picked.Value < 0 || picked.Value >= choiceCount ? null :
            Object(("ask", Quote(Quiz)), ("quiz", Object(("id", Quote(id)),
                    ("picked", picked.Value.ToString(CultureInfo.InvariantCulture)))),
                ("language", Quote(Code(language))));

        // A field whose value is null is left out.
        internal static string Object(params (string key, string value)[] fields) =>
            "{" + string.Join(",", fields.Where(f => f.value != null).Select(f => Quote(f.key) + ":" + f.value)) + "}";

        /// <summary>A JSON string.</summary>
        public static string Quote(string text)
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
