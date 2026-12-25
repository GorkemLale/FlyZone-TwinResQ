using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FlyZone.Core.Rules;
using UnityEngine;

namespace FlyZone.Core.Assistant
{
    /// <summary>The helper's answer: a few sentences, and catalog parts that would help (only for "How do I fix it?").</summary>
    public sealed class AssistantReply
    {
        public string Answer;
        public (string PartId, string Reason)[] Suggestions = Array.Empty<(string, string)>();

        // Match parseReply in web/netlify/functions/lib/contract.ts, in UTF-16 code units.
        const int AnswerLimit = 2000, ReasonLimit = 500;
        static string Bounded(string text, int limit) => text.Length > limit ? text.Substring(0, limit) : text;

        /// <summary>The server's JSON; null when it is not an answer.</summary>
        public static AssistantReply Parse(string json, string request = null)
        {
            try
            {
                var root = JsonObject.Parse(json ?? "");
                if (root == null || !root.TryGetValue("answer", out var answer) || answer is not string text ||
                    !root.TryGetValue("suggestions", out var list) || list is not List<object> items) return null;
                text = Bounded(text, AnswerLimit).Trim();
                if (text.Length == 0) return null;
                var suggestions = items.OfType<JsonObject>()
                    .Where(s => s.TryGetValue("partId", out var id) && !string.IsNullOrWhiteSpace(id as string) &&
                        s.TryGetValue("reason", out var why) && why is string)
                    .Select(s => (PartId: s.Text("partId"), Reason: Bounded(s.Text("reason"), ReasonLimit)))
                    .Where(s => !string.IsNullOrWhiteSpace(s.Reason)).ToArray();
                if (request != null && JsonObject.Parse(request).TryGetValue("language", out var value) && value is string language &&
                    (WrongLanguage(text, language) || suggestions.Any(s => WrongLanguage(s.Reason, language)))) return null;
                return new AssistantReply { Answer = text, Suggestions = suggestions };
            }
            catch (Exception)
            {
                // Whatever came back (JSON null, a number too big for a double on Mono): it is not an answer.
                return null;
            }
        }

