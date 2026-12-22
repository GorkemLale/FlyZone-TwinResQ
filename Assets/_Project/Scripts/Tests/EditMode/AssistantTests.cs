using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Assistant;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.UI.Hangar;
using FlyZone.UI.Learning;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    // Issue #203: the in-game helper. Buttons only; it asks our serverless function, never an AI provider, and the game
    // works the same without it.
    public sealed class AssistantTests
    {
        const string Fixture = "data/parts/fixtures/assistant/game-requests.json";
        readonly List<Object> created = new List<Object>();

        static Catalog GameCatalog() => Catalog.Parse(File.ReadAllText("data/parts/catalog.json"), gameNames: true);

        /// <summary>Answers every request at once with the given status and body, and counts the requests.</summary>
        sealed class FakeTransport : IAssistantTransport
        {
            public long Status = 200;
            public string Body = "{\"answer\":\"Short answer.\",\"suggestions\":[]}";
            public bool Hold;
            public readonly List<string> Sent = new List<string>();
            public readonly List<Action<long, string>> Waiting = new List<Action<long, string>>();

            public void Post(string url, string json, Action<long, string> done)
            {
                Sent.Add(json);
                if (Hold) Waiting.Add(done);
                else done(Status, Body);
            }
        }

        [TearDown]
        public void TearDown()
        {
            Menus.Reset();
            Loc.Set(Language.English);
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        static (IReadOnlyDictionary<string, string> build, Finding[] findings, Metrics metrics) Reference(Catalog catalog)
        {
            var build = catalog.ReferenceBuilds["zd550-class-reference"].ToDictionary(p => p.Key, p => p.Value);
            build.Remove("motor"); // A missing motor: errors to explain.
            var (findings, metrics) = RulesEngine.Evaluate(build, catalog);
            return (build, findings, metrics);
        }

        [Test]
        public void ABenchRequestCarriesTheBuildTheFindingsAndTheNumbersAndNoQuestion()
        {
            var catalog = GameCatalog();
            var (build, findings, metrics) = Reference(catalog);
            metrics.ThrustToWeight = double.PositiveInfinity;
            var json = JsonObject.Parse(AssistantRequest.Bench(AssistantRequest.Fix, build, findings, metrics, Language.Turkish));
            CollectionAssert.AreEquivalent(new[] { "ask", "build", "findings", "metrics", "language" }, json.Keys);
            Assert.AreEqual(("fix", "tr"), (json.Text("ask"), json.Text("language")));
            CollectionAssert.AreEquivalent(build.Where(p => p.Value != null).Select(p => p.Key), json.Object("build").Keys, "the slots that hold a part");
            var sent = json.Objects("findings").ToArray();
            Assert.AreEqual(findings.Length, sent.Length);
            Assert.IsTrue(findings.Any(f => f.Severity == "error"));
            foreach (var f in sent)
                CollectionAssert.AreEquivalent(new[] { "ruleId", "severity", "message", "slots", "partIds" }, f.Keys);
            Assert.AreEqual(findings[0].Message, sent[0].Text("message"), "the English message, with the game's part names");
            var numbers = json.Object("metrics");
            Assert.AreEqual(6, numbers.Count);
            Assert.IsNull(numbers["thrustToWeight"], "JSON has no infinity: unknown");
            Assert.AreEqual(metrics.AllUpWeightG, numbers.Number("allUpWeightG"));
        }

        [Test]
        public void APartRequestCarriesOnlyItsIdAndAQuizRequestKeepsToTheServerLimits()
        {
            var part = JsonObject.Parse(AssistantRequest.Part("unitree-l2", Language.Arabic));
            CollectionAssert.AreEquivalent(new[] { "ask", "part", "language" }, part.Keys);
            Assert.AreEqual(("part", "unitree-l2", "ar"), (part.Text("ask"), part.Text("part"), part.Text("language")));

            var quiz = JsonObject.Parse(AssistantRequest.Question(new string('q', 400), new[] { "A", new string('b', 200) }, 1, null, null, Language.English));
            CollectionAssert.AreEquivalent(new[] { "ask", "quiz", "language" }, quiz.Keys);
            var body = quiz.Object("quiz");
            CollectionAssert.AreEquivalent(new[] { "question", "choices", "answer", "picked" }, body.Keys, "no lesson: left out");
            Assert.AreEqual(AssistantRequest.QuestionLimit, body.Text("question").Length);
            Assert.AreEqual(AssistantRequest.ChoiceLimit, body.Strings("choices")[1].Length);
            Assert.AreEqual(1, body.Number("answer"));
            Assert.IsNull(body["picked"]);
        }

        [Test]
        public void TextIsEscapedAndReadsBackTheSame()
        {
            foreach (var text in new[] { "say \"hi\"", "back\\slash", "two\nlines\ttab", "bell\u0007", "مرحبا 5200 mAh", "İyi ışık" })
            {
                var json = JsonObject.Parse(AssistantRequest.Part(text, Language.English));
                Assert.AreEqual(text, json.Text("part"));
            }
        }

        [Test]
        public void RepliesAreReadOrRefused()
        {
            var reply = AssistantReply.Parse("{\"answer\":\" Use a bigger battery. \",\"suggestions\":[{\"partId\":\"p\",\"reason\":\"r\"},{\"partId\":3}]}");
            Assert.AreEqual("Use a bigger battery.", reply.Answer);
            Assert.AreEqual(new[] { ("p", "r") }, reply.Suggestions);
            foreach (var bad in new[] { null, "", "{", "[]", "{\"answer\":\"\"}", "{\"answer\":4}", "{\"error\":\"x\"}" })
                Assert.IsNull(AssistantReply.Parse(bad), bad ?? "null");
        }

        [Test]
        public void TheServiceAsksOnceAndSaysWhyThereIsNoAnswer()
        {
            var transport = new FakeTransport();
            var service = new AssistantService("https://example.org/api/assistant", transport);
            AssistantReply got = null;
            var problem = AssistantProblem.Unavailable;
            void Ask(string request) => service.Ask(request, (r, p) => (got, problem) = (r, p));

            Ask("{\"a\":1}");
            Assert.AreEqual(("Short answer.", AssistantProblem.None), (got.Answer, problem));
            Ask("{\"a\":1}");
            Assert.AreEqual(1, transport.Sent.Count, "the same request is answered once");
            foreach (var (status, body, expected) in new[]
                     {
                         (0L, (string)null, AssistantProblem.Offline), (429L, "{}", AssistantProblem.Busy),
                         (503L, "{}", AssistantProblem.Unavailable), (502L, "{}", AssistantProblem.Unavailable),
                         (200L, "not json", AssistantProblem.Unavailable),
                     })
            {
                (transport.Status, transport.Body) = (status, body);
                Ask("{\"b\":" + status + "}");
                Assert.IsNull(got, status.ToString());
                Assert.AreEqual(expected, problem, status.ToString());
            }
            int sent = transport.Sent.Count;
            Ask("{\"b\":0}");
            Assert.AreEqual(sent + 1, transport.Sent.Count, "a failure is not remembered: the next press tries again");

            var none = new FakeTransport();
            new AssistantService("", none).Ask("{}", (r, p) => (got, problem) = (r, p));
            Assert.IsNull(got);
            Assert.AreEqual(AssistantProblem.NotSetUp, problem);
            Assert.IsEmpty(none.Sent, "without an address nothing is sent");
        }

        [Test]
        public void TheAddressComesFromTheCommandLineOrTheEnvironmentAndMustBeSafe()
        {
            const string site = "https://example.org/api/assistant";
            Assert.AreEqual(site, AssistantSettings.Resolve(new[] { "game", AssistantSettings.Argument, site }, "https://other.org/x", ""));
            Assert.AreEqual(site, AssistantSettings.Resolve(new[] { "game" }, " " + site + " ", ""));
            Assert.AreEqual(site, AssistantSettings.Resolve(new string[0], null, site));
            Assert.AreEqual("", AssistantSettings.Resolve(new string[0], null, ""), "not set up");
            Assert.AreEqual("http://127.0.0.1:8888/api/assistant",
                AssistantSettings.Resolve(new[] { AssistantSettings.Argument, "http://127.0.0.1:8888/api/assistant" }, null, ""));
            foreach (var unsafeUrl in new[] { "http://example.org/api/assistant", "ftp://example.org", "example.org", "file:///etc/passwd" })
                Assert.AreEqual("", AssistantSettings.Resolve(new[] { AssistantSettings.Argument, unsafeUrl }, null, ""), unsafeUrl);
            Assert.AreEqual("", AssistantSettings.DefaultEndpoint, "no address is made up: the team gives it");
        }

        // The web function checks the same requests (web/netlify/assistant.test.ts reads this file): a change on one side
        // that the other does not accept fails here or there. UPDATE_ASSISTANT=1 writes the file anew.
        [Test]
        public void TheRequestsAreTheOnesTheServerTestsCheck()
        {
            var catalog = GameCatalog();
            var (build, findings, metrics) = Reference(catalog);
            var quiz = QuizBank.Build(catalog).First();
            var requests = new[]
            {
                AssistantRequest.Bench(AssistantRequest.Why, build, findings, metrics, Language.English),
                AssistantRequest.Bench(AssistantRequest.Fix, build, findings, metrics, Language.Turkish),
                AssistantRequest.Part(catalog.Parts.First(p => p.Slot == "lidar").Id, Language.Arabic),
                AssistantRequest.Question(string.Format(System.Globalization.CultureInfo.InvariantCulture, quiz.Prompt, quiz.Args),
                    quiz.Options.Select(o => string.Format(System.Globalization.CultureInfo.InvariantCulture, o.Text, o.Args)).ToArray(),
                    quiz.Answer, (quiz.Answer + 1) % quiz.Options.Length, Lessons.Get(quiz.Lesson).Text, Language.Turkish),
            };
            var text = "[\n" + string.Join(",\n", requests) + "\n]\n";
            if (Environment.GetEnvironmentVariable("UPDATE_ASSISTANT") == "1")
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Fixture));
                File.WriteAllText(Fixture, text);
            }
            Assert.IsTrue(File.Exists(Fixture), "run the tests once with UPDATE_ASSISTANT=1");
            Assert.AreEqual(File.ReadAllText(Fixture).Replace("\r\n", "\n"), text,
                "the requests changed: run with UPDATE_ASSISTANT=1, then the web tests");
        }

        [Test]
        public void TheBoxShowsTheAnswerAndForgetsItWhenWhatItIsAboutChanges()
        {
            var transport = new FakeTransport { Hold = true };
            int build = 1; // The request says which build it is about, as the bench's does.
            var box = new AssistantBox(new AssistantService("https://example.org/a", transport), id => id == "p1" ? "Game Part" : null, true, false,
                (() => AssistantText.Why, () => "{\"why\":" + build + "}"), (() => AssistantText.Fix, () => "{\"fix\":" + build + "}"));
            var buttons = box.Root.Query<Button>().ToList();
            CollectionAssert.AreEqual(new[] { "Why does it matter?", "How do I fix it?" }, buttons.Select(b => b.text));
            box.About("build 1");
            Assert.AreEqual("", box.Shown, "nothing before a press");

            box.Press(1);
            Assert.AreEqual(AssistantText.Thinking, box.Shown);
            Assert.IsTrue(box.Busy && buttons.All(b => !b.enabledSelf), "one question at a time");
            transport.Waiting[0](200, "{\"answer\":\"Fit the motors.\",\"suggestions\":[{\"partId\":\"p1\",\"reason\":\"strong\"},{\"partId\":\"gone\",\"reason\":\"x\"}]}");
            Assert.AreEqual("Fit the motors.", box.Shown);
            Assert.IsFalse(box.Busy);
            var lines = box.Root.Q("assistant-suggestions").Query<Label>().ToList();
            Assert.AreEqual(new[] { "Game Part — strong" }, lines.Select(l => l.text), "a suggestion under its game name; an unknown part is left out");
            Assert.AreEqual(DisplayStyle.Flex, box.Root.Q("assistant-note").style.display.value, "an AI answer says so");

            box.About("build 1");
            Assert.AreEqual("Fit the motors.", box.Shown, "the same build keeps its answer");
            build = 2;
            box.About("build 2");
            Assert.AreEqual("", box.Shown, "another build: the old answer goes");

            box.Press(0);
            build = 3;
            box.About("build 3");
            transport.Waiting[1](200, "{\"answer\":\"Late.\",\"suggestions\":[]}");
            Assert.AreEqual("", box.Shown, "an answer about a build that is gone is not shown");
            Assert.IsFalse(box.Busy);

            box.Press(0);
            transport.Waiting[2](0, null);
            Assert.AreEqual(AssistantText.Problem(AssistantProblem.Offline), box.Shown);
            Assert.IsTrue(box.Root.Q("assistant-answer").ClassListContains("is-problem"));
            Assert.AreEqual(DisplayStyle.None, box.Root.Q("assistant-note").style.display.value);
        }

        [Test]
        public void TheBenchAsksOnlyAboutErrorsAndWarnings()
        {
            var catalog = GameCatalog();
            var full = catalog.ReferenceBuilds["zd550-class-reference"];
            Assert.IsFalse(AssistantText.Worth(RulesEngine.Evaluate(full, catalog).Findings.Where(f => f.Severity == "info")));
            Assert.IsTrue(AssistantText.Worth(Reference(catalog).findings));
            Assert.IsFalse(AssistantText.Worth(null));
        }

        [Test]
        public void TheQuizAsksAboutTheAnsweredQuestionInEnglishWithItsLesson()
        {
            var bench = BenchFixture.Create(created);
            var go = new GameObject("Quiz");
            created.Add(go);
            var quiz = go.AddComponent<QuizPresenter>();
            quiz.Configure(bench, null);
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/Art/UI/Quiz.uxml").Instantiate();
            quiz.Bind(tree);
            var transport = new FakeTransport();
            quiz.AddAssistant(new AssistantService("https://example.org/a", transport));
            Loc.Set(Language.Turkish);
            quiz.Open();
            var question = quiz.Session.Current;
            var box = tree.Q("quiz-side").Q("assistant");
            Assert.IsNotNull(box, "the helper sits beside the card, where there is room");
            Assert.AreEqual(DisplayStyle.None, box.style.display.value, "not before an answer");
            quiz.Assistant.Press(0);
            Assert.IsEmpty(transport.Sent, "nothing to ask before an answer");

            int wrong = (question.Answer + 1) % question.Options.Length;
            quiz.Pick(wrong);
            Assert.AreEqual(DisplayStyle.Flex, box.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, tree.Q("quiz-side").style.display.value, "shown even when the question has no picture");
            quiz.Assistant.Press(0);
            var sent = JsonObject.Parse(transport.Sent.Single()).Object("quiz");
            Assert.AreEqual(string.Format(System.Globalization.CultureInfo.InvariantCulture, question.Prompt, question.Args), sent.Text("question"));
            Assert.AreEqual((double)question.Answer, sent.Number("answer"));
            Assert.AreEqual((double)wrong, sent.Number("picked"));
            Assert.AreEqual(Lessons.Get(question.Lesson).Text, sent.Text("lesson"), "the lesson grounds the answer");
            Assert.AreEqual("tr", JsonObject.Parse(transport.Sent.Single()).Text("language"));
            Assert.AreEqual("Short answer.", quiz.Assistant.Shown);

            quiz.Next();
            Assert.AreEqual("", quiz.Assistant.Shown, "a new question: the old answer goes");
        }

        [Test]
        public void TheHelpersWordsAreTranslated([Values(Language.Turkish, Language.Arabic)] Language language)
        {
            Loc.Set(language);
            Loc.Missing.Clear();
            var shown = new List<string>
            {
                AssistantText.Heading, AssistantText.Why, AssistantText.Fix, AssistantText.Part, AssistantText.Quiz,
                AssistantText.Thinking, AssistantText.Note, QuizText.Hint(true),
            };
            shown.AddRange(((AssistantProblem[])Enum.GetValues(typeof(AssistantProblem))).Select(AssistantText.Problem));
            Assert.IsEmpty(Loc.Missing, "untranslated: " + string.Join(" | ", Loc.Missing));
            Assert.IsTrue(shown.All(s => s.Length > 0));
        }
    }
}
