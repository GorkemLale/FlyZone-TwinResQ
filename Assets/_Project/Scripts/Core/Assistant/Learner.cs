using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace FlyZone.Core.Assistant
{
    /// <summary>
    /// Who asks the helper (#213): the name and school number typed when the game opens. They go to our server with every
    /// question, which gives each learner a daily share and counts for the teacher; the AI never gets them. They live only
    /// until the game closes, because the next learner uses the same computer.
    /// </summary>
    public sealed class Learner
    {
        public enum Field { None, Name, Number, Code }

        const string CodeKey = "FlyZone.ClassCode";
        public const int NameLimit = 30, NumberLimit = 10, CodeLimit = 60;

        public string Name { get; private set; }
        public string Number { get; private set; }
        public string Code { get; private set; }

        /// <summary>The learner at this computer; null after "play without a name".</summary>
        public static Learner Current { get; private set; }

        /// <summary>The class code typed last on this computer: it is the same for the whole class.</summary>
        public static string SavedCode => GameSettings.Store.GetString(CodeKey, "");

        static bool asked;

        /// <summary>
        /// True where a class plays: a class code was typed on this computer, or the helper wanted to know who asks. Anywhere
        /// else a name is of no use, so the game does not ask for one.
        /// </summary>
        public static bool Wanted => asked || SavedCode.Length > 0;

        /// <summary>Wanted has become true.</summary>
        public static event Action Asked;

        /// <summary>The helper answers only with a name (AssistantProblem.NoName).</summary>
        internal static void Want()
        {
            asked = true;
            Asked?.Invoke();
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Forget() => (Current, asked, Asked) = (null, false, null);

        /// <summary>Takes what was typed; otherwise says which field is not right and changes nothing.</summary>
        public static Field SignIn(string name, string number, string code)
        {
            // The same rules as enrolled() in web/netlify/functions/lib/classroom.ts.
            name = Regex.Replace((name ?? "").Trim(), @"\s+", " ").Normalize();
            number = Digits((number ?? "").Trim());
            code = (code ?? "").Trim();
            if (name.Length < 2 || name.Length > NameLimit || !Regex.IsMatch(name, @"^\p{L}[\p{L}\p{M} .'’-]*$")) return Field.Name;
            if (!Regex.IsMatch(number, "^[0-9]{1," + NumberLimit + "}$")) return Field.Number;
            if (code.Length > CodeLimit || !code.Any(char.IsLetterOrDigit)) return Field.Code;
            Current = new Learner { Name = name, Number = number, Code = code };
            GameSettings.Store.SetString(CodeKey, code);
            GameSettings.Store.Save();
            return Field.None;
        }

        public static void SignOut() => Current = null;

        // An Arabic keyboard types ٠-٩.
        static string Digits(string text) =>
            new string(text.Select(c => char.IsDigit(c) ? (char)('0' + (int)char.GetNumericValue(c)) : c).ToArray());

        /// <summary>A request with the learner beside it; the request itself stays as it is, ids only.</summary>
        public string Sign(string request)
        {
            string learner = AssistantRequest.Object(("name", AssistantRequest.Quote(Name)), ("number", AssistantRequest.Quote(Number)),
                ("code", AssistantRequest.Quote(Code)));
            string body = request.Substring(0, request.LastIndexOf('}')).TrimEnd();
            return body + (body.EndsWith("{", StringComparison.Ordinal) ? "" : ",") + "\"learner\":" + learner + "}";
        }
    }
}
