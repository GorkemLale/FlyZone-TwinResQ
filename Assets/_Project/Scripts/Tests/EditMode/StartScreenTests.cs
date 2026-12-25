using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.UI.Hangar;
using FlyZone.UI.Learning;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.Tests.EditMode
{
    // Issue #146: the start screen, and who the keys belong to while a menu is open.
    public sealed class StartScreenTests
    {
        int frame;

        [SetUp]
        public void SetUp()
        {
            Menus.Reset();
            frame = 0;
            Menus.Frame = () => frame;
        }

        [TearDown]
        public void TearDown()
        {
            StartScreenPresenter.TakeOff = bench => bench.FlyNow();
            SurveySession.Forget();
            SettingsInMemory.Fresh();
            Menus.Reset();
            Menus.Frame = () => Time.frameCount;
            Loc.Set(Language.English);
        }

        [Test]
        public void OnlyTheTopMenuHasTheKeysAndAKeyPressServesOneMenu()
        {
            object start = new object(), settings = new object();
            Assert.IsTrue(Menus.GameHasInput);
            Menus.Open(start);
            Assert.IsFalse(Menus.GameHasInput);
            Assert.IsFalse(Menus.HasInput(start), "not yet: the key that opened it is still going down");
            frame++;
            Assert.IsTrue(Menus.HasInput(start));
            Menus.Open(settings);
            frame++;
            Assert.IsFalse(Menus.HasInput(start));
            Assert.IsTrue(Menus.HasInput(settings));
            Menus.Close(settings);
            Assert.IsFalse(Menus.HasInput(start), "the Esc that closed the settings must not act on the start screen too");
            frame++;
            Assert.IsTrue(Menus.HasInput(start));
            Menus.Close(start);
            Assert.IsFalse(Menus.GameHasInput);
            frame++;
            Assert.IsTrue(Menus.GameHasInput);
            Menus.Close(start);
            Assert.IsTrue(Menus.GameHasInput, "closing twice changes nothing");
        }

        [Test]
        public void TheMenuGoesRoundAndSaysWhichDroneFlies()
        {
            CollectionAssert.AreEqual(new[] { StartItem.Build, StartItem.Fly, StartItem.Quiz, StartItem.Settings, StartItem.Quit }, StartMenu.Items);
            int lines = StartMenu.Items.Length;
            Assert.AreEqual(1, StartMenu.Step(0, 1, lines));
            Assert.AreEqual(4, StartMenu.Step(0, -1, lines));
            Assert.AreEqual(0, StartMenu.Step(4, 1, lines));
            Assert.AreEqual("with a ready-made drone", StartMenu.Note(StartItem.Fly, false));
            Assert.AreEqual("with the drone you built", StartMenu.Note(StartItem.Fly, true));
            Assert.AreEqual("Build your drone", StartMenu.Text(StartItem.Build));
        }

        [Test]
        public void FlyNowOffersEveryMissionAndAWayBack()
        {
            var missions = (MissionChoice[])System.Enum.GetValues(typeof(MissionChoice));
            CollectionAssert.AreEqual(missions.Select(m => (MissionChoice?)m).Append(null), StartMenu.Flights,
                "in the enum's order: the screen marks the line of the last mission by its number");
            Assert.AreEqual(0, StartMenu.Step(2, 1, StartMenu.Flights.Length));
            Assert.AreEqual("Training flight", StartMenu.Text(MissionChoice.Training));
            Assert.AreEqual("Search and rescue", StartMenu.Text(MissionChoice.SearchRescue));
            Assert.AreEqual("Back   (Esc)", StartMenu.Text((MissionChoice?)null));
            Assert.AreEqual(missions.Length, missions.Select(StartMenu.Note).Distinct().Count());
        }

        // The start screen of the garage with its real layout, outside Play mode.
        static (StartScreenPresenter screen, VisualElement tree, List<MissionChoice> flown) OpenScreen()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(FlyZone.EditorTools.HangarSceneBuilder.ScenePath);
            LoadoutSession.Clear();
            SettingsInMemory.Fresh();
            SurveySession.Forget();
            var flown = new List<MissionChoice>();
            StartScreenPresenter.TakeOff = _ =>
            {
                flown.Add(GameSettings.Mission);
                return true;
            };
            var screen = Object.FindFirstObjectByType<StartScreenPresenter>(FindObjectsInactive.Include);
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/Art/UI/StartScreen.uxml").CloneTree();
            screen.Bind(tree);
            screen.Open();
            return (screen, tree, flown);
        }

        const int Fly = (int)StartItem.Fly;

        // Play-test of 2026-12-25: "Fly now" flew the mission chosen on the bench, and nobody asked which.
        [Test]
        public void FlyNowAsksWhichFlightAndFliesTheChosenOne()
        {
            var (screen, tree, flown) = OpenScreen();
            Assert.IsFalse(screen.ChoosesFlight);
            string tagline = tree.Q<Label>("start-tagline").text;

            screen.Activate(Fly);
            Assert.IsTrue(screen.ChoosesFlight);
            Assert.IsEmpty(flown, "first the question");
            Assert.IsFalse(SurveySession.Current.Played, "looking at the choice is not playing");
            Assert.IsTrue(tree.Q("start-root").ClassListContains("is-choosing"));
            Assert.AreEqual("Which flight do you want?", tree.Q<Label>("start-tagline").text);
            Assert.AreEqual((int)MissionChoice.Training, screen.Current);

            screen.Activate((int)MissionChoice.SearchRescue);
            CollectionAssert.AreEqual(new[] { MissionChoice.SearchRescue }, flown);
            Assert.IsTrue(SurveySession.Current.Played);

            screen.Back();
            Assert.IsFalse(screen.ChoosesFlight);
            Assert.IsFalse(tree.Q("start-root").ClassListContains("is-choosing"));
            Assert.AreEqual(tagline, tree.Q<Label>("start-tagline").text);
            screen.Activate(Fly);
            Assert.AreEqual((int)MissionChoice.SearchRescue, screen.Current, "the flight of last time is chosen already");
            screen.Activate((int)MissionChoice.Training);
            CollectionAssert.AreEqual(new[] { MissionChoice.SearchRescue, MissionChoice.Training }, flown);
        }

        [Test]
        public void TheChoiceOfTheFlightCanBeLeftWithoutFlying()
        {
            var (screen, _, flown) = OpenScreen();
            screen.Back();
            Assert.AreEqual((false, 0), (screen.ChoosesFlight, screen.Current), "Esc in the menu itself does nothing");

            screen.Activate(Fly);
            screen.Back(); // Esc
            Assert.AreEqual((false, Fly), (screen.ChoosesFlight, screen.Current), "back on the line the learner came from");

            screen.Activate(Fly);
            screen.Activate(StartMenu.Flights.Length - 1); // its last line
            Assert.AreEqual((false, Fly), (screen.ChoosesFlight, screen.Current));

            screen.Activate(Fly);
            screen.Hide();
            screen.Open();
            Assert.AreEqual((false, 0), (screen.ChoosesFlight, screen.Current), "the screen opens with its menu");
            Assert.IsEmpty(flown);
            Assert.AreEqual(MissionChoice.Training, GameSettings.Mission);
        }

        [Test]
        public void TheSecondClickOfADoubleClickDoesNotPickAFlight()
        {
            var (screen, _, flown) = OpenScreen();
            screen.Click(Fly);
            screen.Click(Fly);
            Assert.IsTrue(screen.ChoosesFlight);
            Assert.IsEmpty(flown);
        }

        [Test]
        public void TheReadyMadeDroneFliesWithoutErrorsOrEstimates()
        {
            var catalog = Catalog.Parse(File.ReadAllText("data/parts/catalog.json"), gameNames: true);
            var build = ReadyDrone.Build(catalog);
            foreach (var pair in ReadyDrone.Parts) Assert.AreEqual(pair.Value, build[pair.Key]);
            CollectionAssert.IsEmpty(build.Findings.Where(f => f.Severity == "error").Select(f => f.Message));
            CollectionAssert.IsEmpty(LoadoutFromBuild.Estimates(build), "the first flight must not need an excuse");
            Assert.IsNotNull(LoadoutFromBuild.Create(build).loadout);
        }

        [Test]
        public void TheGarageSceneHasTheStartScreenInFrontOfEverything()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(FlyZone.EditorTools.HangarSceneBuilder.ScenePath);
            var start = Object.FindFirstObjectByType<StartScreenPresenter>(FindObjectsInactive.Include);
            Assert.IsNotNull(start);
            var settings = Object.FindFirstObjectByType<FlyZone.UI.Missions.SettingsPresenter>(FindObjectsInactive.Include);
            Assert.IsNotNull(settings);
            float front = start.GetComponent<UIDocument>().sortingOrder;
            Assert.Greater(settings.GetComponent<UIDocument>().sortingOrder, front, "the settings open over the start screen");
            // The quiz (#201) opens from the start screen, over it.
            var quiz = Object.FindFirstObjectByType<QuizPresenter>(FindObjectsInactive.Include);
            foreach (var document in Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (document.gameObject != start.gameObject && document.gameObject != settings.gameObject && document.gameObject != quiz.gameObject)
                    Assert.Less(document.sortingOrder, front, document.name);
            foreach (var target in new Object[] { start, Object.FindFirstObjectByType<BenchPanelPresenter>(), Object.FindFirstObjectByType<StartStage>() })
            {
                var property = new SerializedObject(target).GetIterator();
                while (property.NextVisible(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference)
                        Assert.IsNotNull(property.objectReferenceValue, target + "." + property.name);
            }
        }

        [Test]
        public void TheReadyDroneStandsOnTheBenchOnlyWhileTheStartScreenShows()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(FlyZone.EditorTools.HangarSceneBuilder.ScenePath);
            LoadoutSession.Clear();
            var bench = Object.FindFirstObjectByType<AssemblyBench>();
            var stage = Object.FindFirstObjectByType<StartStage>();
            Assert.IsTrue(bench.Untouched);
            stage.Show();
            Assert.IsNotEmpty(bench.PartMounts("motor"), "a finished drone to look at");
            Assert.IsNull(bench.Build.Part("motor"), "the learner's build is still only a frame");
            stage.Hide();
            Assert.IsEmpty(bench.PartMounts("motor"));

            bench.Install("motor", "tmotor-mn3508-kv380");
            Assert.IsFalse(bench.Untouched);
            stage.Show();
            Assert.IsEmpty(bench.PartMounts("battery"), "a learner's own drone is not replaced");
            stage.Hide();
        }
    }
}
