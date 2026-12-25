using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Assistant;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.UI;
using FlyZone.UI.Hangar;
using FlyZone.UI.Learning;
using FlyZone.UI.Missions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Language = FlyZone.Core.Text.Language;

namespace FlyZone.Tests.EditMode
{
    // The learners' survey: buttons only, sent without a name, and nothing is lost without the internet.
    public sealed class SurveyTests
    {
        const string Bank = "data/survey/questions.json", WaitingKey = "FlyZone.SurveyWaiting";

        LearnerTests.RecordingStore store;
        ISettingsStore before;
        LearnerTests.Transport transport;
        ClassService service;

        [SetUp]
        public void SetUp()
        {
            Menus.Reset();
            Learner.Forget();
            SurveySession.Forget();
            before = GameSettings.UseStore(store = new LearnerTests.RecordingStore());
            transport = new LearnerTests.Transport { Body = LearnerTests.Ok };
            service = new ClassService(LearnerTests.Helper, transport);
        }

        [TearDown]
        public void TearDown()
        {
            Learner.Forget();
            SurveySession.Forget();
            Menus.Reset();
            GameSettings.UseStore(before);
            Loc.Set(Language.English);
        }

        static VisualElement StartScreen() =>
            AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/Art/UI/StartScreen.uxml").CloneTree();

        string[] Waiting => store.GetString(WaitingKey, "").Split('\n', StringSplitOptions.RemoveEmptyEntries);

        // The server counts the answers and the class panel shows them by the same file (web/worker/index.test.ts).
        // UPDATE_ASSISTANT=1 writes it anew.
        [Test]
        public void TheServerAndThePanelKnowTheSameQuestions()
        {
            string text = SurveyBank.Export();
            if (Environment.GetEnvironmentVariable("UPDATE_ASSISTANT") == "1") File.WriteAllText(Bank, text);
            Assert.AreEqual(File.ReadAllText(Bank).Replace("\r\n", "\n"), text, Bank + " changed: run with UPDATE_ASSISTANT=1, then the web tests");
            CollectionAssert.AllItemsAreUnique(SurveyBank.Questions.Select(q => q.Id));
            foreach (var question in SurveyBank.Questions)
            {
                Assert.AreEqual(5, question.Count, "one for each of the keys 1 to 5: " + question.Id);
                // The server keeps a sheet as question-answer_question-answer.
                foreach (var word in Enumerable.Range(0, question.Count).Select(question.Value).Append(question.Id)) StringAssert.IsMatch("^[a-z0-9]+$", word);
            }
        }

