using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
using FlyZone.UI.Hangar;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    // Issue #194: a cased flight controller goes on a vibration damper, screwed to the frame first, then it is pressed
    // onto the damper's double-sided tape. The damper is not chosen on the shelves; it comes with the controller.
    public sealed class DamperTests
    {
        readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            Loc.Set(Language.English);
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        AssemblyBench Bench(string controller)
        {
            var bench = BenchFixture.Create(created);
            bench.Install("frame", "readytosky-zd550");
            Assert.IsTrue(bench.Install("flightController", controller), controller);
            return bench;
        }

        static PartMount Controller(AssemblyBench bench) => bench.Mounts.Single(m => m.slot == "flightController" && m.Shows);

        MountingWorkshop Workshop(AssemblyBench bench)
        {
            var parent = new GameObject("Tools");
            created.Add(parent);
            var go = new GameObject("Workshop");
            created.Add(go);
            var workshop = go.AddComponent<MountingWorkshop>();
            workshop.Configure(null, bench, null, null, null, HangarPartModels.Workshop(parent.transform), null);
            return workshop;
        }

        [Test]
        public void ItIsNotACatalogPartAndItsMassIsUnknown()
        {
            var catalog = Catalog.Parse(File.ReadAllText("data/parts/catalog.json"));
            Assert.IsFalse(catalog.Parts.Any(p => p.Slot == AssemblyGuide.Damper || p.Id.Contains("damper")), "not on the shelves");
            CollectionAssert.DoesNotContain(AssemblyGuide.Order, AssemblyGuide.Damper);
            Assert.IsNull(AssemblyGuide.DamperMassG, "TODO(human): no published mass");
        }

        [Test]
        public void ItComesWithACasedControllerAndGoesWithIt()
        {
            var bench = Bench("holybro-pixhawk-6c");
            var damper = DroneBuildView.Damper(Controller(bench));
            Assert.IsNotNull(damper);
            Assert.AreEqual(4, damper.GetComponentsInChildren<ScrewHole>(true).Length, "four screws into the frame");
            Assert.AreEqual(4, damper.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Ball"));
            Assert.IsNotNull(damper.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Tape"), "the foam pad");
            Assert.IsFalse(damper.Find(DroneBuildView.LinerName).gameObject.activeSelf, "the liner was peeled off");

            // Under the controller's case, on the top plate.
            var model = DroneBuildView.ShownModel(Controller(bench));
            float caseBottom = model.GetComponentsInChildren<Renderer>().Where(r => !r.transform.IsChildOf(damper)).Min(r => r.bounds.min.y);
            float damperTop = damper.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
            Assert.AreEqual(caseBottom, damperTop, .0002f, "the case sits on the tape");

            Assert.IsTrue(bench.Install("flightController", "holybro-pixhawk-6x"));
            Assert.IsNotNull(DroneBuildView.Damper(Controller(bench)), "every cased controller has one");
            Assert.IsTrue(bench.Remove("flightController"));
            Assert.IsFalse(bench.Mounts.Any(m => m.slot == "flightController" && m.Shows), "gone with the controller");
        }

        [Test]
        public void AStackBoardKeepsItsGrommets()
        {
            var bench = Bench("speedybee-f7-v3");
            Assert.IsNull(DroneBuildView.Damper(Controller(bench)));
        }

        [Test]
        public void TheDamperIsScrewedOnFirstThenTheControllerIsPressedOntoItsTape()
        {
            var bench = Bench("holybro-pixhawk-6c");
            var mount = Controller(bench);
            var damper = DroneBuildView.Damper(mount);
            var liner = damper.Find(DroneBuildView.LinerName).gameObject;
            var damperAt = damper.position;
            var workshop = Workshop(bench);
            workshop.Begin(new[] { "flightController" });

            var order = new List<string>();
            bool sawLiner = false, pressed = false;
            for (int i = 0; workshop.Active && i < 20000; i++)
            {
                var job = workshop.Job;
                string slot = job.Step.Slot;
                if (order.LastOrDefault() != slot) order.Add(slot);
                if (slot == AssemblyGuide.Damper)
                {
                    Assert.AreEqual((Fixing.Screws, 4), (job.Step.Fixing, job.Step.Fasteners));
                    var model = DroneBuildView.ShownModel(mount);
                    Assert.IsFalse(model.GetComponentsInChildren<Renderer>().Any(r => !r.transform.IsChildOf(damper)), "the controller waits");
                    Assert.IsTrue(liner.activeInHierarchy, "the tape is still covered");
                    if (job.Stage == MountStage.Fasten && workshop.Points.Count > 0)
                    {
                        Assert.AreEqual(4, workshop.Points.Count);
                        foreach (var (at, _) in workshop.Points)
                            Assert.IsTrue(damper.GetComponentsInChildren<ScrewHole>(true).Any(h =>
                                (mount.mount.parent.InverseTransformPoint(h.transform.position) - at).magnitude < .5f), "into the damper's holes");
                    }
                }
                else
                {
                    Assert.AreEqual("flightController", slot);
                    Assert.AreEqual(Fixing.Press, job.Step.Fixing);
                    Assert.AreEqual(damperAt.y, damper.position.y, 1e-5f, "the damper stays on the frame");
                    if (job.Stage == MountStage.Bring) sawLiner |= liner.activeInHierarchy;
                    else Assert.IsFalse(liner.activeSelf, "peeled before the controller goes on");
                    pressed |= job.Stage == MountStage.Fasten;
                }
                if (job.Stage == MountStage.Turn) workshop.Turn();
                else if (job.Stage == MountStage.Explain) workshop.Continue();
                else workshop.Step(.05f, true);
            }
            Assert.IsFalse(workshop.Active);
            CollectionAssert.AreEqual(new[] { AssemblyGuide.Damper, "flightController" }, order);
            Assert.IsTrue(sawLiner && pressed);
            Assert.IsFalse(liner.activeSelf);
            Assert.AreEqual(damperAt, damper.position, "back as the bench shows it");
            Assert.IsTrue(DroneBuildView.ShownModel(mount).GetComponentsInChildren<Transform>(true)
                .Where(t => t.parent == DroneBuildView.ShownModel(mount).transform).All(t => t.gameObject.activeSelf || t.name == DroneBuildView.LinerName));
        }

        [Test]
        public void TheCardSaysWhatToDoInEveryLanguage()
        {
            var damper = AssemblyGuide.Step(AssemblyGuide.Damper, false);
            var controller = AssemblyGuide.Step("flightController", false);
            StringAssert.Contains("double-sided tape", controller.Action);
            Loc.Missing.Clear();
            foreach (var language in new[] { Language.Turkish, Language.Arabic })
            {
                Loc.Set(language);
                foreach (var text in new[] { damper.Action, damper.How, damper.Why, damper.Mistake, controller.Action })
                    Assert.AreNotEqual(text, Loc.T(text), $"{language}: {text}");
                Assert.AreNotEqual("Vibration damper", MountingViewModel.Title(AssemblyGuide.Damper, 0, 1));
            }
            Loc.Set(Language.English);
            Assert.AreEqual("Vibration damper", MountingViewModel.Title(AssemblyGuide.Damper, 0, 1));
            CollectionAssert.IsEmpty(Loc.Missing);
        }

        [Test]
        public void ABoxOfSpareDampersStandsOnTheWorkbench()
        {
            var bench = new GameObject("Bench");
            created.Add(bench);
            GarageBuilder.Bench(bench.transform, HangarBenchBuilder.TableHeight);
            var box = bench.GetComponentsInChildren<Transform>().Single(t => t.name == "DamperBox");
            var spares = box.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Damper").ToArray();
            Assert.AreEqual(2, spares.Length);
            Assert.IsTrue(spares.All(d => d.Find(DroneBuildView.LinerName).gameObject.activeSelf), "new, still in their liners");
            Assert.IsEmpty(box.GetComponentsInChildren<ScrewHole>(true), "nothing to mount there");
            float floor = box.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.y);
            Assert.AreEqual(HangarBenchBuilder.TableHeight, floor, .002f, "it stands on the table top");
        }
    }
}
