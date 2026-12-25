using System;
using System.Collections.Generic;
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

namespace FlyZone.Tests.EditMode
{
    // Issue #213: the learner's name and school number go to the class's list and along with a question to the helper, and
    // nowhere else.
    public sealed class LearnerTests
    {
        internal sealed class RecordingStore : ISettingsStore
        {
            public readonly Dictionary<string, object> Values = new Dictionary<string, object>();
            public bool HasKey(string key) => Values.ContainsKey(key);
            public int GetInt(string key, int fallback) => Values.TryGetValue(key, out var v) ? (int)v : fallback;
            public float GetFloat(string key, float fallback) => Values.TryGetValue(key, out var v) ? (float)v : fallback;
            public string GetString(string key, string fallback) => Values.TryGetValue(key, out var v) ? (string)v : fallback;
            public void SetInt(string key, int value) => Values[key] = value;
            public void SetFloat(string key, float value) => Values[key] = value;
            public void SetString(string key, string value) => Values[key] = value;
            public void DeleteKey(string key) => Values.Remove(key);
            public void Save() { }
        }

        /// <summary>Our server: remembers what came and answers at once, or on Answer() while Hold.</summary>
        internal sealed class Transport : IAssistantTransport
        {
            public long Status = 200;
            public string Body = "{\"answer\":\"Short answer.\",\"suggestions\":[]}";
            public bool Hold;
            public string Url;
            public readonly List<string> Sent = new List<string>();
            readonly Queue<Action<long, string>> held = new Queue<Action<long, string>>();

            public void Post(string url, string json, Action<long, string> done)
            {
                Url = url;
                Sent.Add(json);
                if (Hold) held.Enqueue(done);
                else done(Status, Body);
            }

            public void Answer() => held.Dequeue()(Status, Body);
        }

        internal const string Helper = "https://example.org/api/assistant", Ok = "{\"ok\":true}";

        internal static Learner.Field SignIn(string name, string number, string code)
        {
            var wrong = Learner.Read(name, number, code, out var learner);
            learner?.SignIn();
            return wrong;
        }

        RecordingStore store;
        ISettingsStore before;

        [SetUp]
        public void SetUp()
        {
            Menus.Reset();
            Learner.Forget();
            before = GameSettings.UseStore(store = new RecordingStore());
        }

        [TearDown]
        public void TearDown()
        {
            Learner.Forget();
            Menus.Reset();
            GameSettings.UseStore(before);
            Loc.Set(Language.English);
        }

        [Test]
        public void OnlyTheClassCodeStaysOnTheComputer()
        {
            Assert.AreEqual(Learner.Field.None, SignIn("  Ayşe   K. ", " ١٢3 ", " TURNA-482 "));
            Assert.AreEqual(("Ayşe K.", "123", "TURNA-482"), (Learner.Current.Name, Learner.Current.Number, Learner.Current.Code));
            Assert.AreEqual("TURNA-482", Learner.SavedCode);
            CollectionAssert.AreEqual(new object[] { "TURNA-482" }, store.Values.Values, "the next learner must not find a name or a number");
        }

        [Test]
        public void WhatIsNotRightIsNamedAndChangesNothing()
        {
            foreach (var name in new[] { "محمد ع.", "Işıl Ö.", "O'Neil J.", "Li" })
                Assert.AreEqual(Learner.Field.None, SignIn(name, "7", "a1"), name);
            foreach (var (name, number, code, wrong) in new[]
                     {
                         ("", "1", "a", Learner.Field.Name), (null, "1", "a", Learner.Field.Name), ("A", "1", "a", Learner.Field.Name),
                         ("123", "1", "a", Learner.Field.Name), ("<b>Ali</b>", "1", "a", Learner.Field.Name),
                         (new string('a', 31), "1", "a", Learner.Field.Name),
                         ("Ali V.", "", "a", Learner.Field.Number), ("Ali V.", "12a", "a", Learner.Field.Number),
                         ("Ali V.", "-5", "a", Learner.Field.Number), ("Ali V.", "12345678901", "a", Learner.Field.Number),
                         ("Ali V.", "1", " - ", Learner.Field.Code), ("Ali V.", "1", null, Learner.Field.Code),
                     })
                Assert.AreEqual(wrong, SignIn(name, number, code), $"{name} / {number} / {code}");
            Assert.AreEqual("Li", Learner.Current.Name);
        }