        [Test]
        public void ALearnerAnswersGoesBackSkipsAndTheSheetGoesOutWithoutAName()
        {
            LearnerTests.SignIn("Ayşe K.", "123", "TURNA-482");
            var tree = StartScreen();
            int changes = 0;
            var card = new SurveyCard(tree.Q("survey-card"), service, () => changes++);
            Button Named(string name) => tree.Q<Button>(name);
            bool Shown(string name) => tree.Q(name).style.display.value == DisplayStyle.Flex;
            string Text(string name) => tree.Q<Label>(name).text;
            List<Button> Options() => tree.Q("survey-options").Query<Button>().ToList();
            Assert.IsFalse(Shown("survey-card"));

            card.Open();
            Assert.IsTrue(card.IsOpen && Shown("survey-card") && Menus.AnyOpen);
            Assert.AreEqual(("I enjoyed the game.", "Question 1 of 7"), (Text("survey-question"), Text("survey-count")));
            Assert.AreEqual(SurveyText.Note, Text("survey-note"));
            Assert.AreEqual(5, Options().Count);
            Assert.IsFalse(Shown("survey-back") || Shown("survey-quit"));
            Assert.AreEqual("Skip   (→)", Named("survey-next").text);

            card.Pick(4);
            card.Pick(0); // the second click of a double click
            Assert.IsTrue(Options()[4].ClassListContains("is-picked"));
            Assert.AreEqual("Question 1 of 7", Text("survey-count"), "the picked answer stays in sight for a moment");
            card.Forward();
            Assert.AreEqual("Question 2 of 7", Text("survey-count"));
            card.Step(-1);
            Assert.IsTrue(Options()[4].ClassListContains("is-picked"), "the answer is still there");
            Assert.AreEqual("Next   (→)", Named("survey-next").text);
            card.Pick(3);
            card.Forward();
            card.Step(1); // the second one is skipped

            card.Close();
            Assert.IsFalse(card.IsOpen || Menus.AnyOpen);
            Assert.IsEmpty(transport.Sent, "half a survey stays here");
            card = new SurveyCard(tree.Q("survey-card"), service, () => changes++); // back from a flight: a new garage
            card.Open();
            Assert.AreEqual("Question 3 of 7", Text("survey-count"));
            for (int i = 0; i < 3; i++)
            {
                card.Pick(i);
                card.Forward();
            }
            Assert.AreEqual(("What did you like most?", SurveyText.Ask(false)), (Text("survey-question"), Text("survey-ask")));
            card.Pick(2);
            card.Forward();
            card.Pick(4);
            transport.Hold = true;
            card.Forward();

            Assert.AreEqual(("Thank you!", SurveyText.Sent(null)), (Text("survey-question"), Text("survey-note")));
            Assert.IsFalse(Shown("survey-back") || Shown("survey-next"));
            transport.Answer();
            Assert.AreEqual(SurveyText.Sent(true), Text("survey-note"));
            Assert.AreEqual("https://example.org/api/survey", transport.Url);
            var sheet = JsonObject.Parse(transport.Sent.Single());
            CollectionAssert.AreEquivalent(new[] { "code", "id", "answers" }, sheet.Keys);
            Assert.AreEqual("TURNA-482", sheet.Text("code"));
            StringAssert.IsMatch("^[0-9a-f]{32}$", sheet.Text("id"));
            CollectionAssert.AreEquivalent(new[] { "fun 4", "build 1", "fly 2", "again 3", "best search", "change nothing" },
                sheet.Object("answers").Select(a => a.Key + " " + a.Value));
            StringAssert.DoesNotContain("Ay", transport.Sent.Single());
            StringAssert.DoesNotContain("123\"", transport.Sent.Single());
            Assert.IsTrue(SurveySession.Current.Finished, "once is enough");
            card.Step(-1);
            Assert.AreEqual("Thank you!", Text("survey-question"));
            card.Close();
            Assert.AreEqual(4, changes, "the start screen follows each opening and closing");
            Assert.IsEmpty(Waiting);

            Learner.SignOut();
            Assert.IsFalse(SurveySession.Current.Finished, "the next learner has a survey of their own");
        }

        [Test]
        public void ASurveyInWhichEverythingWasSkippedSendsNothing()
        {
            LearnerTests.SignIn("Ayşe K.", "123", "TURNA-482");
            var card = new SurveyCard(StartScreen().Q("survey-card"), service, () => { });
            card.Open();
            foreach (var _ in SurveyBank.Questions) card.Step(1);
            Assert.IsFalse(card.IsOpen || SurveySession.Current.Finished);
            Assert.AreEqual(0, SurveySession.Current.Index);
            Assert.IsEmpty(transport.Sent);
        }

        void Send(string answer = "5") => service.SendSurvey(new Dictionary<string, string> { ["fun"] = answer }, arrived => lastArrived = arrived);
        bool? lastArrived;

