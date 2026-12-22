using System;
using System.Collections.Generic;
using System.Linq;
using FlyZone.Core.Rules;

namespace FlyZone.Core.Assistant
{
    /// <summary>The helper's answer: a few sentences, and catalog parts that would help (only for "How do I fix it?").</summary>
    public sealed class AssistantReply
    {
        public string Answer;
        public (string PartId, string Reason)[] Suggestions = Array.Empty<(string, string)>();

        /// <summary>The server's JSON; null when it is not an answer.</summary>
        public static AssistantReply Parse(string json)
        {
            try
            {
                var root = JsonObject.Parse(json ?? "");
                if (root == null || !(root.TryGetValue("answer", out var answer) && answer is string text) || text.Trim().Length == 0) return null;
                var suggestions = root.TryGetValue("suggestions", out var list) && list is List<object> items
                    ? items.OfType<JsonObject>()
                        .Where(s => s.TryGetValue("partId", out var id) && id is string && s.TryGetValue("reason", out var why) && why is string)
                        .Select(s => (s.Text("partId"), s.Text("reason"))).ToArray()
                    : Array.Empty<(string, string)>();
                return new AssistantReply { Answer = text.Trim(), Suggestions = suggestions };
            }
            catch (Exception)
            {
                // Whatever came back (JSON null, a number too big for a double on Mono): it is not an answer.
                return null;
            }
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
        /// <summary>Too many questions in a minute.</summary>
        Busy,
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
            waiting[request] = new List<Action<AssistantReply, AssistantProblem>> { done };
            transport.Post(endpoint, request, (status, body) =>
            {
                var problem = Problem(status);
                var reply = problem == AssistantProblem.None ? AssistantReply.Parse(body) : null;
                if (problem == AssistantProblem.None && reply == null) problem = AssistantProblem.Unavailable;
                if (reply != null)
                {
                    if (answers.Count >= Remembered) answers.Clear();
                    answers[request] = reply;
                }
                var callbacks = waiting[request];
                waiting.Remove(request);
                foreach (var callback in callbacks) callback(reply, problem);
            });
        }

        public static AssistantProblem Problem(long status) =>
            status == 0 ? AssistantProblem.Offline
            : status == 429 ? AssistantProblem.Busy
            : status >= 200 && status < 300 ? AssistantProblem.None
            : AssistantProblem.Unavailable;

        static AssistantService shared;

        /// <summary>The game's helper, at the address of <see cref="AssistantSettings"/>.</summary>
        public static AssistantService Shared => shared ??= new AssistantService(AssistantSettings.Endpoint, new UnityWebTransport());
    }

    /// <summary>
    /// Where the helper lives: the address of our function (…/api/assistant), from the command line
    /// (-assistant-url &lt;address&gt;), the environment (FLYZONE_ASSISTANT_URL) or <see cref="DefaultEndpoint"/>.
    /// </summary>
    public static class AssistantSettings
    {
        // TODO(human): the deployed site's address, https://<site>/api/assistant. Empty: the helper says it is not set up.
        public const string DefaultEndpoint = "";
        public const string Argument = "-assistant-url", Variable = "FLYZONE_ASSISTANT_URL";

        public static string Endpoint =>
            Resolve(Environment.GetCommandLineArgs(), Environment.GetEnvironmentVariable(Variable), DefaultEndpoint);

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
    }
}
