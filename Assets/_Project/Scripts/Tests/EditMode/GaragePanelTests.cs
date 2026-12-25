using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
using FlyZone.Hangar.Stands;
using FlyZone.UI;
using FlyZone.UI.Hangar;
using FlyZone.UI.Learning;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.Tests.EditMode
{
    /// <summary>The three panels of the garage in the scene as it ships: what they show, and what their buttons do.</summary>
    public sealed class GaragePanelTests
    {
        const string BadEsc = "hobbywing-xrotor-15a"; // for smaller batteries than the ready drone's
        static readonly Language[] Languages = { Language.English, Language.Turkish, Language.Arabic };

        ISettingsStore before;
        AssemblyBench bench;
        PartsWall wall;
        HangarCameraController cameras;
        MountingWorkshop workshop;
        SoundFxPlayer sounds;
        readonly List<MonoBehaviour> awake = new List<MonoBehaviour>();
        VisualElement panel, card, mounting;

        [SetUp]
        public void SetUp()
        {
            Loc.Set(Language.English);
            Menus.Reset();
            LoadoutSession.Clear();
            before = GameSettings.UseStore(new MemorySettingsStore());
            EditorSceneManager.OpenScene(HangarSceneBuilder.ScenePath);
            bench = Object.FindFirstObjectByType<AssemblyBench>();
            wall = Wake<PartsWall>();
            cameras = Wake<HangarCameraController>();
            workshop = Wake<MountingWorkshop>();
            sounds = Wake<SoundFxPlayer>();
            panel = Tree(Wake<BenchPanelPresenter>(), "bench-panel");
            card = Tree(Wake<InfoCardPresenter>(), "info-card");
            mounting = Tree(Wake<MountingPresenter>(), "mounting");
            Wake<UiSoundHooks>();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = awake.Count - 1; i >= 0; i--) Call(awake[i], "OnDisable");
            awake.Clear();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            GameSettings.UseStore(before);
            LoadoutSession.Clear();
            Menus.Reset();
            Loc.Set(Language.English);
        }

        // EditMode does not run OnEnable, which wires the pieces together in the game.
        T Wake<T>() where T : MonoBehaviour
        {
            var piece = Object.FindFirstObjectByType<T>();
            Assert.IsNotNull(piece, "the garage has a " + typeof(T).Name);
            Call(piece, "OnEnable");
            awake.Add(piece);
            return piece;
        }

        static void Call(MonoBehaviour piece, string method) =>
            piece.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(piece, null);

        static VisualElement Tree(Component presenter, string name) => presenter.GetComponent<UIDocument>().rootVisualElement.Q(name);

        // What Enter does to a button that has the focus, and a click to any button.
        static void Press(VisualElement button)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        static bool Shown(VisualElement element) => element.style.display != DisplayStyle.None;

        static string Text(VisualElement root, string name) => root.Q<Label>(name).text;

        void BuildReadyDrone()
        {
            foreach (var part in AssemblyGuide.InOrder(ReadyDrone.Parts.Keys))
                if (bench.Build[part] != ReadyDrone.Parts[part]) Assert.IsTrue(bench.Install(part, ReadyDrone.Parts[part]), part);
        }

        // What Update does in the game, frame by frame, until the part has flown to the bench.
        void Fly(float seconds)
        {
            for (float t = 0; t < seconds; t += .02f)
            {
                foreach (var part in wall.Parts)
                    if (part.enabled) part.Step(.02f);
                workshop.Present(.02f);
            }
        }

        [Test]
        public void AnEmptyBenchCannotFlyAndThePanelLeadsToTheNextPart()
        {
            Assert.AreEqual(BenchPanelViewModel.Slots, panel.Q("slots").Children().Select(r => (string)r.userData));
            Assert.IsFalse(panel.Q<Button>("fly").enabledSelf);
            Assert.IsFalse(panel.ClassListContains("is-ready"));
            Assert.AreEqual("Not ready to fly yet", Text(panel, "status"));
            Assert.AreEqual(bench.FlyBlocker, Text(panel, "fly-reason"), "it says why");
            Assert.IsTrue(panel.ClassListContains("is-compact"), "from afar only the status line, so the shelves can be seen");

            var next = panel.Q<Button>("next");
            Assert.AreEqual("Next part: Motors   (P)", next.text);
            Press(next);
            Assert.AreEqual("motor", cameras.CurrentPart.data.slot);
            Assert.IsFalse(panel.ClassListContains("is-compact"));
            VisualElement Row(string slot) => panel.Q("slots").Children().Single(r => (string)r.userData == slot);
            Assert.IsTrue(Row("motor").ClassListContains("is-current"));

            Press(Row("battery"));
            Assert.AreEqual("battery", cameras.CurrentPart.data.slot, "a row shows its shelf");
            Assert.IsFalse(Row("motor").ClassListContains("is-current"));
            Assert.IsTrue(Row("battery").ClassListContains("is-current") && Row("battery").ClassListContains("is-empty"));

            bench.Install("battery", ReadyDrone.Parts["battery"]);
            Assert.IsFalse(Row("battery").ClassListContains("is-empty"));
            Assert.AreEqual(bench.Build.Part("battery").Name, Text(Row("battery"), "part"));
        }

        [Test]
        public void AFinishedDroneMayFlyAndCanBePutTogetherAgain()
        {
            BuildReadyDrone();
            Assert.IsNull(bench.FlyBlocker);
            Assert.IsTrue(panel.Q<Button>("fly").enabledSelf);
            Assert.IsTrue(panel.ClassListContains("is-ready"));
            StringAssert.StartsWith("Ready to fly", Text(panel, "status"));
            Assert.IsNotEmpty(Text(panel, "fly-reason"), "what it will feel like");
            Assert.IsTrue(panel.Q<Button>("next").ClassListContains("is-off"), "nothing is missing");
            Assert.IsEmpty(panel.Q("findings").Query<Label>(className: "finding-error").ToList());
            StringAssert.Contains("kg", panel.Q("numbers").Q<Label>().text);

            var again = panel.Q<Button>("rebuild");
            Assert.IsTrue(again.ClassListContains("is-off"), "only at the bench");
            cameras.ShowBench();
            workshop.Stop(); // the parts that were put on while the learner stood elsewhere
            Assert.IsTrue(panel.ClassListContains("at-bench"));
            Assert.IsFalse(again.ClassListContains("is-off"));
            Press(again);
            Assert.IsTrue(workshop.Active);
            Assert.IsTrue(panel.ClassListContains("is-working"), "the card of the work takes over");

            // An ESC that this battery would burn: the reason is on the panel, and the helper is offered for it.
            workshop.Stop();
            bench.Remove("esc");
            Assert.IsTrue(bench.Install("esc", BadEsc) || bench.Remove("powerBoard") && bench.Install("esc", BadEsc));
            Assert.IsFalse(panel.Q<Button>("fly").enabledSelf);
            var errors = panel.Q("findings").Query<Label>(className: "finding-error").ToList();
            Assert.IsNotEmpty(errors);
            Assert.IsTrue(errors.All(e => e.text.StartsWith("×  ")), "not by colour alone");
        }

        [Test]
        public void ColoursAndTheMissionAreChosenOnThePanel()
        {
            foreach (var part in DroneLook.Parts)
            {
                var swatches = panel.Q("colours").Q(part.ToString()).Query<Button>().ToList();
                Assert.AreEqual(DroneLook.Choices(part).Length, swatches.Count);
                Press(swatches[2]);
                Assert.AreEqual(2, GameSettings.Look(part));
                Assert.AreSame(swatches[2], swatches.Single(s => s.ClassListContains("is-chosen")));
                StringAssert.Contains(DroneLook.Chosen(part).Name, panel.Q("colours").Q(part.ToString()).Q<Label>().text);
            }

            var mission = panel.Q<Button>("mission");
            GameSettings.SetMission(MissionChoice.Training);
            Assert.AreEqual("Mission: Training flight   (N)", mission.text);
            Assert.IsFalse(Shown(panel.Q("mission-hint")));
            Press(mission);
            Assert.AreEqual(MissionChoice.SearchRescue, GameSettings.Mission);
            Assert.AreEqual("Mission: Search and rescue   (N)", mission.text);
            Assert.IsTrue(Shown(panel.Q("mission-hint")));
            StringAssert.Contains("gimbal camera", Text(panel, "mission-hint"));
        }

        [Test]
        public void ThePanelIsCompleteInEveryLanguage([ValueSource(nameof(Languages))] Language language)
        {
            Loc.Missing.Clear();
            Loc.Set(language);
            Assert.AreEqual(Loc.T("YOUR DRONE"), Text(panel, "title"), "it follows the language at once");
            GameSettings.SetMission(MissionChoice.SearchRescue);
            bench.Install("motor", ReadyDrone.Parts["motor"]);
            bench.Install("esc", BadEsc); // something to complain about
            bench.Install("battery", ReadyDrone.Parts["battery"]);
            bench.Remove("esc"); // something that went back to its shelf
            BuildReadyDrone();
            cameras.ShowBench();
            CollectionAssert.IsEmpty(Loc.Missing, string.Join("\n", Loc.Missing));
            foreach (string name in new[] { "title", "parts-title", "colours-title", "colour-hint", "status", "fly-reason", "controls", "mission-hint" })
                Assert.IsNotEmpty(Text(panel, name), name);
            foreach (string name in new[] { "fly", "mission", "settings-open", "start-open", "rebuild" })
                Assert.IsNotEmpty(panel.Q<Button>(name).text, name);
        }

        [Test]
        public void EveryShelfHasACardWithItsPartsItsLessonsAndWhatTheyChange([ValueSource(nameof(Languages))] Language language)
        {
            Loc.Missing.Clear();
            Loc.Set(language);
            Assert.IsFalse(card.ClassListContains("is-visible"), "no shelf yet");
            foreach (string slot in AssemblyGuide.Order)
            {
                cameras.ShowPart(slot);
                var data = cameras.CurrentPart.data;
                Assert.AreEqual(slot, data.slot);
                Assert.IsTrue(card.ClassListContains("is-visible"), slot);
                Assert.IsNotEmpty(Text(card, "part-name"), slot);
                Assert.IsNotEmpty(Text(card, "description"), slot);
                Assert.AreEqual(Loc.T(data.description), Text(card, "description"), slot);
                Assert.IsNotEmpty(card.Q("specs").Children(), slot);

                var rows = card.Q("choices").Query<Button>().ToList().Where(b => b.userData is string).ToList();
                CollectionAssert.AreEqual(data.choices.Select(c => c.id), rows.Select(r => (string)r.userData), slot);
                foreach (var row in rows)
                    Assert.AreEqual(bench.Build.CanMount(slot, (string)row.userData), row.enabledSelf, slot + ": what does not fit cannot be pressed");
                int lessons = Lessons.For(slot).Count();
                Assert.AreEqual(lessons, card.Q("lessons").Query<Label>("lesson-text").ToList().Count, slot);
                Assert.AreEqual(lessons > 0, Shown(card.Q("lessons")), slot);
                Assert.IsTrue(rows.All(r => r.text.Length > 0), slot);
                Assert.IsTrue(card.Q("choices").Query<Label>("effect").ToList().All(l => l.text.Length > 0), slot);
            }
            CollectionAssert.IsEmpty(Loc.Missing, string.Join("\n", Loc.Missing));
        }

        [Test]
        public void ARowOfTheCardShowsItsPartAndSendsItToTheBench()
        {
            cameras.ShowPart("motor");
            var ids = cameras.CurrentPart.data.choices.Select(c => c.id).ToArray();
            string Name(string id) => bench.Catalog.Parts.Single(p => p.Id == id).Name;
            Button Row(string id) => card.Q("choices").Query<Button>().ToList().Single(b => (string)b.userData == id);

            cameras.LookAt(ids[1]);
            Assert.AreEqual(Name(ids[1]), Text(card, "part-name"), "the values of the part under the pointer");
            Assert.IsTrue(Row(ids[1]).ClassListContains("is-held"));
            cameras.LookAt(ids[0]);
            Assert.AreEqual(Name(ids[0]), Text(card, "part-name"));
            Assert.IsFalse(Row(ids[1]).ClassListContains("is-held"));

            string id = ReadyDrone.Parts["motor"];
            Press(Row(id));
            Assert.AreEqual(id, workshop.Chosen.Id);
            Assert.IsTrue(Row(id).ClassListContains("is-chosen"), "it stands out until it flies");
            Fly(4);
            Assert.AreEqual(id, bench.Build["motor"]);
            Assert.IsFalse(card.ClassListContains("is-visible"), "at the bench the card makes room");

            workshop.Stop();
            cameras.ShowPart("motor");
            Assert.IsTrue(Row(id).ClassListContains("is-installed"));
            StringAssert.Contains("✓ on your drone", Row(id).text);
            Press(card.Q<Button>("remove"));
            Assert.IsNull(bench.Build["motor"]);
            Assert.IsNull(card.Q<Button>("remove"));
            Assert.IsFalse(Row(id).ClassListContains("is-installed"));
        }

        [Test]
        public void TheCardOfTheWorkLeadsFromTheFirstScrewToTheExplanation([ValueSource(nameof(Languages))] Language language)
        {
            Loc.Missing.Clear();
            Loc.Set(language);
            Assert.IsFalse(Shown(mounting), "nothing in hand");
            BuildReadyDrone();
            cameras.ShowBench();
            Assert.IsTrue(workshop.Active);
            Assert.IsTrue(Shown(mounting));
            Button hold = mounting.Q<Button>("hold"), turn = mounting.Q<Button>("turn"), go = mounting.Q<Button>("continue"),
                clockwise = mounting.Q<Button>("clockwise"), counter = mounting.Q<Button>("counter");
            var seen = new HashSet<MountStage>();
            for (int guard = 0; workshop.Active && guard < 20000; guard++)
            {
                var job = workshop.Job;
                seen.Add(job.Stage);
                Assert.IsNotEmpty(Text(mounting, "title"));
                Assert.IsNotEmpty(Text(mounting, "action"));
                Assert.AreEqual(job.Stage == MountStage.Bring || job.Stage == MountStage.Fasten, Shown(hold), job.Stage.ToString());
                Assert.AreEqual(job.Stage == MountStage.Turn, Shown(turn), job.Stage.ToString());
                Assert.AreEqual(job.Stage == MountStage.Choose, Shown(clockwise) && Shown(counter), job.Stage.ToString());
                Assert.AreEqual(job.Stage == MountStage.Explain, Shown(mounting.Q("lesson")), job.Stage.ToString());
                switch (job.Stage)
                {
                    case MountStage.Turn:
                        Press(turn);
                        break;
                    case MountStage.Choose when job.Flipped != null && !job.WrongChoice:
                        // The wrong one first: it says so, and nothing is mounted.
                        Press(job.Clockwise ? counter : clockwise);
                        Assert.IsTrue(job.WrongChoice && mounting.ClassListContains("is-wrong"));
                        break;
                    case MountStage.Choose:
                        Press(job.Clockwise ? clockwise : counter);
                        Assert.AreEqual(MountStage.Fasten, job.Stage);
                        Assert.IsFalse(mounting.ClassListContains("is-wrong"));
                        break;
                    case MountStage.Explain:
                        Assert.AreEqual(Loc.T(job.Step.How), Text(mounting, "how"));
                        Assert.AreEqual(Loc.T(job.Step.Why), Text(mounting, "why"));
                        Assert.AreEqual(Loc.T(job.Step.Mistake), Text(mounting, "mistake"));
                        Assert.IsTrue(go.ClassListContains("is-main"));
                        Press(go);
                        Assert.AreNotSame(job, workshop.Job, "on to the next part");
                        break;
                    default:
                        workshop.Step(.1f, hold: true);
                        break;
                }
            }
            Assert.IsFalse(workshop.Active, "the whole drone is on");
            Assert.IsFalse(Shown(mounting));
            foreach (var stage in new[] { MountStage.Bring, MountStage.Turn, MountStage.Choose, MountStage.Fasten, MountStage.Explain })
                Assert.IsTrue(seen.Contains(stage), stage.ToString());
            CollectionAssert.IsEmpty(Loc.Missing, string.Join("\n", Loc.Missing));
        }

        [Test]
        public void TheGarageIsHeard()
        {
            string Last() => sounds.GetComponents<AudioSource>().Select(s => s.clip).LastOrDefault(c => c)?.name;
            HashSet<string> Heard() => new HashSet<string>(sounds.GetComponents<AudioSource>().Where(s => s.clip).Select(s => s.clip.name));

            Assert.IsNull(Last());
            cameras.ShowPart("battery");
            Assert.IsTrue(Heard().Contains("SFX_" + SoundFx.UiOpen), "a card opens");
            cameras.ShowBench();
            Assert.IsTrue(Heard().Contains("SFX_" + SoundFx.UiClose), "and closes");
            BuildReadyDrone();
            Assert.IsTrue(Heard().Contains("SFX_" + SoundFx.UiSuccess), "the drone is ready");
        }
    }
}
