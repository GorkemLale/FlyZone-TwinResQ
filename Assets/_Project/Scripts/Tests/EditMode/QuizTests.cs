using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
using FlyZone.Hangar.Stands;
using FlyZone.UI.Hangar;
using FlyZone.UI.Learning;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.Tests.EditMode
{
    // Issue #201: a quiz from the start screen about what the garage teaches; some questions show their part beside them.
    public sealed class QuizTests
    {
        readonly List<Object> created = new List<Object>();

        static Catalog GameCatalog() => Catalog.Parse(File.ReadAllText("data/parts/catalog.json"), gameNames: true);

        static QuizQuestion Question(string id) => QuizBank.Build(GameCatalog()).Single(q => q.Id == id);

        static string Right(QuizQuestion q) => q.Options[q.Answer].Shown;

        [SetUp]
        public void SetUp() => Menus.Reset();

        [TearDown]
        public void TearDown()
        {
            Menus.Reset();
            Loc.Set(Language.English);
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void TheStartScreenOffersTheQuizAfterFlyNow()
        {
            CollectionAssert.AreEqual(new[] { StartItem.Build, StartItem.Fly, StartItem.Quiz, StartItem.Settings, StartItem.Quit }, StartMenu.Items);
            Assert.AreEqual("Quiz", StartMenu.Text(StartItem.Quiz));
            Assert.IsNull(StartMenu.Note(StartItem.Quiz, true));
        }

        [Test]
        public void EveryQuestionHasOneRightAnswerAndALessonInTheGarage()
        {
            var catalog = GameCatalog();
            var questions = QuizBank.Build(catalog);
            Assert.GreaterOrEqual(questions.Length, 25);
            CollectionAssert.AllItemsAreUnique(questions.Select(q => q.Id));
            Assert.GreaterOrEqual(questions.Count(q => q.Visual), 4, "some are visual");
            Assert.GreaterOrEqual(questions.Count(q => q.Lesson.StartsWith("battery")), 4, "the battery's topics");
            foreach (var q in questions)
            {
                Assert.AreEqual(4, q.Options.Length, q.Id);
                Assert.That(q.Answer, Is.InRange(0, q.Options.Length - 1), q.Id);
                CollectionAssert.AllItemsAreUnique(q.Options.Select(o => o.Shown), q.Id);
                var lesson = Lessons.Get(q.Lesson);
                Assert.IsNotNull(lesson, q.Id);
                Assert.AreEqual(q.Slot, lesson.Slot, "the part shown is from the shelf that teaches it");
                CollectionAssert.Contains(Lessons.For(lesson.Slot), lesson);
                if (q.Visual) Assert.IsTrue(catalog.Parts.Any(p => p.Id == q.PartId && p.Slot == q.Slot), q.Id);
            }
            // The right answer is not always in the same place.
            Assert.AreEqual(4, questions.Select(q => q.Answer).Distinct().Count());
            // Every shelf of the garage teaches something, and the quiz asks about it.
            foreach (var slot in catalog.Parts.Select(p => p.Slot).Distinct())
            {
                Assert.IsNotEmpty(Lessons.For(slot), slot);
                Assert.IsTrue(questions.Any(q => q.Slot == slot), slot);
            }
            foreach (var lesson in Lessons.All)
                Assert.IsTrue(questions.Any(q => q.Lesson == lesson.Id), "every lesson is asked about: " + lesson.Id);
        }

        [Test]
        public void ARoundIsTenQuestionsSpreadOverTheShelves()
        {
            var all = QuizBank.Build(GameCatalog());
            int shelves = all.Select(q => q.Slot).Distinct().Count();
            Assert.AreEqual(10, QuizBank.RoundSize);
            var rounds = Enumerable.Range(0, 20).Select(seed => QuizBank.Draw(all, QuizBank.RoundSize, seed)).ToArray();
            foreach (var round in rounds)
            {
                Assert.AreEqual(QuizBank.RoundSize, round.Length);
                CollectionAssert.AllItemsAreUnique(round.Select(q => q.Id));
                Assert.AreEqual(Mathf.Min(QuizBank.RoundSize, shelves), round.Select(q => q.Slot).Distinct().Count(), "one from each shelf before a second");
            }
            CollectionAssert.AreEqual(rounds[3].Select(q => q.Id), QuizBank.Draw(all, QuizBank.RoundSize, 3).Select(q => q.Id), "the same seed, the same round");
            Assert.Greater(rounds.Select(r => string.Join(",", r.Select(q => q.Id).OrderBy(id => id))).Distinct().Count(), 10, "rounds differ");
            Assert.AreEqual(all.Length, rounds.SelectMany(r => r).Select(q => q.Id).Distinct().Count(), "every question comes up in some round");
            Assert.AreEqual(all.Length, QuizBank.Draw(all, 1000, 1).Length, "a round cannot ask more than the bank holds");
        }

        [Test]
        public void TheNumbersAreWorkedOutFromTheCatalog()
        {
            var catalog = GameCatalog();
            var pack = catalog.Parts.Single(p => p.Id == "tattu-5200mah-4s-35c");
            double amps = pack.CapacityMah.Value / 1000 * (double)pack.Specs["cRating"];
            var c = Question("battery-c");
            Assert.AreEqual(pack.Id, c.PartId, "the C-rating question shows its battery");
            Assert.AreEqual(182, amps, 1e-9);
            Assert.AreEqual("182 A", Right(c));
            Assert.AreEqual("This battery holds 5200 mAh and is rated 35C. At most, how much current can it give without a break?", c.Shown);
            StringAssert.Contains("KV380", Question("motor-kv").Shown);
            StringAssert.StartsWith("This propeller is a 14x4.8.", Question("propeller-pitch").Shown);
            Assert.AreEqual("25.2 V", Right(Question("battery-full")));
            Assert.AreEqual("3.7 V", Right(Question("battery-cell")));
            Assert.AreEqual("8,400 rpm", Right(Question("motor-kv")));
            Assert.AreEqual("33 A", Right(Question("esc-headroom")));
            StringAssert.Contains("12", Question("frame-propeller").Shown, "the smallest catalog propeller too big for it");
            Assert.AreEqual("14.8 V", Right(Question("battery-nominal")));
            Assert.AreEqual("3.5 V", Right(Question("battery-land")));
            Assert.AreEqual("A 4S pack", Right(Question("motor-cells")));
            StringAssert.Contains("3S to 4S", Question("motor-cells").Shown);
            Assert.AreEqual("2.4 times its weight", Right(Question("motor-thrust")), "4 × 3020 g ÷ 5000 g");
            Assert.AreEqual("A small one, such as 5 inches", Right(Question("motor-propeller")));
            StringAssert.Contains("KV1950", Question("motor-propeller").Shown);
            StringAssert.Contains("40 A continuous and 60 A burst", Question("esc-burst").Shown);
            StringAssert.StartsWith("This propeller is a 5x4x3.", Question("propeller-blades").Shown);
            StringAssert.Contains("550 mm", Question("frame-wheelbase").Shown);
            Assert.AreEqual("The height above the ground, up to 12 m", Right(Question("lidar-height")));
            StringAssert.Contains("3-axis", Question("gimbalCamera-gimbal").Shown);
            StringAssert.Contains("165°", Question("camera-fpv").Shown);
            // The flight time is the bench's own: 80% of the pack over four motors' hover current.
            var time = Question("battery-flight-time");
            var (_, metrics) = RulesEngine.Evaluate(new Dictionary<string, string>
            {
                ["battery"] = time.PartId, ["motor"] = "tmotor-mn3508-kv380",
            }, catalog);
            Assert.AreEqual($"About {System.Math.Round(metrics.FlightTimeMin.Value)} minutes", Right(time));
            Assert.AreEqual("About 41 minutes", Right(time));
            Loc.Set(Language.Turkish);
            Assert.AreEqual("Yaklaşık 41 dakika", Right(Question("battery-flight-time")));
            Assert.AreEqual("Ağırlığının 2,4 katı", Right(Question("motor-thrust")));
            Assert.AreEqual("4S batarya", Right(Question("motor-cells")));
            Assert.AreEqual("25,2 V", Right(Question("battery-full")));
            Assert.AreEqual("8.400 dev/dk", Right(Question("motor-kv")));
            StringAssert.Contains("14x4,8", Question("propeller-pitch").Shown);
            // In Arabic a name with a number in it stays one piece, left to right.
            Loc.Set(Language.Arabic);
            StringAssert.Contains("35C", Question("battery-c").Shown);
            StringAssert.Contains("KV380", Question("motor-kv").Shown);
            StringAssert.Contains("14x4.8", Question("propeller-pitch").Shown);
            StringAssert.Contains("5x4x3", Question("propeller-blades").Shown);
            StringAssert.Contains("4S", Right(Question("motor-cells")));
            StringAssert.Contains("3S", Question("motor-cells").Shown);
            // A number and its unit too: 182 A, not A 182.
            StringAssert.StartsWith("\u2066", Right(Question("battery-c")));
            StringAssert.Contains("182 A", Right(Question("battery-c")).Replace("\u2068", "").Replace("\u2069", ""));
        }

        [Test]
        public void AQuestionWhosePartIsNotInTheCatalogIsLeftOut()
        {
            var all = GameCatalog();
            var fewer = new Catalog(all.Parts.Where(p => p.Id != "tattu-5200mah-4s-35c" && p.Id != "holybro-pm07"));
            var ids = QuizBank.Build(fewer).Select(q => q.Id).ToArray();
            CollectionAssert.DoesNotContain(ids, "battery-c");
            CollectionAssert.DoesNotContain(ids, "powerBoard-insulation");
            CollectionAssert.Contains(ids, "battery-cell", "a question without a part stays");
        }

        [Test]
        public void TheSessionCountsRightAnswersOncePerQuestion()
        {
            var questions = QuizBank.Build(GameCatalog()).Take(3).ToArray();
            var session = new QuizSession(questions);
            Assert.IsFalse(session.Next(), "not before an answer");
            Assert.IsTrue(session.Pick(questions[0].Answer));
            Assert.IsTrue(session.Right);
            Assert.IsFalse(session.Pick((questions[0].Answer + 1) % 4), "one answer a question");
            Assert.AreEqual(1, session.Score);
            Assert.IsTrue(session.Next());
            Assert.IsTrue(session.Pick((questions[1].Answer + 1) % 4));
            Assert.IsFalse(session.Right);
            session.Next();
            session.Pick(questions[2].Answer);
            session.Next();
            Assert.IsTrue(session.Finished);
            Assert.IsNull(session.Current);
            Assert.IsFalse(session.Right, "nothing is right once it is over");
            Assert.AreEqual(2, session.Score);
            Assert.AreEqual("You got 2 of 3 right.", QuizText.Score(session.Score, session.Count));
            session.Restart();
            Assert.AreEqual((0, 0, false), (session.Index, session.Score, session.Finished));
        }

        [Test]
        public void TheBatteryCardTeachesTheCRatingAndShowsIt()
        {
            var card = PartDefinitionMapper.Map(Catalog.Parse(File.ReadAllText("data/parts/catalog.json"))).Single(c => c.slot == "battery");
            var pack = card.choices.Single(c => c.id == "tattu-5200mah-4s-35c");
            Assert.AreEqual("35", pack.specs.Single(s => s.label == "Discharge rating").value);
            var liIon = card.choices.Single(c => c.id == "flywoo-explorer-4500mah-6s-liion");
            Assert.AreEqual("TODO(human)", liIon.specs.Single(s => s.label == "Discharge rating").value, "unknown, not guessed");
            CollectionAssert.AreEquivalent(new[] { "battery-c", "battery-cells", "battery-capacity", "battery-chemistry" },
                Lessons.For("battery").Select(l => l.Id));
            foreach (var slot in new[] { "motor", "esc", "propeller", "frame", "powerBoard" })
                Assert.IsNotEmpty(Lessons.For(slot), slot);
        }

        [Test]
        public void EverythingTheQuizSaysIsTranslated([Values(Language.Turkish, Language.Arabic)] Language language)
        {
            var questions = QuizBank.Build(GameCatalog());
            Loc.Missing.Clear();
            Loc.Set(language);
            var shown = new List<string> { StartMenu.Text(StartItem.Quiz), QuizText.Title, QuizText.Count(0, 10), QuizText.Back, Lessons.Heading };
            foreach (bool b in new[] { false, true })
                shown.AddRange(new[] { QuizText.Verdict(b), QuizText.Hint(b), QuizText.NextButton(b, false), QuizText.NextButton(false, b) });
            shown.Add(QuizText.Score(7, 10));
            foreach (var q in questions)
                shown.AddRange(q.Options.Select(o => o.Shown).Prepend(q.Shown));
            foreach (var lesson in Lessons.All)
            {
                shown.AddRange(new[] { Loc.T(lesson.Title), Loc.T(lesson.Text), Lessons.Where(lesson) });
                Assert.AreNotEqual(lesson.Text, Loc.T(lesson.Text), lesson.Id);
            }
            CollectionAssert.IsEmpty(Loc.Missing, string.Join("\n", Loc.Missing));
            Assert.IsFalse(shown.Any(string.IsNullOrEmpty));
        }

        [Test]
        public void ThePartTurnsBesideTheQuestionOnItsOwnLayer()
        {
            EditorSceneManager.OpenScene(FlyZone.EditorTools.HangarSceneBuilder.ScenePath);
            var stage = Object.FindFirstObjectByType<QuizStage>();
            Assert.IsNotNull(stage, "the garage has a quiz stage");
            var wall = Object.FindFirstObjectByType<PartsWall>();
            foreach (var q in QuizBank.Build(GameCatalog()).Where(q => q.Visual))
            {
                Assert.IsTrue(stage.Show(q.Slot, q.PartId), q.PartId);
                Assert.AreEqual(q.PartId, stage.ShownId);
                var renderers = stage.Shown.GetComponentsInChildren<Renderer>();
                Assert.IsNotEmpty(renderers, q.PartId);
                Assert.IsTrue(stage.Shown.GetComponentsInChildren<Transform>(true).All(t => t.gameObject.layer == QuizStage.Layer));
                Assert.IsEmpty(stage.Shown.GetComponentsInChildren<Collider>(true), "it cannot be clicked in the garage");
                Assert.IsNotNull(stage.Picture);
                Assert.AreNotSame(wall.Find(q.Slot, q.PartId).Model, stage.Shown, "a copy: the shelf keeps its own");
            }
            // Framed the same whenever it comes, however far the turntable had turned.
            var battery = QuizBank.Build(GameCatalog()).First(q => q.Visual);
            stage.Show(battery.Slot, battery.PartId);
            var first = stage.CameraAt;
            stage.Turn(3.7f);
            stage.Clear();
            stage.Show(battery.Slot, battery.PartId);
            Assert.Less((stage.CameraAt - first).magnitude, 1e-4f);
            // Its lamps reach the part, never the garage 300 m above.
            foreach (var lamp in stage.Lamps)
            {
                Assert.AreEqual(LightType.Point, lamp.type);
                Assert.Less(lamp.range, 5);
                Assert.Less((lamp.transform.position - stage.Shown.position).magnitude, lamp.range);
            }
            stage.Clear();
            Assert.IsNull(stage.Shown);
            Assert.IsNull(stage.ShownId);
            Assert.IsFalse(stage.Show("battery", "no-such-battery"));
        }

        [Test]
        public void TheGarageOpensTheQuizBetweenTheStartScreenAndTheSettings()
        {
            EditorSceneManager.OpenScene(FlyZone.EditorTools.HangarSceneBuilder.ScenePath);
            var start = Object.FindFirstObjectByType<StartScreenPresenter>(FindObjectsInactive.Include);
            var quiz = Object.FindFirstObjectByType<QuizPresenter>(FindObjectsInactive.Include);
            var settings = Object.FindFirstObjectByType<FlyZone.UI.Missions.SettingsPresenter>(FindObjectsInactive.Include);
            Assert.IsNotNull(quiz);
            int order(Component c) => (int)c.GetComponent<UIDocument>().sortingOrder;
            Assert.Greater(order(quiz), order(start));
            Assert.Less(order(quiz), order(settings));
            foreach (var target in new Object[] { quiz, start, Object.FindFirstObjectByType<QuizStage>() })
            {
                var property = new SerializedObject(target).GetIterator();
                while (property.NextVisible(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference)
                        Assert.IsNotNull(property.objectReferenceValue, target + "." + property.name);
            }
        }

        [Test]
        public void AnsweringMarksTheRightAndTheWrongChoice()
        {
            var bench = BenchFixture.Create(created);
            var go = new GameObject("Quiz");
            created.Add(go);
            var quiz = go.AddComponent<QuizPresenter>();
            quiz.Configure(bench, null);
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/Art/UI/Quiz.uxml").Instantiate();
            quiz.Bind(tree);
            var root = tree.Q("quiz-root");
            Assert.AreEqual(DisplayStyle.None, root.style.display.value, "closed until it is opened");
            quiz.Open();
            Assert.IsTrue(quiz.IsOpen);
            Assert.IsTrue(Menus.AnyOpen, "the garage and the start screen leave the keys to it");
            Assert.AreEqual(Mathf.Min(QuizBank.RoundSize, QuizBank.Build(bench.Catalog).Length), quiz.Session.Count, "a round, not the whole bank");
            var question = quiz.Session.Current;
            var buttons = tree.Query<Button>(className: "quiz-option").ToList();
            Assert.AreEqual(question.Options.Length, buttons.Count);
            Assert.AreEqual(question.Shown, tree.Q<Label>("quiz-prompt").text);
            Assert.AreEqual(DisplayStyle.None, tree.Q("quiz-feedback").style.display.value);
            int wrong = (question.Answer + 1) % question.Options.Length;
            quiz.Pick(wrong);
            Assert.IsTrue(buttons[wrong].ClassListContains("is-wrong"));
            Assert.IsTrue(buttons[question.Answer].ClassListContains("is-right"), "the right one is shown too");
            Assert.AreEqual("Not quite.", tree.Q<Label>("quiz-verdict").text);
            Assert.AreEqual(Lessons.Get(question.Lesson).Text, tree.Q<Label>("quiz-explain").text);
            StringAssert.Contains("shelf", tree.Q<Label>("quiz-where").text);
            quiz.Next();
            Assert.AreEqual(1, quiz.Session.Index);
            while (!quiz.Session.Finished)
            {
                quiz.Pick(quiz.Session.Current.Answer);
                quiz.Next();
            }
            Assert.AreEqual(QuizText.Score(quiz.Session.Count - 1, quiz.Session.Count), tree.Q<Label>("quiz-prompt").text);
            Assert.IsTrue(root.ClassListContains("is-finished"));
            quiz.Next();
            Assert.AreEqual((0, 0), (quiz.Session.Index, quiz.Session.Score), "again, with a new round");
            quiz.Close();
            Assert.IsFalse(quiz.IsOpen);
            Assert.IsFalse(Menus.AnyOpen);
        }
    }
}