        // Conservative hints, not a general language detector. Shared words (motor, drone)
        // and technical labels on their own are not evidence of a language mismatch.
        static readonly HashSet<string> English = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "an", "the", "this", "that", "is", "are", "it", "and", "for", "with", "to", "your", "you",
            "use", "choose", "needs", "does", "not", "can", "too", "short", "answer", "correct", "because",
            "battery", "power", "voltage", "current", "measures", "distance", "provides", "enough",
            "motors", "propeller", "thrust", "speed", "spins", "controls", "works", "will"
        };
        static readonly HashSet<string> Turkish = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "bu", "bir", "ve", "ile", "daha", "gerekir", "uygun", "uygundur", "uyumludur", "destekler",
            "kullan", "verir", "cevap", "pil", "batarya", "gerilim"
        };
        static readonly HashSet<string> Units = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "mAh", "Ah", "Wh", "KV", "mm", "cm", "kg", "rpm", "MHz", "GHz", "LiPo", "LiHV", "Li", "ion"
        };

        static bool WrongLanguage(string text, string language)
        {
            int arabic = 0, other = 0, english = 0, turkish = 0;
            foreach (Match match in Regex.Matches(text, @"\p{L}+"))
            {
                string word = match.Value;
                int letters = word.Count(c => c >= '\u0600' && c <= '\u06ff');
                arabic += letters;
                // Units and model letters (6S, ESC, KV380, mAh) can dominate a short answer.
                // In particular the A in "20 A or 40 A" is never evidence for English.
                if (word.Length == 1 || Units.Contains(word)) continue;
                if (English.Contains(word)) english++;
                else if (Turkish.Contains(word) || Regex.IsMatch(word, "[çÇğĞıİöÖşŞüÜ]")) turkish++;
                // Names of parts (FunWing Rotor) and short labels (ESC) stay in Latin letters in an Arabic answer.
                else if (char.IsUpper(word[0])) continue;
                other += word.Length - letters;
            }
            if (language == "ar") return other > arabic && other >= 4;
            if (arabic > other) return true;
            return language == "tr" ? english >= 2 && turkish == 0 : turkish >= 2 && english == 0;
        }
    }

    /// <summary>Why there is no answer. The rest of the game never depends on the helper.</summary>
    public enum AssistantProblem
    {
        None,
        /// <summary>No address for the helper on this computer.</summary>
        NotSetUp,
        /// <summary>No connection: the helper needs the internet.</summary>
        Offline,
        /// <summary>The helper of this computer (tools/helper.sh) is not running.</summary>
        NotRunning,
        /// <summary>Too many questions in a minute.</summary>
        Busy,
        /// <summary>The class wants to know who asks, and nobody typed a name.</summary>
        NoName,
        /// <summary>The server does not know the class code that was typed.</summary>
        WrongCode,
        /// <summary>This learner has had all answers for today.</summary>
        UsedUp,
        /// <summary>The server or its AI could not answer.</summary>
        Unavailable,
    }

    /// <summary>Sends a request and hands back the status code (0 without a connection) and the body.</summary>
    public interface IAssistantTransport
    {
        void Post(string url, string json, Action<long, string> done);
    }

    /// <summary>
    /// Asks the helper through our serverless function: the game holds no API key and never calls an AI provider itself.
    /// The same request is answered once, and asked once while it waits; a failure is not remembered, so the next press
    /// tries again.
    /// </summary>
    public sealed class AssistantService
    {
        const int Remembered = 64;
        readonly string endpoint;
        readonly IAssistantTransport transport;
        readonly Dictionary<string, AssistantReply> answers = new Dictionary<string, AssistantReply>();
        readonly Dictionary<string, List<Action<AssistantReply, AssistantProblem>>> waiting =
            new Dictionary<string, List<Action<AssistantReply, AssistantProblem>>>();

        public AssistantService(string endpoint, IAssistantTransport transport) => (this.endpoint, this.transport) = (endpoint, transport);

        public bool SetUp => !string.IsNullOrEmpty(endpoint);

        public void Ask(string request, Action<AssistantReply, AssistantProblem> done)
        {
            if (!SetUp)
            {
                done(null, AssistantProblem.NotSetUp);
                return;
            }
            if (answers.TryGetValue(request, out var known))
            {
                done(known, AssistantProblem.None);
                return;
            }
            // The same question asked again before the answer came: it waits for that answer, not a second one.
            if (waiting.TryGetValue(request, out var others))
            {
                others.Add(done);
                return;
            }
            var callbacks = new List<Action<AssistantReply, AssistantProblem>> { done };
            waiting[request] = callbacks;
            void Complete(long status, string body)
            {
                // A transport can throw after registering (or even calling) its callback. A late
                // completion must never consume the listeners of a retry.
                if (!waiting.TryGetValue(request, out var pending) || pending != callbacks) return;
                waiting.Remove(request);
                var problem = Problem(status);
                if (problem == AssistantProblem.Offline && AssistantSettings.OnThisComputer(endpoint)) problem = AssistantProblem.NotRunning;
                var reply = problem == AssistantProblem.None ? AssistantReply.Parse(body, request) : null;
                if (problem == AssistantProblem.None && reply == null) problem = AssistantProblem.Unavailable;
                if (reply != null)
                {
                    if (answers.Count >= Remembered) answers.Clear();
                    answers[request] = reply;
                }
                foreach (var callback in callbacks) callback(reply, problem);
            }

            // Who asks travels beside the question; the answers known here stay the same for everybody.
            try { transport.Post(endpoint, Learner.Current?.Sign(request) ?? request, Complete); }
            catch (Exception) { Complete(0, null); }
        }

        public static AssistantProblem Problem(long status) =>
            status == 0 ? AssistantProblem.Offline
            : status == 429 ? AssistantProblem.Busy
            : status == 401 ? (Learner.Current == null ? AssistantProblem.NoName : AssistantProblem.WrongCode)
            : status == 403 ? AssistantProblem.UsedUp
            : status >= 200 && status < 300 ? AssistantProblem.None
            : AssistantProblem.Unavailable;

        static AssistantService shared;

        /// <summary>The game's helper, at the address of <see cref="AssistantSettings"/>.</summary>
        public static AssistantService Shared => shared ??= new AssistantService(AssistantSettings.Endpoint, new UnityWebTransport());
    }

    /// <summary>
    /// Where the helper lives: the address of our function (…/api/assistant), from the command line
    /// (-assistant-url &lt;address&gt;), the environment (FLYZONE_ASSISTANT_URL) or <see cref="DefaultEndpoint"/>. The Unity
    /// editor looks for the helper of this computer instead, so that development and tests leave our server alone.
    /// </summary>
    public static class AssistantSettings
    {
        /// <summary>Our server (docs/SETUP.md). Empty: the game shows no helper, no class and no survey.</summary>
        public const string DefaultEndpoint = "https://flyzone-twinresq.energco-drone-2.workers.dev/api/assistant";
        /// <summary>Where tools/helper.sh puts a helper with a small model on this computer.</summary>
        public const string LocalEndpoint = "http://127.0.0.1:5173/api/assistant";
        public const string Argument = "-assistant-url", Variable = "FLYZONE_ASSISTANT_URL";

        public static string Endpoint =>
            Resolve(Environment.GetCommandLineArgs(), Environment.GetEnvironmentVariable(Variable), Fallback);

        internal static string Fallback => Application.isEditor ? LocalEndpoint : DefaultEndpoint;

        public static string Resolve(string[] args, string variable, string fallback)
        {
            int at = Array.IndexOf(args ?? Array.Empty<string>(), Argument);
            var url = at >= 0 && at + 1 < args.Length ? args[at + 1]
                : !string.IsNullOrWhiteSpace(variable) ? variable : fallback;
            return Safe(url) ? url.Trim() : "";
        }

        /// <summary>HTTPS only, or plain HTTP to this computer for testing: nobody on the way may read or change an answer.</summary>
        public static bool Safe(string url) =>
            Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback));

        /// <summary>
        /// The game asks for a name when it opens only where a class plays with a server on the internet. The helper of this
        /// computer is for development.
        /// </summary>
        public static bool AsksWhoPlays(string endpoint) => Learner.InClass && Safe(endpoint) && !OnThisComputer(endpoint);

        public static bool OnThisComputer(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.IsLoopback;
    }
}
