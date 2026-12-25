using System;
using System.Collections.Generic;
using System.Linq;

namespace FlyZone.Core.Assistant
{
    /// <summary>What the class's list says to a learner who signs in.</summary>
    public enum JoinResult
    {
        /// <summary>The learner is on the list.</summary>
        Listed,
        /// <summary>The server cannot be reached now: the learner plays, and the list hears of it later.</summary>
        Later,
        WrongCode,
        /// <summary>The server has no class.</summary>
        NoClass,
    }

    /// <summary>
    /// The class at our server, beside the helper: the list of who played (…/api/join) and the survey (…/api/survey). The
    /// game never depends on it. What does not arrive is sent again when the garage opens the next time.
    /// </summary>
    public sealed class ClassService
    {
        const string WaitingKey = "FlyZone.SurveyWaiting";
        /// <summary>So many sheets a computer without internet keeps: more than a day's learners.</summary>
        internal const int MostWaiting = 40;
        /// <summary>A learner is looking at "One moment…" meanwhile.</summary>
        const int PatienceSeconds = 8;

        readonly string join, survey;
        readonly IAssistantTransport transport;
        Learner unlisted;

        /// <param name="helper">The helper's address (<see cref="AssistantSettings.Endpoint"/>); empty: no server.</param>
        public ClassService(string helper, IAssistantTransport transport)
        {
            this.transport = transport;
            if (string.IsNullOrEmpty(helper)) return;
            var address = new Uri(helper);
            (join, survey) = (new Uri(address, "join").AbsoluteUri, new Uri(address, "survey").AbsoluteUri);
        }

        public bool SetUp => join != null;

        /// <summary>The server takes the survey with a class code only.</summary>
        public bool HasSurvey => SetUp && Learner.InClass;

        public void Join(Learner learner, Action<JoinResult> done)
        {
            unlisted = null;
            Post(join, learner.Sign("{}"), status =>
            {
                var result = status == 200 ? JoinResult.Listed : status == 401 ? JoinResult.WrongCode
                    : status == 404 ? JoinResult.NoClass : JoinResult.Later;
                if (result == JoinResult.Later) unlisted = learner;
                done(result);
            });
        }

        /// <summary>
        /// Sends a filled-in sheet: what was picked and a random number by which the server counts it once. No name goes
        /// along. The sheet stays on this computer until it has arrived.
        /// </summary>
        public void SendSurvey(IEnumerable<KeyValuePair<string, string>> answers, Action<bool> done)
        {
            string sheet = AssistantRequest.Object(("id", AssistantRequest.Quote(Guid.NewGuid().ToString("N"))),
                ("answers", AssistantRequest.Object(answers.Select(a => (a.Key, AssistantRequest.Quote(a.Value))).ToArray())));
            Waiting = Waiting.Append(sheet).ToArray();
            Send(sheet, done);
        }

        /// <summary>Sends what has not arrived yet.</summary>
        public void CatchUp()
        {
            if (!SetUp) return;
            if (unlisted != null && unlisted == Learner.Current) Join(unlisted, _ => { });
            if (Waiting.Length > 0) Send(Waiting[0]);
        }

        // One sheet to a line.
        static string[] Waiting
        {
            get => GameSettings.Store.GetString(WaitingKey, "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
            set
            {
                if (value.Length == 0) GameSettings.Store.DeleteKey(WaitingKey);
                else GameSettings.Store.SetString(WaitingKey, string.Join("\n", value.Skip(value.Length - MostWaiting)));
                GameSettings.Store.Save();
            }
        }

        // The class code goes along as it is now: one that was mistyped earlier holds nothing up for good.
        void Send(string sheet, Action<bool> done = null)
        {
            Post(survey, "{\"code\":" + AssistantRequest.Quote(Learner.SavedCode) + "," + sheet.Substring(1), status =>
            {
                done?.Invoke(status == 200);
                // 400: a newer server no longer asks any of these questions. Everything else passes, so the sheets wait.
                if (status != 200 && status != 400) return;
                Waiting = Waiting.Where(s => s != sheet).ToArray();
                if (Waiting.Length > 0) Send(Waiting[0]);
            });
        }

        // A school network's own page may answer in the server's place.
        void Post(string url, string json, Action<long> done) =>
            transport.Post(url, json, (status, body) => done(status == 200 && body?.Contains("\"ok\":true") != true ? 0 : status));

        static ClassService shared;

        /// <summary>The class at the address of <see cref="AssistantSettings"/>.</summary>
        public static ClassService Shared => shared ??= new ClassService(AssistantSettings.Endpoint, new UnityWebTransport(PatienceSeconds));
    }
}
