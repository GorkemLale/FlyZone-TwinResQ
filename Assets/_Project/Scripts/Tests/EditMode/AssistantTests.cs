using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FlyZone.Core;
using FlyZone.Core.Assistant;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.UI;
using FlyZone.UI.Hangar;
using FlyZone.UI.Learning;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    // Issue #203: the in-game helper. Buttons only; it asks our serverless function, never an AI provider, and the game
    // works the same without it.
    public sealed class AssistantTests
    {
        const string Fixture = "data/parts/fixtures/assistant/game-requests.json";
        const string Bank = "data/quiz/bank.json";
        readonly List<Object> created = new List<Object>();

        static Catalog GameCatalog() => Catalog.Parse(File.ReadAllText("data/parts/catalog.json"), gameNames: true);

        /// <summary>Answers every request at once with the given status and body, and counts the requests.</summary>
        sealed class FakeTransport : IAssistantTransport
        {
            public long Status = 200;
            public string Body = "{\"answer\":\"Short answer.\",\"suggestions\":[]}";
            public bool Hold, ThrowAfterPost;
            public readonly List<string> Sent = new List<string>();
            public readonly List<Action<long, string>> Waiting = new List<Action<long, string>>();

            public void Post(string url, string json, Action<long, string> done)
            {
                Sent.Add(json);
                if (Hold) Waiting.Add(done);
                else done(Status, Body);
                if (ThrowAfterPost) throw new InvalidOperationException();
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

        // The game sends ids only: the server runs the rules, and reads the part and the quiz question itself.
        [Test]
        public void RequestsCarryOnlyIdsNeverText()
        {
            var (build, _, _) = Reference(GameCatalog());
            var bench = JsonObject.Parse(AssistantRequest.Bench(AssistantRequest.Fix, build, Language.Turkish));
            CollectionAssert.AreEquivalent(new[] { "ask", "build", "language" }, bench.Keys);
            Assert.AreEqual(("fix", "tr"), (bench.Text("ask"), bench.Text("language")));
            CollectionAssert.AreEquivalent(build.Where(p => p.Value != null).Select(p => p.Key), bench.Object("build").Keys, "the slots that hold a part");
            Assert.AreEqual(build["frame"], bench.Object("build").Text("frame"));

            var part = JsonObject.Parse(AssistantRequest.Part("unitree-l2", Language.Arabic));
            CollectionAssert.AreEquivalent(new[] { "ask", "part", "language" }, part.Keys);
            Assert.AreEqual(("part", "unitree-l2", "ar"), (part.Text("ask"), part.Text("part"), part.Text("language")));

            var quiz = JsonObject.Parse(AssistantRequest.Question("battery-c", 2, 4, Language.English));
            CollectionAssert.AreEquivalent(new[] { "ask", "quiz", "language" }, quiz.Keys);
            CollectionAssert.AreEquivalent(new[] { "id", "picked" }, quiz.Object("quiz").Keys);
            Assert.AreEqual(("battery-c", 2.0), (quiz.Object("quiz").Text("id"), quiz.Object("quiz").Number("picked").Value));
            foreach (int? invalid in new int?[] { null, -1, 4, 5 })
                Assert.IsNull(AssistantRequest.Question("battery-c", invalid, 4, Language.English));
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
            foreach (var bad in new[] { null, "", "{", "[]", "null", "{\"answer\":\"\"}", "{\"answer\":4}", "{\"error\":\"x\"}",
                         "{\"suggestions\":[]}", "{\"answer\":\"  \",\"suggestions\":[]}", "{\"answer\":\"ok\"}",
                         "{\"answer\":\"ok\",\"suggestions\":null}", "{\"answer\":\"ok\",\"suggestions\":{}}",
                         "{\"answer\":\"ok\",\"suggestions\":\"[]\"}" })
                Assert.IsNull(AssistantReply.Parse(bad), bad ?? "(null)");
            Assert.DoesNotThrow(() => AssistantReply.Parse("{\"answer\":\"x\",\"n\":1e999}"), "a number too big for a double");

            var longReply = AssistantReply.Parse("{\"answer\":\"" + new string('a', 2001) +
                "\",\"suggestions\":[{\"partId\":\"p\",\"reason\":\"" + new string('r', 501) +
                "\"},{\"partId\":\" \",\"reason\":\"x\"},{\"partId\":\"p\",\"reason\":\" \"}]}");
            Assert.AreEqual(2000, longReply.Answer.Length);
            Assert.AreEqual(500, longReply.Suggestions.Single().Reason.Length);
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

            var held = new FakeTransport { Hold = true };
            var waiting = new AssistantService("https://example.org/api/assistant", held);
            var answers = new List<string>();
            waiting.Ask("{\"c\":1}", (r, p) => answers.Add(r?.Answer));
            waiting.Ask("{\"c\":1}", (r, p) => answers.Add(r?.Answer));
            Assert.AreEqual(1, held.Sent.Count, "asked again while waiting: no second request");
            held.Waiting[0](200, "{\"answer\":\"Once.\",\"suggestions\":[]}");
            CollectionAssert.AreEqual(new[] { "Once.", "Once." }, answers, "both presses get the one answer");

            var none = new FakeTransport();
            new AssistantService("", none).Ask("{}", (r, p) => (got, problem) = (r, p));
            Assert.IsNull(got);
            Assert.AreEqual(AssistantProblem.NotSetUp, problem);
            Assert.IsEmpty(none.Sent, "without an address nothing is sent");

            new AssistantService(AssistantSettings.LocalEndpoint, new FakeTransport { Status = 0, Body = null }).Ask("{}", (r, p) => (got, problem) = (r, p));
            Assert.AreEqual(AssistantProblem.NotRunning, problem, "the internet has nothing to do with a helper on this computer");
        }

        [Test]
        public void ThrowingTransportCompletesOnceAndAllowsTheSameQuestionAgain()
        {
            Loc.Set(Language.Turkish);
            var request = AssistantRequest.Part("unitree-l2", Language.Turkish);
            var transport = new FakeTransport { Hold = true, ThrowAfterPost = true };
            var service = new AssistantService("https://example.org/a", transport);
            var box = new AssistantBox(service, _ => null, true, false, (() => AssistantText.Part, () => request));
            box.Press(0);
            Assert.IsFalse(box.Busy);
            Assert.AreEqual(AssistantText.Problem(AssistantProblem.Offline), box.Shown);

            transport.ThrowAfterPost = false;
            box.Press(0);
            var results = new List<AssistantProblem>();
            service.Ask(request, (_, problem) => results.Add(problem));
            Assert.AreEqual(2, transport.Sent.Count, "a retry and its second listener share a new request");
            transport.Waiting[0](503, null);
            Assert.IsTrue(box.Busy, "the failed send's late callback cannot finish the retry");
            transport.Waiting[1](200, "{\"answer\":\"Mesafeyi ölçer.\",\"suggestions\":[]}");
            transport.Waiting[1](0, null);
            Assert.AreEqual("Mesafeyi ölçer.", box.Shown);
            CollectionAssert.AreEqual(new[] { AssistantProblem.None }, results);

            transport.Hold = false;
            transport.ThrowAfterPost = true;
            service.Ask("{}", (_, problem) => results.Add(problem));
            CollectionAssert.AreEqual(new[] { AssistantProblem.None, AssistantProblem.None }, results,
                "throwing after a synchronous success cannot complete it twice");
        }

        [Test]
        public void WrongLanguageIsUnavailableAndTheNextPressTriesAgain()
        {
            Loc.Set(Language.Turkish);
            var transport = new FakeTransport();
            var service = new AssistantService("https://example.org/a", transport);
            var box = new AssistantBox(service, _ => null, true, false,
                (() => AssistantText.Part, () => AssistantRequest.Part("unitree-l2", Loc.Current)));
            box.Press(0); // "Short answer." is English.
            Assert.AreEqual(AssistantText.Problem(AssistantProblem.Unavailable), box.Shown);
            Assert.IsFalse(box.Busy);
            transport.Body = "{\"answer\":\"Bu parça mesafeyi ölçer.\",\"suggestions\":[]}";
            box.Press(0);
            Assert.AreEqual("Bu parça mesafeyi ölçer.", box.Shown);
            box.Press(0);
            Assert.AreEqual(2, transport.Sent.Count, "only the correct answer is cached");
        }

        [TestCase(Language.Arabic, "The battery powers the motors.", false)]
        [TestCase(Language.Arabic, "THE BATTERY POWERS THE MOTORS.", false)]
        [TestCase(Language.Arabic, "Bu pil motorlara güç verir.", false)]
        [TestCase(Language.English, "تغذي البطارية المحركات.", false)]
        [TestCase(Language.Turkish, "تغذي البطارية المحركات.", false)]
        [TestCase(Language.Turkish, "The battery powers the motors.", false)]
        [TestCase(Language.English, "Bu pil motorlara güç verir.", false)]
        [TestCase(Language.Arabic, "نعم، ESC 40 A و6S و5200 mAh.", true)]
        [TestCase(Language.Arabic, "KV380, 6S, 22.2 V", true)]
        [TestCase(Language.Arabic, "نعم، 2.4 GHz، 5200 mAh، 11 Wh.", true)]
        [TestCase(Language.Arabic, "استخدم FunWing Rotor 40A أو HaloWorks Tekko.", true)]
        [TestCase(Language.Arabic, "It measures distance.", false)]
        [TestCase(Language.English, "Use a 6S LiPo.", true)]
        [TestCase(Language.Turkish, "6S için 40 A ESC.", true)]
        [TestCase(Language.Turkish, "KV380, 22.2 V", true)]
        [TestCase(Language.Turkish, "20 A < 40 A", true)]
        [TestCase(Language.English, "Motor KV380.", true)]
        public void OnlyClearLanguageMismatchesAreRejected(Language language, string answer, bool accepted)
        {
            var request = AssistantRequest.Part("unitree-l2", language);
            var json = "{\"answer\":" + AssistantRequest.Quote(answer) + ",\"suggestions\":[]}";
            Assert.AreEqual(accepted, AssistantReply.Parse(json, request) != null);
        }

        [Test]
        public void AnUnmistakablyWrongLanguageInAReasonAlsoAllowsRetry()
        {
            var (build, _, _) = Reference(GameCatalog());
            var request = AssistantRequest.Bench(AssistantRequest.Fix, build, Language.English);
            var transport = new FakeTransport
            {
                Body = "{\"answer\":\"Choose a motor.\",\"suggestions\":[{\"partId\":\"tmotor-mn3508-kv380\",\"reason\":\"Bu motor uygundur.\"}]}"
            };
            var service = new AssistantService("https://example.org/a", transport);
            var results = new List<AssistantProblem>();
            service.Ask(request, (_, problem) => results.Add(problem));
            transport.Body = "{\"answer\":\"Choose a motor.\",\"suggestions\":[]}";
            service.Ask(request, (_, problem) => results.Add(problem));
            CollectionAssert.AreEqual(new[] { AssistantProblem.Unavailable, AssistantProblem.None }, results);
        }

        [Test]
        public void WebTransportNeverFollowsRedirectsAndCompletesIfSetupFails()
        {
            const string url = "https://example.org/api/assistant";
            using (var request = new UnityWebRequest())
            {
                UnityWebTransport.Configure(request, url, "{}");
                Assert.AreEqual(0, request.redirectLimit);
            }
            var results = new List<(long, string)>();
            // A null upload throws during setup, before SendWebRequest.
            new UnityWebTransport().Post(url, null, (status, body) => results.Add((status, body)));
            Assert.AreEqual((0L, (string)null), results.Single());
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
            Assert.IsTrue(AssistantSettings.Safe(AssistantSettings.DefaultEndpoint) && !AssistantSettings.OnThisComputer(AssistantSettings.DefaultEndpoint));
            StringAssert.EndsWith("/api/assistant", AssistantSettings.DefaultEndpoint);
            Assert.AreEqual(AssistantSettings.LocalEndpoint, AssistantSettings.Fallback, "the editor and its tests leave our server alone");
            Assert.IsTrue(AssistantSettings.Safe(AssistantSettings.LocalEndpoint) && AssistantSettings.OnThisComputer(AssistantSettings.LocalEndpoint));
            Assert.IsFalse(AssistantSettings.OnThisComputer(site) || AssistantSettings.OnThisComputer(""));
        }

        // The web function checks the same requests (web/netlify/assistant.test.ts reads this file), and asks about a quiz
        // question from the bank the game writes: a change on one side that the other does not know fails here or there.
        // UPDATE_ASSISTANT=1 writes both files anew.
        [Test]
        public void TheRequestsAndTheQuizBankAreTheOnesTheServerKnows()
        {
            var catalog = GameCatalog();
            var (build, _, _) = Reference(catalog);
            var quiz = QuizBank.Build(catalog).First();
            var requests = new[]
            {
                AssistantRequest.Bench(AssistantRequest.Why, build, Language.English),
                AssistantRequest.Bench(AssistantRequest.Fix, build, Language.Turkish),
                AssistantRequest.Part(catalog.Parts.First(p => p.Slot == "lidar").Id, Language.Arabic),
                AssistantRequest.Question(quiz.Id, (quiz.Answer + 1) % quiz.Options.Length, quiz.Options.Length, Language.Turkish),
            };
            var files = new[] { (Fixture, "[\n" + string.Join(",\n", requests) + "\n]\n"), (Bank, QuizBank.Export(catalog)) };
            foreach (var (path, text) in files)
            {
                if (Environment.GetEnvironmentVariable("UPDATE_ASSISTANT") == "1")
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, text);
                }
                Assert.IsTrue(File.Exists(path), "run the tests once with UPDATE_ASSISTANT=1: " + path);
                Assert.AreEqual(File.ReadAllText(path).Replace("\r\n", "\n"), text, path + " changed: run with UPDATE_ASSISTANT=1, then the web tests");
            }
            var bank = JsonObject.Parse(File.ReadAllText(Bank)).Objects("questions").ToArray();
            Assert.AreEqual(QuizBank.Build(catalog).Length, bank.Length);
            CollectionAssert.AllItemsAreUnique(bank.Select(q => q.Text("id")), "a question is asked about by its id");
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
            var waits = new List<string>();
            for (int i = 0; i < 3; i++)
            {
                box.Pulse();
                waits.Add(box.Shown.TrimEnd('\u2008'));
            }
            CollectionAssert.AreEqual(new[] { "The helper is thinking.", "The helper is thinking..", "The helper is thinking..." }, waits);
            transport.Waiting[0](200, "{\"answer\":\"Fit the motors.\",\"suggestions\":[{\"partId\":\"p1\",\"reason\":\"strong\"},{\"partId\":\"gone\",\"reason\":\"x\"}]}");
            Assert.AreEqual("Fit the motors.", box.Shown);
            Assert.IsFalse(box.Busy);
            var lines = box.Root.Q("assistant-suggestions").Query<Label>().ToList();
            Assert.AreEqual(new[] { "Game Part — strong" }, lines.Select(l => l.text), "a suggestion under its game name; an unknown part is left out");
            Assert.AreEqual(DisplayStyle.Flex, box.Root.Q("assistant-note").style.display.value, "an AI answer says so");
            Assert.IsTrue(box.Root.Query<Label>().ToList().Where(l => l.name == "assistant-answer" || l.parent?.name == "assistant-suggestions")
                .All(l => !l.enableRichText), "the model's words are plain text: no links, no hidden names");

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
        public void EachChoiceHasItsOwnAdjacentHelperImmediatelyBeforeItInTabOrder()
        {
            var transport = new FakeTransport();
            var service = new AssistantService("https://example.org/a", transport);
            string preview = "tmotor-air-40a";
            var card = new AssistantBox(service, _ => null, true, false,
                (() => AssistantText.Part, () => AssistantRequest.Part(preview, Loc.Current)));
            var choices = new VisualElement();
            var first = new Button();
            var second = new Button();
            var a = card.ForChoice(first, preview, id => preview = id);
            var b = card.ForChoice(second, "holybro-tekko32-f4-45a", id => preview = id);
            choices.Add(a.Root);
            choices.Add(b.Root);

            var buttons = choices.Query<Button>().ToList();
            CollectionAssert.AreEqual(new[] { a.Root.Q<Button>(), first, b.Root.Q<Button>(), second }, buttons);
            Assert.IsTrue(buttons[2].focusable);
            Assert.AreSame(second.parent, buttons[2].parent, "the pointer need not cross another choice");
            Assert.AreEqual(AssistantText.Part, buttons[2].text);
            b.Press(0);
            Assert.AreEqual("holybro-tekko32-f4-45a", JsonObject.Parse(transport.Sent.Single()).Text("part"),
                "the second helper asks about its own part even if the preview changed");
            Assert.IsEmpty(a.Shown);
            Assert.AreEqual("Short answer.", b.Shown);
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
        public void TheQuizAsksAboutTheAnsweredQuestionByItsId()
        {
            var bench = BenchFixture.Create(created);
            var go = new GameObject("Quiz");
            created.Add(go);
            var quiz = go.AddComponent<QuizPresenter>();
            quiz.Configure(bench, null);
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/Art/UI/Quiz.uxml").Instantiate();
            quiz.Bind(tree);
            var transport = new FakeTransport { Body = "{\"answer\":\"Kısa cevap.\",\"suggestions\":[]}" };
            quiz.AddAssistant(new AssistantService("https://example.org/a", transport));
            Loc.Set(Language.Turkish);
            quiz.Open();
            var question = quiz.Session.Current;
            var box = tree.Q("quiz-side").Q("assistant");
            Assert.IsNotNull(box, "the helper sits beside the card, where there is room");
            Assert.AreEqual(DisplayStyle.None, box.style.display.value, "not before an answer");
            quiz.Assistant.Press(0);
            Assert.IsEmpty(transport.Sent, "nothing to ask before an answer");
            quiz.Pick(question.Options.Length);
            quiz.Assistant.Press(0);
            Assert.IsEmpty(transport.Sent, "a choice outside the question cannot be sent");

            int wrong = (question.Answer + 1) % question.Options.Length;
            quiz.Pick(wrong);
            Assert.AreEqual(DisplayStyle.Flex, box.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, tree.Q("quiz-side").style.display.value, "shown even when the question has no picture");
            quiz.Assistant.Press(0);
            var sent = JsonObject.Parse(transport.Sent.Single()).Object("quiz");
            Assert.AreEqual(question.Id, sent.Text("id"), "the server reads the question and its lesson from the bank");
            Assert.AreEqual((double)wrong, sent.Number("picked"));
            Assert.AreEqual("tr", JsonObject.Parse(transport.Sent.Single()).Text("language"));
            Assert.AreEqual("Kısa cevap.", quiz.Assistant.Shown);

            quiz.Next();
            Assert.AreEqual("", quiz.Assistant.Shown, "a new question: the old answer goes");
        }

        // Laid out as on the quiz card, with an answer that is too long for its box.
        [TestCase(Language.English)]
        [TestCase(Language.Arabic)]
        public void ALongAnswerStartsAtItsFirstLineAndKeepsClearOfTheScrollBar(Language language)
        {
            Loc.Set(language);
            const string ui = "Assets/_Project/Art/UI/";
            var settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/_Project/Settings/HangarPanel.asset"));
            var go = new GameObject("Quiz panel");
            created.AddRange(new Object[] { go, settings });
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = settings;
            var card = new VisualElement { name = "quiz-root" };
            card.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(ui + "Quiz.uss"));
            document.rootVisualElement.Add(card);
            PanelLanguage.Apply(document.rootVisualElement, AssetDatabase.LoadAssetAtPath<StyleSheet>(ui + "Rtl.uss"));

            string words = string.Concat(Enumerable.Repeat(language == Language.Arabic ? "تغذي البطارية المحركات الأربعة. " : "The battery powers the four motors. ", 40));
            var box = new AssistantBox(new AssistantService("https://example.org/a", new FakeTransport { Body = "{\"answer\":\"" + words + "\",\"suggestions\":[]}" }),
                _ => null, true, true, (() => AssistantText.Quiz, () => "{}"));
            card.Add(box.Root);
            box.Press(0);
            LayOut(card);
            var scroll = box.Root.Q<ScrollView>();
            box.ShowStart(scroll);
            LayOut(card);

            Rect view = scroll.contentViewport.worldBound, bar = scroll.verticalScroller.worldBound, answer = box.Root.Q("assistant-answer").worldBound;
            Assert.Greater(answer.height, view.height, "too long for the box");
            Assert.AreEqual(view.yMin, answer.yMin, 2f, "the first line is at the top");
            Assert.Greater(bar.width, 1f, "there is a scroll bar");
            float gap = language == Language.Arabic ? answer.xMin - bar.xMax : bar.xMin - answer.xMax;
            Assert.GreaterOrEqual(gap, 8f, "the bar stands where the lines end, with some air");
        }

        // Nothing draws a panel in a test, so its layout is asked for.
        static void LayOut(VisualElement element) =>
            element.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(element.panel, null);

        // A class without internet: no button that only says it does not work.
        [Test]
        public void WithoutAnAddressTheGameDoesNotOfferTheHelper()
        {
            var transport = new FakeTransport();
            var none = new AssistantService("", transport);
            var box = new AssistantBox(none, _ => null, true, false, (() => AssistantText.Part, () => "{}"));
            box.Show(true);
            Assert.AreEqual(DisplayStyle.None, box.Root.style.display.value);

            var choice = new Button();
            var row = box.ForChoice(choice, "tmotor-air-40a", _ => { }).Root;
            Assert.AreNotEqual(DisplayStyle.None, row.style.display.value, "the part can still be chosen");
            var seen = row.Query<Button>().ToList().Where(b => b.style.display.value != DisplayStyle.None);
            CollectionAssert.AreEqual(new[] { choice }, seen.ToArray());

            var go = new GameObject("Quiz");
            created.Add(go);
            var quiz = go.AddComponent<QuizPresenter>();
            quiz.Configure(BenchFixture.Create(created), null);
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/Art/UI/Quiz.uxml").Instantiate();
            quiz.Bind(tree);
            quiz.AddAssistant(none);
            Loc.Set(Language.English);
            quiz.Open();
            quiz.Pick(0);
            quiz.Assistant.Press(0);
            Assert.AreEqual(DisplayStyle.None, quiz.Assistant.Root.style.display.value);
            Assert.AreEqual(DisplayStyle.None, tree.Q("quiz-side").style.display.value, "no picture here, so no empty box beside the card");
            StringAssert.DoesNotContain("Helper", tree.Q<Label>("quiz-hint").text);
            Assert.IsEmpty(transport.Sent);
        }

        [Test]
        public void TheHelpersWordsAreTranslated([Values(Language.Turkish, Language.Arabic)] Language language)
        {
            Loc.Set(language);
            Loc.Missing.Clear();
            var shown = new List<string>
            {
                AssistantText.Heading, AssistantText.Why, AssistantText.Fix, AssistantText.Part, AssistantText.Quiz,
                AssistantText.Thinking, AssistantText.Note, QuizText.Hint(true), QuizText.Hint(true, finished: true),
            };
            shown.AddRange(((AssistantProblem[])Enum.GetValues(typeof(AssistantProblem))).Select(AssistantText.Problem));
            Assert.IsEmpty(Loc.Missing, "untranslated: " + string.Join(" | ", Loc.Missing));
            Assert.IsTrue(shown.All(s => s.Length > 0));
            Loc.Set(Language.English);
            StringAssert.Contains("H\u00A0\u00A0Helper", QuizText.Hint(true));
            StringAssert.DoesNotContain("Helper", QuizText.Hint(true, finished: true), "nothing to ask on the score screen");
        }
    }
}