        [Test]
        public void TheLearnerTravelsBesideTheQuestionNotInIt()
        {
            var transport = new Transport();
            var service = new AssistantService(Helper, transport);
            string request = AssistantRequest.Part("unitree-l2", Language.English), other = AssistantRequest.Part("tmotor-mn3508-kv380", Language.English);
            service.Ask(request, (_, _) => { });
            Assert.AreEqual(request, transport.Sent.Single(), "nobody signed in: only the question");

            SignIn("Ayşe 'K'", "123", "TURNA-482");
            service.Ask(request, (_, _) => { });
            Assert.AreEqual(1, transport.Sent.Count, "an answer the game already has costs nobody anything");
            service.Ask(other, (_, _) => { });
            var sent = JsonObject.Parse(transport.Sent.Last());
            CollectionAssert.AreEquivalent(new[] { "ask", "part", "language", "learner" }, sent.Keys);
            var learner = sent.Object("learner");
            Assert.AreEqual(("Ayşe 'K'", "123", "TURNA-482"), (learner.Text("name"), learner.Text("number"), learner.Text("code")));
            Assert.AreEqual("{\"learner\":{\"name\":\"Ayşe 'K'\",\"number\":\"123\",\"code\":\"TURNA-482\"}}", Learner.Current.Sign("{}"));
        }

        [Test]
        public void TheHelperSaysWhyItDoesNotAnswerThisLearner()
        {
            var transport = new Transport { Status = 401 };
            var service = new AssistantService(Helper, transport);
            var problem = AssistantProblem.None;
            void Ask() => service.Ask("{\"a\":1}", (_, p) => problem = p);
            Ask();
            Assert.AreEqual(AssistantProblem.NoName, problem);
            SignIn("Ayşe K.", "123", "wrong");
            Ask();
            Assert.AreEqual(AssistantProblem.WrongCode, problem);
            transport.Status = 403;
            Ask();
            Assert.AreEqual(AssistantProblem.UsedUp, problem);
            transport.Status = 200;
            Ask();
            Assert.AreEqual(AssistantProblem.None, problem, "a refusal is not remembered");
        }

        // The helper is on everywhere, but only a class wants names. Offline and without a helper a name would be of no use.
        [TestCase("", false)]
        [TestCase("http://127.0.0.1:5173/api/assistant", false)]
        [TestCase("https://example.org/api/assistant", true)]
        public void TheGameAsksWhoPlaysOnlyInAClassWithAHelperOnTheInternet(string endpoint, bool asks)
        {
            Assert.IsFalse(AssistantSettings.AsksWhoPlays(endpoint), "nobody has signed in on this computer");
            SignIn("Ayşe K.", "123", "TURNA-482");
            Learner.Forget();
            Assert.AreEqual(asks, AssistantSettings.AsksWhoPlays(endpoint), "the class code is still there when the game opens again");
        }

        [Test]
        public void SigningInPutsTheLearnerOnTheClasssList()
        {
            var transport = new Transport { Body = Ok };
            var service = new ClassService(Helper, transport);
            Assert.IsTrue(service.SetUp);
            Assert.IsFalse(new ClassService("", transport).SetUp, "no server, no class");
            Learner.Read("Ayşe K.", "123", "TURNA-482", out var learner);
            JoinResult Join()
            {
                JoinResult? result = null;
                service.Join(learner, r => result = r);
                return result.Value;
            }
            Assert.AreEqual(JoinResult.Listed, Join());
            Assert.AreEqual("https://example.org/api/join", transport.Url);
            Assert.AreEqual("{\"learner\":{\"name\":\"Ayşe K.\",\"number\":\"123\",\"code\":\"TURNA-482\"}}", transport.Sent.Single());
            foreach (var (status, result) in new[]
                     {
                         (401L, JoinResult.WrongCode), (404L, JoinResult.NoClass), (0L, JoinResult.Later), (429L, JoinResult.Later), (502L, JoinResult.Later),
                     })
            {
                transport.Status = status;
                Assert.AreEqual(result, Join(), status.ToString());
            }
            (transport.Status, transport.Body) = (200, "<html>Log in to the school's network</html>");
            Assert.AreEqual(JoinResult.Later, Join(), "somebody else answered");
        }

        [Test]
        public void ASignInThatDidNotArriveIsSentAgainAsLongAsTheLearnerPlays()
        {
            var transport = new Transport { Status = 0, Body = null };
            var service = new ClassService(Helper, transport);
            Learner.Read("Ayşe K.", "123", "TURNA-482", out var learner);
            service.Join(learner, _ => { });
            learner.SignIn();
            service.CatchUp();
            Assert.AreEqual(2, transport.Sent.Count);
            (transport.Status, transport.Body) = (200, Ok);
            service.CatchUp();
            service.CatchUp();
            Assert.AreEqual(3, transport.Sent.Count, "it arrived: once is enough");
            Assert.AreEqual(1, transport.Sent.Distinct().Count());

            transport.Status = 0;
            service.Join(learner, _ => { });
            Learner.SignOut();
            service.CatchUp();
            Assert.AreEqual(4, transport.Sent.Count, "nobody's name is sent after the learner has left");
        }

        static VisualElement StartScreen() =>
            AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/Art/UI/StartScreen.uxml").CloneTree();

