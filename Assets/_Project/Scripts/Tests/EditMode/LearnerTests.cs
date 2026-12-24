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
    // Issue #213: the learner's name and school number go with a question to the helper, and nowhere else.
    public sealed class LearnerTests
    {
        sealed class RecordingStore : ISettingsStore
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

        sealed class Transport : IAssistantTransport
        {
            public long Status = 200;
            public readonly List<string> Sent = new List<string>();

            public void Post(string url, string json, Action<long, string> done)
            {
                Sent.Add(json);
                done(Status, "{\"answer\":\"Short answer.\",\"suggestions\":[]}");
            }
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
            Assert.AreEqual(Learner.Field.None, Learner.SignIn("  Ayşe   K. ", " ١٢3 ", " TURNA-482 "));
            Assert.AreEqual(("Ayşe K.", "123", "TURNA-482"), (Learner.Current.Name, Learner.Current.Number, Learner.Current.Code));
            Assert.AreEqual("TURNA-482", Learner.SavedCode);
            CollectionAssert.AreEqual(new object[] { "TURNA-482" }, store.Values.Values, "the next learner must not find a name or a number");
        }

        [Test]
        public void WhatIsNotRightIsNamedAndChangesNothing()
        {
            foreach (var name in new[] { "محمد ع.", "Işıl Ö.", "O'Neil J.", "Li" })
                Assert.AreEqual(Learner.Field.None, Learner.SignIn(name, "7", "a1"), name);
            foreach (var (name, number, code, wrong) in new[]
                     {
                         ("", "1", "a", Learner.Field.Name), (null, "1", "a", Learner.Field.Name), ("A", "1", "a", Learner.Field.Name),
                         ("123", "1", "a", Learner.Field.Name), ("<b>Ali</b>", "1", "a", Learner.Field.Name),
                         (new string('a', 31), "1", "a", Learner.Field.Name),
                         ("Ali V.", "", "a", Learner.Field.Number), ("Ali V.", "12a", "a", Learner.Field.Number),
                         ("Ali V.", "-5", "a", Learner.Field.Number), ("Ali V.", "12345678901", "a", Learner.Field.Number),
                         ("Ali V.", "1", " - ", Learner.Field.Code), ("Ali V.", "1", null, Learner.Field.Code),
                     })
                Assert.AreEqual(wrong, Learner.SignIn(name, number, code), $"{name} / {number} / {code}");
            Assert.AreEqual("Li", Learner.Current.Name);
        }

        [Test]
        public void TheLearnerTravelsBesideTheQuestionNotInIt()
        {
            var transport = new Transport();
            var service = new AssistantService("https://example.org/api/assistant", transport);
            string request = AssistantRequest.Part("unitree-l2", Language.English), other = AssistantRequest.Part("tmotor-mn3508-kv380", Language.English);
            service.Ask(request, (_, _) => { });
            Assert.AreEqual(request, transport.Sent.Single(), "nobody signed in: only the question");

            Learner.SignIn("Ayşe \"K\"".Replace("\"", "'"), "123", "TURNA-482");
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
            var service = new AssistantService("https://example.org/api/assistant", transport);
            var problem = AssistantProblem.None;
            void Ask() => service.Ask("{\"a\":1}", (_, p) => problem = p);
            Ask();
            Assert.AreEqual(AssistantProblem.NoName, problem);
            Learner.SignIn("Ayşe K.", "123", "wrong");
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
            Assert.IsFalse(AssistantSettings.AsksWhoPlays(endpoint), "nobody has asked for a name on this computer");
            Learner.SignIn("Ayşe K.", "123", "TURNA-482");
            Learner.Forget();
            Assert.AreEqual(asks, AssistantSettings.AsksWhoPlays(endpoint), "the class code is still there when the game opens again");
        }

        [Test]
        public void AHelperThatWantsANameMakesTheGameAskForOne()
        {
            var transport = new Transport();
            var service = new AssistantService("https://example.org/api/assistant", transport);
            int told = 0;
            Learner.Asked += () => told++;
            service.Ask("{\"a\":1}", (_, _) => { });
            Assert.IsFalse(Learner.Wanted, "an answer without a name: no class");
            transport.Status = 401;
            service.Ask("{\"a\":2}", (_, _) => { });
            Assert.IsTrue(Learner.Wanted);
            Assert.AreEqual(1, told, "the start screen shows its button");
        }

        static VisualElement StartScreen() =>
            AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/Art/UI/StartScreen.uxml").CloneTree();

        [Test]
        public void TheCardTakesANameOrLetsTheLearnerPlayWithoutOne()
        {
            var tree = StartScreen();
            int changes = 0;
            var card = new LearnerCard(tree.Q("learner-card"), () => changes++);
            TextField Field(string name) => tree.Q<TextField>(name);
            Assert.AreEqual(DisplayStyle.None, tree.Q("learner-card").style.display.value);

            card.Open();
            Assert.IsTrue(card.IsOpen && Menus.AnyOpen, "typing a name must not press the game's keys");
            (Field("learner-name").value, Field("learner-number").value, Field("learner-code").value) = ("Ayşe K.", "12b", "TURNA-482");
            Assert.IsFalse(card.Submit());
            Assert.AreEqual(LearnerText.Problem(Learner.Field.Number), tree.Q<Label>("learner-problem").text);
            Assert.AreEqual("Ayşe K.", Field("learner-name").value, "what was right stays");
            Field("learner-number").value = "123";
            Assert.IsTrue(card.Submit());
            Assert.IsFalse(card.IsOpen || Menus.AnyOpen);
            Assert.AreEqual("Ayşe K.   (N)", LearnerText.Button(Learner.Current));

            card.Open();
            Assert.AreEqual(("", "", "TURNA-482"), (Field("learner-name").value, Field("learner-number").value, Field("learner-code").value),
                "the next learner starts empty, with the class code");
            card.Skip();
            Assert.IsNull(Learner.Current, "nobody asks under the last learner's name");
            Assert.AreEqual("Write your name   (N)", LearnerText.Button(null));
            Assert.AreEqual(4, changes, "the start screen follows each opening and closing");
        }

        [Test]
        public void TheCardSaysWhatHappensWithTheNameInEveryLanguage([Values] Language language)
        {
            Loc.Set(language);
            Loc.Missing.Clear();
            var tree = StartScreen();
            var card = new LearnerCard(tree.Q("learner-card"), () => { });
            card.Open();
            foreach (var field in (Learner.Field[])Enum.GetValues(typeof(Learner.Field))) LearnerText.Problem(field);
            LearnerText.Button(null);
            Assert.IsEmpty(Loc.Missing, "untranslated: " + string.Join(" | ", Loc.Missing));
            foreach (var label in tree.Q("learner-card").Query<Label>().ToList().Where(l => l.name != null && l.name.StartsWith("learner-") && l.name != "learner-problem"))
                Assert.IsNotEmpty(label.text, label.name);
            card.Close();
        }
    }
}