        [Test]
        public void WithoutTheInternetTheSheetsWaitAndGoOutLater()
        {
            LearnerTests.SignIn("Ayşe K.", "123", "TRUNA-482");
            foreach (long status in new[] { 0L, 401L, 404L, 429L, 502L })
            {
                transport.Status = status;
                Send();
                Assert.AreEqual(false, lastArrived, status.ToString());
            }
            Assert.AreEqual(5, Waiting.Length);
            StringAssert.DoesNotContain("482", store.GetString(WaitingKey, ""), "only answers and random numbers wait");
            string first = Waiting[0];
            transport.Sent.Clear();
            service.CatchUp();
            Assert.AreEqual(1, transport.Sent.Count, "one try is enough to see that it does not work yet");

            LearnerTests.SignIn("Ali V.", "124", "TURNA-482");
            transport.Sent.Clear();
            transport.Status = 200;
            service.CatchUp();
            Assert.AreEqual(5, transport.Sent.Count);
            Assert.AreEqual("{\"code\":\"TURNA-482\"," + first.Substring(1), transport.Sent[0], "with the class code that is right now");
            Assert.AreEqual(5, transport.Sent.Distinct().Count());
            Assert.IsFalse(store.HasKey(WaitingKey));
            service.CatchUp();
            Assert.AreEqual(5, transport.Sent.Count);
        }

        [Test]
        public void ASheetThatNoServerWantsHoldsNothingUpAndTheListIsNotEndless()
        {
            LearnerTests.SignIn("Ayşe K.", "123", "TURNA-482");
            transport.Status = 0;
            for (int i = 0; i < ClassService.MostWaiting + 5; i++) Send((i % 5 + 1).ToString());
            Assert.AreEqual(ClassService.MostWaiting, Waiting.Length);
            transport.Status = 400;
            Send();
            Assert.AreEqual(false, lastArrived);
            Assert.IsEmpty(Waiting);
        }

        [Test]
        public void OnlyAClassHasASurveyAndItIsAskedOnceBeforeLeaving()
        {
            SurveySession.Current.Played = true;
            Assert.IsFalse(service.HasSurvey || SurveySession.Current.AskBeforeLeaving(service), "nobody has signed in on this computer");
            LearnerTests.SignIn("Ayşe K.", "123", "TURNA-482");
            Assert.IsTrue(service.HasSurvey);
            Assert.IsFalse(new ClassService("", transport).HasSurvey);
            Assert.IsFalse(SurveySession.Current.AskBeforeLeaving(service), "nothing played yet: nothing to ask about");
            SurveySession.Current.Played = true;

            var leave = GameExit.Leave;
            int left = 0;
            GameExit.Leave = () => left++;
            try
            {
                var tree = StartScreen();
                var card = new SurveyCard(tree.Q("survey-card"), service, () => { });
                var quit = new QuitButton(new Button(), first: () =>
                {
                    if (!SurveySession.Current.AskBeforeLeaving(service)) return false;
                    card.Open();
                    return true;
                });
                quit.Click();
                Assert.IsTrue(card.IsOpen && !quit.Asking);
                Assert.AreEqual((DisplayStyle.Flex, "Quit game"), (tree.Q("survey-quit").style.display.value, tree.Q<Button>("survey-quit").text));
                card.Close();
                quit.Click();
                Assert.IsTrue(quit.Asking && !card.IsOpen, "the survey does not stand in the way twice");
                quit.Click();
                Assert.AreEqual(1, left);
            }
            finally
            {
                GameExit.Leave = leave;
            }
        }

        [Test]
        public void EveryWordOfTheSurveyIsInEveryLanguage([Values] Language language)
        {
            Loc.Set(language);
            Loc.Missing.Clear();
            var words = SurveyBank.Questions.SelectMany(q => Enumerable.Range(0, q.Count).Select(q.Label).Prepend(q.Shown))
                .Concat(new[]
                {
                    SurveyText.Button, SurveyText.Title, SurveyText.Thanks, SurveyText.Count(0), SurveyText.Ask(true), SurveyText.Ask(false), SurveyText.Note,
                    SurveyText.Back, SurveyText.Forward(true), SurveyText.Forward(false), SurveyText.Close, SurveyText.Quit(true),
                    SurveyText.Sent(null), SurveyText.Sent(true), SurveyText.Sent(false),
                }).ToArray();
            CollectionAssert.AllItemsAreNotNull(words);
            Assert.IsEmpty(Loc.Missing, "untranslated: " + string.Join(" | ", Loc.Missing));
            StringAssert.Contains(language == Language.Arabic ? "→" : "←", SurveyText.Back, "back is where the reader came from");
        }
    }
}