        [Test]
        public void TheCardTakesANameOrLetsTheLearnerPlayWithoutOne()
        {
            var tree = StartScreen();
            int changes = 0;
            var card = new LearnerCard(tree.Q("learner-card"), new ClassService(Helper, new Transport { Body = Ok }), () => changes++);
            TextField Field(string name) => tree.Q<TextField>(name);
            Assert.AreEqual(DisplayStyle.None, tree.Q("learner-card").style.display.value);

            card.Open();
            Assert.IsTrue(card.IsOpen && Menus.AnyOpen, "typing a name must not press the game's keys");
            (Field("learner-name").value, Field("learner-number").value, Field("learner-code").value) = ("Ayşe K.", "12b", "TURNA-482");
            card.Submit();
            Assert.IsTrue(card.IsOpen);
            Assert.AreEqual(LearnerText.Problem(Learner.Field.Number), tree.Q<Label>("learner-problem").text);
            Assert.AreEqual("Ayşe K.", Field("learner-name").value, "what was right stays");
            Field("learner-number").value = "123";
            card.Submit();
            Assert.IsFalse(card.IsOpen || Menus.AnyOpen);
            Assert.AreEqual("Ayşe K.   (N)", LearnerText.Button(Learner.Current));

            card.Open();
            Assert.AreEqual(("", "", "TURNA-482"), (Field("learner-name").value, Field("learner-number").value, Field("learner-code").value),
                "the next learner starts empty, with the class code");
            card.Skip();
            Assert.IsNull(Learner.Current, "nobody asks under the last learner's name");
            Assert.AreEqual("Class sign-in   (N)", LearnerText.Button(null));
            Assert.AreEqual(4, changes, "the start screen follows each opening and closing");
        }

        [Test]
        public void TheCardWaitsForTheClasssListAndSaysWhatIsNotRight()
        {
            var tree = StartScreen();
            var transport = new Transport { Hold = true, Status = 401, Body = "{\"error\":\"\"}" };
            var card = new LearnerCard(tree.Q("learner-card"), new ClassService(Helper, transport), () => { });
            var play = tree.Q<Button>("learner-play");
            var problem = tree.Q<Label>("learner-problem");
            void Send()
            {
                card.Submit();
                Assert.AreEqual((LearnerText.Checking, false), (play.text, play.enabledSelf));
                card.Submit(); // Enter once more changes nothing
                transport.Answer();
            }
            card.Open();
            foreach (var (name, text) in new[] { ("learner-name", "Ayşe K."), ("learner-number", "123"), ("learner-code", "TURNE") }) tree.Q<TextField>(name).value = text;
            Send();
            Assert.AreEqual((true, LearnerText.Play, true), (card.IsOpen, play.text, play.enabledSelf));
            Assert.AreEqual((LearnerText.Refused(JoinResult.WrongCode), DisplayStyle.Flex), (problem.text, problem.style.display.value));
            Assert.IsNull(Learner.Current);
            Assert.IsFalse(Learner.InClass, "a wrong code is not kept");
            transport.Status = 404;
            Send();
            Assert.AreEqual(LearnerText.Refused(JoinResult.NoClass), problem.text);
            transport.Status = 0;
            Send();
            Assert.IsFalse(card.IsOpen, "without the internet the learner plays all the same");
            Assert.AreEqual("Ayşe K.", Learner.Current.Name);
            Assert.AreEqual(3, transport.Sent.Count);

            card.Open();
            foreach (var (name, text) in new[] { ("learner-name", "Ali V."), ("learner-number", "7") }) tree.Q<TextField>(name).value = text;
            card.Submit();
            card.Skip();
            (transport.Status, transport.Body) = (200, Ok);
            transport.Answer();
            Assert.IsNull(Learner.Current, "an answer that comes after Esc signs nobody in");
        }

        [Test]
        public void TheCardSaysWhatHappensWithTheNameInEveryLanguage([Values] Language language)
        {
            Loc.Set(language);
            Loc.Missing.Clear();
            var tree = StartScreen();
            var card = new LearnerCard(tree.Q("learner-card"), new ClassService(Helper, new Transport()), () => { });
            card.Open();
            foreach (var field in (Learner.Field[])Enum.GetValues(typeof(Learner.Field))) LearnerText.Problem(field);
            foreach (var why in new[] { JoinResult.WrongCode, JoinResult.NoClass }) LearnerText.Refused(why);
            Assert.IsNotEmpty(LearnerText.Checking);
            LearnerText.Button(null);
            Assert.IsEmpty(Loc.Missing, "untranslated: " + string.Join(" | ", Loc.Missing));
            foreach (var label in tree.Q("learner-card").Query<Label>().ToList().Where(l => l.name != null && l.name.StartsWith("learner-") && l.name != "learner-problem"))
                Assert.IsNotEmpty(label.text, label.name);
            card.Close();
        }
    }
}
