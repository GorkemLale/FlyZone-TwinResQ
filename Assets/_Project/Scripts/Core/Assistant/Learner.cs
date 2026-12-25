using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace FlyZone.Core.Assistant
{
    /// <summary>
    /// Who plays (#213): the name and school number typed on the start screen. Signing in puts them on the class's list at
    /// our server (<see cref="ClassService"/>), and every question to the helper takes them along, which gives each learner a
    /// daily share; the AI never gets them. They live only until the game closes, because the next learner uses the same
    /// computer.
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

        /// <summary>A class plays on this computer: somebody has signed in here with its code.</summary>
        public static bool InClass => SavedCode.Length > 0;

        /// <summary>Counts the learners who sat down here, with or without a name: each has a survey of their own.</summary>
        public static int Turn { get; private set; }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Forget() => (Current, Turn) = (null, 0);

        /// <summary>Reads what was typed; otherwise says which field is not right.</summary>
        public static Field Read(string name, string number, string code, out Learner learner)
        {
            learner = null;
            // The same rules as enrolled() in web/netlify/functions/lib/classroom.ts.
            name = Regex.Replace((name ?? "").Trim(), @"\s+", " ").Normalize();
            number = Digits((number ?? "").Trim());
            code = (code ?? "").Trim();
            if (name.Length < 2 || name.Length > NameLimit || !Regex.IsMatch(name, @"^\p{L}[\p{L}\p{M} .'’-]*$")) return Field.Name;
            if (!Regex.IsMatch(number, "^[0-9]{1," + NumberLimit + "}$")) return Field.Number;
            if (code.Length > CodeLimit || !code.Any(char.IsLetterOrDigit)) return Field.Code;
            learner = new Learner { Name = name, Number = number, Code = code };
            return Field.None;
        }

        /// <summary>This learner plays now.</summary>
        public void SignIn()
        {
            (Current, Turn) = (this, Turn + 1);
            GameSettings.Store.SetString(CodeKey, Code);
            GameSettings.Store.Save();
        }

        /// <summary>Somebody plays without a name.</summary>
        public static void SignOut() => (Current, Turn) = (null, Turn + 1);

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
