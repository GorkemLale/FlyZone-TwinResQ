using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.UI.Hangar;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    // Issue #135: the learner puts every part on by hand, in building order, and learns why it goes there.
    public sealed class MountingTests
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

        static void Bring(MountingJob job) => job.Tick(MountingJob.BringSeconds + .01f, false);
        static void FastenOne(MountingJob job) => job.Tick(MountingJob.PressSeconds + .01f, true);

        [Test]
        public void ScrewsOnlyTurnWhileTheKeyIsHeldAndEveryArmGetsAllOfThem()
        {
            var job = new MountingJob(AssemblyGuide.Step("motor", false), 4);
            Assert.AreEqual(MountStage.Bring, job.Stage);
            job.Tick(.1f, true);
            Assert.AreEqual(MountStage.Bring, job.Stage, "the part has to arrive first");
            Bring(job);
            job.Tick(5, false);
            Assert.AreEqual((MountStage.Fasten, 0, 0f), (job.Stage, job.Fastener, job.Progress), "nothing turns by itself");

            int screws = 0;
            float done = 0;
            while (job.Stage != MountStage.Explain && screws < 100)
            {
                if (job.Stage == MountStage.Bring) Bring(job);
                FastenOne(job);
                screws++;
                Assert.Greater(job.Done, done, "the bar only moves forward");
                done = job.Done;
            }
            Assert.AreEqual(16, screws, "four screws on each of four arms");
            Assert.AreEqual(1f, job.Done);
            job.Finish();
            Assert.AreEqual(MountStage.Finished, job.Stage);
        }

        [Test]
        public void APartWithAnArrowMustPointToTheFrontBeforeItIsFixed([Values(1, 2, 3)] int misturn)
        {
            var job = new MountingJob(AssemblyGuide.Step("flightController", false), 1, null, () => misturn);
            Bring(job);
            Assert.AreEqual(MountStage.Turn, job.Stage);
            FastenOne(job);
            Assert.AreEqual(MountStage.Turn, job.Stage, "holding the key does not help while it points the wrong way");
            for (int turns = misturn; turns < 4; turns++)
            {
                Assert.AreEqual(MountStage.Turn, job.Stage);
                Assert.IsTrue(job.Turn());
            }
            Assert.AreEqual((MountStage.Fasten, 0), (job.Stage, job.QuarterTurns));
            Assert.IsFalse(job.Turn(), "once right, it stays");
        }

        [Test]
        public void OnlyThePropellerThatMatchesTheMotorGoesOn()
        {
            var job = new MountingJob(AssemblyGuide.Step("propeller", false), 4, i => i % 2 == 1);
            for (int i = 0; i < 4; i++)
            {
                Bring(job);
                Assert.AreEqual(MountStage.Choose, job.Stage);
                Assert.IsFalse(job.Choose(i % 2 == 0));
                Assert.IsTrue(job.WrongChoice);
                Assert.AreEqual(MountStage.Choose, job.Stage, "the wrong one does not go on");
                Assert.IsTrue(job.Choose(i % 2 == 1));
                Assert.IsFalse(job.WrongChoice);
                FastenOne(job);
            }
            Assert.AreEqual(MountStage.Explain, job.Stage);
        }

        [Test]
        public void TheGuideCoversEverySlotInBuildingOrder()
        {
            var catalog = Catalog.Parse(File.ReadAllText("data/parts/catalog.json"));
            CollectionAssert.AreEquivalent(catalog.Parts.Select(p => p.Slot).Distinct(), AssemblyGuide.Order);
            CollectionAssert.AreEqual(new[] { "motor", "gnss", "battery" }, AssemblyGuide.InOrder(new[] { "battery", "gnss", "motor" }));

            var has = new HashSet<string>();
            var asked = new List<string>();
            while (AssemblyGuide.Next(has.Contains) is string next)
            {
                asked.Add(next);
                has.Add(next);
            }
            CollectionAssert.AreEqual(new[] { "frame", "motor", "esc", "flightController", "receiver", "camera", "propeller", "battery" }, asked);
            Assert.Less(System.Array.IndexOf(AssemblyGuide.Order, "motor"), System.Array.IndexOf(AssemblyGuide.Order, "propeller"));
            Assert.AreEqual("battery", AssemblyGuide.Order.Last(), "power comes last");
        }

        static IEnumerable<MountingStep> Steps() =>
            AssemblyGuide.Order.SelectMany(s => new[] { AssemblyGuide.Step(s, false), AssemblyGuide.Step(s, true) }).Where(s => s != null);

        [Test]
        public void EveryTextOfTheLessonHasATurkishTranslation()
        {
            foreach (var step in Steps())
                foreach (var text in new[] { step.Action, step.How, step.Why, step.Mistake })
                {
                    Assert.IsNotEmpty(text, step.Slot);
                    Assert.IsTrue(Turkish.Strings.ContainsKey(text), $"{step.Slot}: {text}");
                }
            Loc.Missing.Clear();
            Loc.Set(Language.Turkish);
            foreach (var step in Steps())
            {
                Assert.IsNotEmpty(MountingViewModel.Title(step.Slot, 0, 4));
                Assert.IsNotEmpty(MountingViewModel.HoldButton(step.Fixing));
                foreach (MountStage stage in System.Enum.GetValues(typeof(MountStage)))
                    foreach (bool clockwise in new[] { true, false })
                        foreach (bool wrong in new[] { true, false })
                            Assert.IsNotEmpty(MountingViewModel.Action(step, stage, clockwise, wrong));
            }
            Assert.AreEqual("Motorlar: 2 / 4", MountingViewModel.Title("motor", 1, 4));
            Assert.AreEqual("Sıradaki parça: ESC'ler   (P)", MountingViewModel.NextPart("esc"));
            Assert.IsNull(MountingViewModel.NextPart(null));
            CollectionAssert.IsEmpty(Loc.Missing);
        }

        static readonly (string slot, string id)[] Zd550 =
        {
            ("motor", "tmotor-mn3508-kv380"), ("esc", "tmotor-air-40a"), ("propeller", "tmotor-p14x4-8-cf"), ("battery", "tattu-10000mah-6s-25c"),
            ("flightController", "holybro-pixhawk-6c"), ("receiver", "radiomaster-rp1-v2"), ("gnss", "holybro-m10-gps-v2"), ("camera", "caddx-ratel-2"),
            ("companionComputer", "modalai-voxl-2"), ("gimbalCamera", "siyi-zr10"), ("lidar", "unitree-l2"),
        };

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

        static void Work(MountingWorkshop workshop, System.Action<MountingWorkshop> look = null)
        {
            for (int i = 0; workshop.Active && i < 20000; i++)
            {
                var job = workshop.Job;
                look?.Invoke(workshop);
                if (job.Stage == MountStage.Turn) workshop.Turn();
                else if (job.Stage == MountStage.Choose) workshop.Choose(job.Clockwise);
                else if (job.Stage == MountStage.Explain) workshop.Continue();
                else workshop.Step(.05f, true);
            }
            Assert.IsFalse(workshop.Active, "the work comes to an end");
        }

        [Test]
        public void TheWholeDroneGoesTogetherAndEndsExactlyAsTheBenchShowsIt([Values("readytosky-zd550", "tbs-source-one-v5")] string frame)
        {
            var bench = BenchFixture.Create(created);
            Assume.That(bench.Catalog.Parts.Any(p => p.Id == frame), "frame in the catalog");
            bench.Install("frame", frame);
            foreach (var (slot, id) in Zd550) Assert.IsTrue(bench.Install(slot, id), id);
            var drone = bench.Mounts[0].mount.parent;
            (Vector3, Quaternion, Vector3, bool)[] Poses() => bench.Mounts
                .Select(m => (m.mount.localPosition, m.mount.localRotation, m.mount.localScale, m.Shows)).ToArray();
            var before = Poses();
            var droneAt = drone.localPosition;
            int children = drone.childCount;

            var workshop = Workshop(bench);
            workshop.Begin(Zd550.Select(p => p.slot).Append("frame"));
            Assert.AreEqual("motor", workshop.Job.Step.Slot, "motors first");
            Assert.AreEqual(1, bench.Mounts.Count(m => m.slot != "frame" && m.Shows), "the other parts are still off the drone");

            var order = new List<string>();
            float table = bench.transform.TransformPoint(Vector3.up * bench.RestHeight).y;
            Work(workshop, w =>
            {
                string slot = w.Job.Step.Slot;
                if (order.LastOrDefault() != slot) order.Add(slot);
                foreach (var m in bench.Mounts.Where(m => m.slot == slot && m.Shows))
                    Assert.Greater(m.mount.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.y), table - .004f, slot + " goes through the table");
            });
            CollectionAssert.AreEqual(AssemblyGuide.Order.Where(s => s != "frame"), order);
            Assert.AreEqual(droneAt, drone.localPosition);
            CollectionAssert.AreEqual(before, Poses());
            Assert.AreEqual(children, drone.childCount, "no tools or screws stay behind");
        }

        [Test]
        public void TheTopPlateIsOffWhileTheBoardsGoInAndBackOnAfterwards()
        {
            var bench = BenchFixture.Create(created);
            bench.Install("frame", "tbs-source-one-v5");
            foreach (var (slot, id) in new[] { ("motor", "tmotor-velox-v2207-v3-kv1950"), ("esc", "speedybee-bls-50a-4in1"), ("flightController", "speedybee-f7-v3"),
                         ("receiver", "radiomaster-rp1-v2"), ("camera", "caddx-ant"), ("battery", "tattu-rline-v3-1300mah-6s-120c") })
                Assert.IsTrue(bench.Install(slot, id), id);
            var frame = bench.Mounts.First(m => m.slot == "frame").mount;
            var plate = frame.GetComponentsInChildren<Renderer>().Single(r => r.name == "TopPlate");
            var open = new HashSet<string>();
            var workshop = Workshop(bench);
            workshop.Begin(AssemblyGuide.Order);
            Work(workshop, w =>
            {
                Assert.AreEqual(!w.LidOpen, plate.enabled);
                if (w.LidOpen) open.Add(w.Job.Step.Slot);
            });
            CollectionAssert.AreEquivalent(new[] { "esc", "flightController", "receiver", "camera" }, open);
            Assert.IsTrue(frame.GetComponentsInChildren<Renderer>().All(r => r.enabled), "the frame is whole again");

            // On a finished drone the battery is put aside with the plate, or the work inside could not be seen.
            var battery = bench.Mounts.First(m => m.slot == "battery" && m.Shows).mount;
            workshop.Begin(new[] { "receiver" });
            Assert.IsTrue(workshop.LidOpen);
            Assert.IsFalse(battery.GetComponentsInChildren<Renderer>().Any(r => r.enabled));
            workshop.Stop();
            Assert.IsTrue(battery.GetComponentsInChildren<Renderer>().All(r => r.enabled));
            Assert.IsTrue(plate.enabled);
        }

        [Test]
        public void LeavingEarlyLosesNoPartAndOffersTheRestNextTime()
        {
            var bench = BenchFixture.Create(created);
            foreach (var (slot, id) in Zd550) bench.Install(slot, id);
            var workshop = Workshop(bench);
            workshop.Begin(new[] { "battery", "motor", "gnss" });
            Assert.AreEqual(2, workshop.Waiting);
            workshop.Step(MountingJob.BringSeconds + .01f, false);
            workshop.Continue(); // skips the motors
            Assert.AreEqual("gnss", workshop.Job.Step.Slot);
            Assert.AreEqual(4, bench.PartMounts("motor").Length, "skipped parts are on all the same");

            workshop.Stop();
            Assert.IsFalse(workshop.Active);
            foreach (var (slot, _) in Zd550) Assert.Greater(bench.PartMounts(slot).Length, 0, slot);
            CollectionAssert.AreEqual(new[] { "gnss", "battery" }, workshop.queue.Take());
        }

        [Test]
        public void ThePropellersGoOnTheMotorsThatTurnTheirWay()
        {
            var bench = BenchFixture.Create(created);
            var props = bench.Mounts.Where(m => m.slot == "propeller").ToArray();
            // Front-left and rear-right, seen from above, as in the pre-flight check.
            CollectionAssert.AreEqual(new[] { false, true, false, true }, props.Select(MountingWorkshop.TurnsClockwise));
        }

        [Test]
        public void ScrewsAndNutsSitOnThePartTheyHold()
        {
            var bench = BenchFixture.Create(created);
            foreach (var (slot, id) in Zd550) bench.Install(slot, id);
            var workshop = Workshop(bench);
            var drone = bench.Mounts[0].mount.parent;
            workshop.Begin(Zd550.Select(p => p.slot));
            int checkedParts = 0;
            Work(workshop, w =>
            {
                if (w.Job.Stage != MountStage.Explain || w.Job.Step.Fixing == Fixing.Press || w.Job.Step.Fixing == Fixing.Strap) return;
                checkedParts++;
                var mount = bench.Mounts.Last(m => m.slot == w.Job.Step.Slot && m.Shows);
                var box = new Bounds(drone.InverseTransformPoint(mount.mount.GetComponentInChildren<Renderer>().bounds.center), Vector3.zero);
                foreach (var r in mount.mount.GetComponentsInChildren<Renderer>())
                    box.Encapsulate(new Bounds(drone.InverseTransformPoint(r.bounds.center), r.bounds.size * 1000));
                box.Expand(w.Job.Step.Slot == "motor" ? 46 : 8); // a motor's screws go through the arm below it
                foreach (var (at, _) in w.Points) Assert.IsTrue(box.Contains(at), $"{w.Job.Step.Slot}: {at} is off {box}");
                Assert.AreEqual(w.Job.Step.Fasteners, w.Points.Count, w.Job.Step.Slot);
            });
            Assert.AreEqual(5, checkedParts, "motors, ESCs, camera, companion computer and propellers");
        }

        [Test]
        public void TheSoundsAreShortAndDoNotClip()
        {
            foreach (var samples in new[] { WorkshopSound.Tick(), WorkshopSound.Click(), WorkshopSound.Thud(), WorkshopSound.Wrong() })
            {
                Assert.Less(samples.Length, 44100 / 2);
                Assert.Greater(samples.Max(Mathf.Abs), .1f);
                Assert.Less(samples.Count(s => Mathf.Abs(s) > .999f), samples.Length / 100);
                Assert.Less(Mathf.Abs(samples[samples.Length - 1]), .01f, "ends quietly");
            }
        }
    }
}
