using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.UI.Hangar;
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
            Assert.AreEqual(1, StartMenu.Step(0, 1));
            Assert.AreEqual(4, StartMenu.Step(0, -1));
            Assert.AreEqual(0, StartMenu.Step(4, 1));
            Assert.AreEqual("with a ready-made drone", StartMenu.Note(StartItem.Fly, false));
            Assert.AreEqual("with the drone you built", StartMenu.Note(StartItem.Fly, true));
            Assert.AreEqual("Build your drone", StartMenu.Text(StartItem.Build));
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
