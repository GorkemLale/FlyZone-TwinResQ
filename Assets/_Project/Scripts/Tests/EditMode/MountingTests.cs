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

        // Issue #193: the first propeller may go either way; the motors are set to turn its way and the others follow,
        // diagonals the same way and neighbours the other way.
        [Test]
        public void TheFirstPropellerGoesEitherWayAndTheOthersFollowIt([Values] bool propsOut)
        {
            // Places in order around the drone, every other one clockwise as drawn.
            var job = new MountingJob(AssemblyGuide.Step("propeller", false), 4, i => i % 2 == 1, freeFirst: true);
            Assert.IsNull(job.Flipped, "nothing decided yet");
            Bring(job);
            Assert.IsTrue(job.Choose(propsOut), "the first one is never wrong");
            Assert.AreEqual(propsOut, job.Flipped);
            Assert.AreEqual(propsOut, job.Clockwise, "its motor turns its way");
            FastenOne(job);
            var turns = new List<bool> { propsOut };
            for (int i = 1; i < 4; i++)
            {
                Bring(job);
                bool right = job.Clockwise;
                turns.Add(right);
                Assert.IsFalse(job.Choose(!right), $"place {i}: the other hand");
                Assert.IsTrue(job.WrongChoice);
                Assert.IsTrue(job.Choose(right));
                FastenOne(job);
            }
            Assert.AreEqual(MountStage.Explain, job.Stage);
            Assert.AreEqual(turns[0], turns[2], "diagonals turn the same way");
            Assert.AreEqual(turns[1], turns[3]);
            Assert.AreNotEqual(turns[0], turns[1], "neighbours turn the other way");
        }

        [Test]
        public void TheMiddleLooksTheSameForBothPropellersAndEachTurnsThePickedWay([Values(0, 15, 45, 135, 225)] float bladeAngle, [Values(2, 3)] int blades)
        {
            // The blades of an n-bladed propeller look the same again after 360/n degrees.
            float period = 360f / blades;
            float Apart(float a, float b) => Mathf.Abs(Mathf.Repeat(a - b + period / 2, period) - period / 2);
            var swing = new PropellerSwing(bladeAngle, blades);
            float middle = bladeAngle + swing.Yaw;
            Assert.Less(swing.Yaw, 0, "clockwise is still to come");
            Assert.AreEqual(PropellerSwing.Flat, swing.Twist, "its blades say nothing yet");
            swing.Step(null, 10);
            Assert.AreEqual(0, swing.Side, "it waits");

            swing.Step(false, 1e-5f);
            Assert.IsFalse(swing.Clockwise);
            Assert.AreEqual(0, Apart(-bladeAngle + swing.Yaw, middle), .02f, "the mirror image stands the same in the middle");
            Assert.Greater(swing.Yaw, 0, "counter-clockwise is still to come");
            swing.Step(null, 1);

            foreach (bool clockwise in new[] { true, false, true })
            {
                float side = swing.Side;
                swing.Step(clockwise, PropellerSwing.Seconds / 4);
                Assert.IsFalse(swing.Arrived);
                Assert.AreEqual(clockwise, swing.Side > side, "it turns the way that was picked");
                swing.Step(clockwise, 10);
                Assert.IsTrue(swing.Arrived);
                Assert.AreEqual((clockwise, 0f, 1f), (swing.Clockwise, swing.Yaw, swing.Twist), "and stands as it goes on");
            }
            Assert.GreaterOrEqual(PropellerSwing.Turn(bladeAngle, blades), 20, "a turn that can be seen");
        }

        // Play-test of 2026-12-24: the propeller hovered over its motor the way it goes on already, so a pick seemed to do nothing.
        [Test]
        public void BeforeThePickThePropellerStandsInTheMiddleWhateverIsRight([Values("readytosky-zd550", "tbs-source-one-v5")] string frame)
        {
            var bench = BenchFixture.Create(created);
            bench.Install("frame", frame);
            foreach (var (slot, id) in Zd550.Where(p => p.slot == "motor" || p.slot == "esc" || p.slot == "propeller"))
                Assert.IsTrue(bench.Install(slot, id), id);
            var props = bench.Mounts.Where(m => m.slot == "propeller" && m.Shows).ToArray();
            Transform[] Blades(PartMount m) => m.mount.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Blade").Select(f => f.transform).ToArray();
            var before = props.SelectMany(Blades).ToDictionary(b => b, b => (b.localPosition, b.localScale));
            Assert.AreEqual(8, before.Count);
            // Which way a blade points in the drone's axes; two blades look the same after half a turn.
            float Line(PartMount m)
            {
                var blade = Blades(m)[0];
                var to = m.mount.parent.InverseTransformPoint(blade.TransformPoint(blade.GetComponent<MeshFilter>().sharedMesh.bounds.center)) - m.mount.localPosition;
                return Mathf.Repeat(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 180);
            }
            float Apart(float a, float b) => Mathf.Abs(Mathf.Repeat(a - b + 90, 180) - 90);
            var home = props.ToDictionary(m => m, m => (m.mount.localRotation, m.mount.localPosition, line: Line(m)));

            var workshop = Workshop(bench);
            workshop.Begin(new[] { "propeller" });
            for (int i = 0; i < 4; i++)
            {
                var here = props[i];
                bool drawnClockwise = MountingWorkshop.TurnsClockwise(here);
                while (workshop.Job.Stage == MountStage.Bring) workshop.Step(.05f, false);
                workshop.Step(.05f, false);
                Assert.AreEqual(MountStage.Choose, workshop.Job.Stage);
                float middle = Line(here);
                Assert.AreEqual(drawnClockwise ? 1 : -1, here.mount.localScale.x, "the same propeller at every motor: it gives nothing away");
                foreach (var blade in Blades(here)) Assert.Less(blade.localScale.y, before[blade].localScale.y * .2f, "with flat blades");

                // The first one goes either way; for the others the other pick is wrong and shows itself first.
                bool right = workshop.Job.Clockwise;
                if (i > 0)
                {
                    workshop.Choose(!right);
                    for (int n = 0; n < 40; n++) workshop.Step(.05f, true);
                    Assert.AreEqual(MountStage.Choose, workshop.Job.Stage);
                    Assert.AreEqual(home[here].line, 180 - Line(here), .1f, "the wrong one is the mirror image");
                    Assert.Greater(Apart(Line(here), middle), 20, "and can be seen to have turned");
                }
                workshop.Choose(right);
                Assert.AreEqual(MountStage.Fasten, workshop.Job.Stage);
                for (int n = 0; n < 40; n++) workshop.Step(.05f, false);
                Assert.AreEqual(home[here].line, Line(here), .1f);
                Assert.Greater(Apart(Line(here), middle), 20, "the right one has turned too");
                Assert.AreEqual(home[here].localPosition, here.mount.localPosition, "down on the motor");
                Assert.Less(Quaternion.Angle(home[here].localRotation, here.mount.localRotation), .01f);
                while (workshop.Job.Place == i && workshop.Job.Stage == MountStage.Fasten) workshop.Step(.05f, true);
            }
            workshop.Continue();
            Assert.IsFalse(workshop.Active);
            foreach (var (blade, pose) in before) Assert.AreEqual(pose, (blade.localPosition, blade.localScale), "the blades are as before");
            foreach (var m in props) Assert.AreEqual(Vector3.one, m.mount.localScale);
        }

        [Test]
        public void ThePropellerPatternIsSaidOnTheCard()
        {
            var step = AssemblyGuide.Step("propeller", false);
            Loc.Missing.Clear();
            foreach (var language in new[] { Language.English, Language.Turkish, Language.Arabic })
            {
                Loc.Set(language);
                string free = MountingViewModel.Action(step, MountStage.Choose, true, false, null);
                string outward = MountingViewModel.Action(step, MountStage.Choose, true, false, true);
                string inward = MountingViewModel.Action(step, MountStage.Choose, true, false, false);
                Assert.AreNotEqual(free, outward);
                Assert.AreNotEqual(outward, inward);
                StringAssert.StartsWith(MountingViewModel.Pattern(true), outward);
                StringAssert.StartsWith(MountingViewModel.Pattern(false), MountingViewModel.Action(step, MountStage.Fasten, true, false, false));
                StringAssert.Contains(MountingViewModel.Pattern(true), MountingViewModel.Action(step, MountStage.Choose, true, true, true), "a wrong pick says the pattern");
            }
            Loc.Set(Language.English);
            StringAssert.Contains("either way", MountingViewModel.Action(step, MountStage.Choose, true, false, null));
            StringAssert.StartsWith("Props out", MountingViewModel.Pattern(true));
            CollectionAssert.IsEmpty(Loc.Missing);
        }

        [Test]
        public void TheFirstPropellerSetsThePatternOfTheWholeDroneUntilThePropellersComeOff()
        {
            var bench = BenchFixture.Create(created);
            bench.Install("frame", "readytosky-zd550");
            foreach (var (slot, id) in Zd550.Where(p => p.slot == "motor" || p.slot == "esc" || p.slot == "propeller"))
                Assert.IsTrue(bench.Install(slot, id), id);
            Assert.IsFalse(bench.PropsOut);
            var props = bench.Mounts.Where(m => m.slot == "propeller" && m.Shows).ToArray();
            Assert.AreEqual(4, props.Length);

            var workshop = Workshop(bench);
            workshop.Begin(new[] { "propeller" });
            bool first = true;
            for (int i = 0; workshop.Active && i < 20000; i++)
            {
                var job = workshop.Job;
                if (job.Stage == MountStage.Choose)
                {
                    // The first one the other way from the usual pattern: props out.
                    workshop.Choose(first ? !job.Clockwise : job.Clockwise);
                    if (first) Assert.IsTrue(bench.PropsOut, "decided by the first propeller");
                    first = false;
                }
                else if (job.Stage == MountStage.Explain) workshop.Continue();
                else workshop.Step(.05f, true);
            }
            Assert.IsFalse(workshop.Active);
            Assert.IsTrue(bench.PropsOut);
            foreach (var m in props) Assert.AreEqual(new Vector3(-1, 1, 1), m.mount.localScale, "each propeller is the other hand");

            var loadout = new DroneLoadout(3, 20, .275f, bench.Build.Slots.ToDictionary(p => p.Key, p => p.Value), 6, 10000);
            Assert.IsFalse(loadout.PropsOut);
            Assert.IsTrue(loadout.WithPropsOut(true).PropsOut);
            Assert.AreEqual(loadout.TotalMassKg, loadout.WithPropsOut(true).TotalMassKg);

            Assert.IsTrue(bench.Remove("propeller"));
            Assert.IsFalse(bench.PropsOut, "new propellers start again");
            Assert.IsTrue(bench.Install("propeller", "tmotor-p14x4-8-cf"));
            Assert.IsFalse(bench.PropsOut);
            foreach (var m in props) Assert.AreEqual(Vector3.one, m.mount.localScale);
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

        // Found by playing: with single ESCs the guide ended while the drone still had no power board and could not fly.
        [Test]
        public void TheGuideAsksForAPowerBoardWhenTheDroneNeedsOne()
        {
            var build = new DroneBuild(Catalog.Parse(File.ReadAllText("data/parts/catalog.json")));
            string Next() => AssemblyGuide.Next(s => build[s] != null, build.NeedsPowerBoard);
            void Put(string slot, string id) => Assert.IsTrue(build.Install(slot, id), id);
            Put("frame", "readytosky-zd550");
            Put("motor", "tmotor-mn3508-kv380");
            Assert.AreEqual("esc", Next());
            Put("esc", "tmotor-air-40a");
            Assert.AreEqual("powerBoard", Next(), "four single ESCs share the battery through a board");

            // Following the guide to its end gives a drone without errors.
            foreach (var part in new Dictionary<string, string>
            {
                ["powerBoard"] = "holybro-pm07", ["flightController"] = "holybro-pixhawk-6c", ["receiver"] = "radiomaster-rp1-v2",
                ["camera"] = "caddx-ratel-2", ["propeller"] = "tmotor-p14x4-8-cf", ["battery"] = "tattu-10000mah-6s-25c",
            })
            {
                Assert.AreEqual(part.Key, Next());
                Assert.IsTrue(build.OnlyMissesParts);
                Put(part.Key, part.Value);
            }
            Assert.IsNull(Next());
            Assert.IsFalse(build.HasErrors, string.Join("\n", build.Findings.Select(f => f.Message)));

            // A 4-in-1 shares the battery itself; this controller still wants a power module, and one fits beside the ESC.
            build.Remove("powerBoard");
            Put("esc", "speedybee-bls-50a-4in1");
            Assert.AreEqual("powerBoard", Next());
            Put("powerBoard", "holybro-pm02-v3");
            Assert.IsNull(Next());
            build.Remove("powerBoard");
            Put("flightController", "speedybee-f7-v3");
            Assert.IsNull(Next(), "this one runs from the 4-in-1");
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
            ("flightController", "holybro-pixhawk-6c"), ("powerBoard", "holybro-pm07"), ("receiver", "radiomaster-rp1-v2"), ("gnss", "holybro-m10-gps-v2"),
            ("camera", "caddx-ratel-2"), ("companionComputer", "modalai-voxl-2"), ("gimbalCamera", "siyi-zr10"), ("lidar", "unitree-l2"),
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

        // Issue #192: the mounting camera never goes into the table, even at the biggest gimbal under the lowest frame.
        [Test]
        public void TheMountingCameraStaysAboveTheTable(
            [Values("readytosky-zd550", "holybro-x500-v2", "holybro-s500-v2", "tarot-iron-man-650-tl65b01", "tbs-source-one-v5")] string frame,
            [Values("siyi-zr30", "siyi-a8-mini")] string gimbal)
        {
            var bench = BenchFixture.Create(created);
            bench.Install("frame", frame);
            Assert.IsTrue(bench.Install("gimbalCamera", gimbal));
            var parent = new GameObject("Tools");
            created.Add(parent);
            var focus = new GameObject("Focus").AddComponent<Unity.Cinemachine.CinemachineCamera>();
            var view = new GameObject("View").AddComponent<Unity.Cinemachine.CinemachineCamera>();
            created.Add(focus.gameObject);
            created.Add(view.gameObject);
            view.transform.SetPositionAndRotation(bench.transform.position + new Vector3(0, 1.3f, -1), Quaternion.Euler(30, 0, 0));
            var settings = ScriptableObject.CreateInstance<HangarCameraSettings>();
            created.Add(settings);
            var go = new GameObject("Workshop");
            created.Add(go);
            var workshop = go.AddComponent<MountingWorkshop>();
            workshop.Configure(null, bench, focus, view, settings, HangarPartModels.Workshop(parent.transform), null);
            workshop.Begin(new[] { "gimbalCamera" });
            float table = bench.transform.TransformPoint(0, bench.RestHeight, 0).y;
            int looked = 0;
            Work(workshop, w =>
            {
                if (w.CameraTarget == Vector3.zero) return;
                looked++;
                Assert.GreaterOrEqual(w.CameraTarget.y, table + MountingWorkshop.CameraAboveTable - 1e-4f, $"{gimbal} on {frame}, {w.Job.Stage}");
            });
            Assert.Greater(looked, 0);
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
            // The Pixhawk 6C brings its vibration damper, which goes on just before it (#194); the power board goes on
            // insulating tape, laid just before it (#199).
            CollectionAssert.AreEqual(AssemblyGuide.Order.Where(s => s != "frame").SelectMany(s => s == "flightController" ? new[] { AssemblyGuide.Damper, s }
                : s == "powerBoard" ? new[] { AssemblyGuide.Insulation, s } : new[] { s }), order);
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
                if (w.Job.Stage != MountStage.Explain || w.Job.Step.Fixing is Fixing.Press or Fixing.Strap or Fixing.Tape) return;
                checkedParts++;
                // The vibration damper is part of the flight controller's model (#194).
                string slot = w.Job.Step.Slot == AssemblyGuide.Damper ? "flightController" : w.Job.Step.Slot;
                var mount = bench.Mounts.Last(m => m.slot == slot && m.Shows);
                var box = new Bounds(drone.InverseTransformPoint(mount.mount.GetComponentInChildren<Renderer>().bounds.center), Vector3.zero);
                foreach (var r in mount.mount.GetComponentsInChildren<Renderer>())
                    box.Encapsulate(new Bounds(drone.InverseTransformPoint(r.bounds.center), r.bounds.size * 1000));
                box.Expand(w.Job.Step.Slot == "motor" ? 46 : 8); // a motor's screws go through the arm below it
                foreach (var (at, _) in w.Points) Assert.IsTrue(box.Contains(at), $"{w.Job.Step.Slot}: {at} is off {box}");
                Assert.AreEqual(w.Job.Step.Fasteners, w.Points.Count, w.Job.Step.Slot);
            });
            Assert.AreEqual(7, checkedParts, "motors, ESCs, the power board, the damper, camera, companion computer and propellers");
        }

        // The meshes under root, as a box in space's own coordinates.
        static Bounds Box(Transform root, Transform space)
        {
            Bounds? box = null;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2 - Vector3.one);
                    var p = space.InverseTransformPoint(f.transform.TransformPoint(corner));
                    if (box is Bounds known) { known.Encapsulate(p); box = known; } else box = new Bounds(p, Vector3.zero);
                }
            }
            return box ?? default;
        }

        // Issue #199: the learner lays the insulating tape under the power board: pulled off its roll and cut with scissors
        // beside the drone, then laid on the plate.
        [Test]
        public void TheTapeIsCutBesideTheDroneThenLaidOnThePlate()
        {
            var bench = BenchFixture.Create(created);
            bench.Install("frame", "readytosky-zd550");
            foreach (var (slot, id) in new[] { ("motor", "tmotor-mn3508-kv380"), ("esc", "tmotor-air-40a"), ("powerBoard", "holybro-pm07") })
                Assert.IsTrue(bench.Install(slot, id), id);
            var board = bench.Mounts.Single(m => m.slot == "powerBoard" && m.Shows);
            var tape = DroneBuildView.Insulation(board);
            Assert.IsNotNull(tape, "the board sits on tape over the carbon plate");
            var (tapeAt, tapeScale) = (tape.localPosition, tape.localScale);
            var drone = board.mount.parent;
            int children = drone.childCount;
            var workshop = Workshop(bench);
            workshop.Begin(new[] { "powerBoard" });

            Transform Tool(string name) => drone.Cast<Transform>().FirstOrDefault(t => t.name == name);
            var order = new List<string>();
            float lastPulled = 0, lastAway = 1;
            bool pulled = false, cut = false, laid = false, sawRoll = false;
            float ringsOpen = 0, ringsClosed = 0, closest = -1;
            float Off() => (drone.InverseTransformPoint(tape.parent.TransformPoint(tapeAt)) - drone.InverseTransformPoint(tape.position)).magnitude;
            Work(workshop, w =>
            {
                var job = w.Job;
                if (order.LastOrDefault() != job.Step.Slot) order.Add(job.Step.Slot);
                if (job.Step.Slot != AssemblyGuide.Insulation) return;
                Assert.AreEqual((Fixing.Tape, 3), (job.Step.Fixing, job.Step.Fasteners));
                Assert.IsFalse(board.mount.GetComponentsInChildren<Renderer>().Any(r => !r.transform.IsChildOf(tape)), "the board waits");
                if (job.Stage == MountStage.Fasten && job.Fastener == 0)
                {
                    Assert.GreaterOrEqual(w.TapePulled, lastPulled, "the strip only grows");
                    lastPulled = w.TapePulled;
                    Assert.IsTrue(Tool("TapeRoll") && Tool("TapeRoll").gameObject.activeSelf, "the roll lays it");
                    Assert.IsFalse(Tool("Scissors").gameObject.activeSelf, "no scissors yet");
                    Assert.AreEqual(tapeScale.x * Mathf.Max(.002f, w.TapePulled), tape.localScale.x, 1e-4f);
                    Assert.AreEqual(1, w.TapeAway, "pulled off beside the drone");
                    sawRoll = true;
                    if (job.Progress > 0) Assert.AreEqual(SoundFx.TapePull, WorkshopSound.TickSound(job));
                    pulled |= w.TapePulled > .5f;
                    StringAssert.Contains("pull", MountingViewModel.HoldButton(Fixing.Tape, 0));
                }
                if (job.Stage == MountStage.Fasten && job.Fastener == 1)
                {
                    Assert.AreEqual(1, w.TapePulled, "all down before the cut");
                    Assert.IsTrue(Tool("Scissors").gameObject.activeSelf, "the scissors cut it");
                    Assert.IsNull(WorkshopSound.TickSound(job), "one snip, not a crackle");
                    Assert.AreEqual(1, w.TapeAway, "cut beside the drone");
                    Assert.Greater(Off(), 60, "clear of the plate");
                    StringAssert.Contains("cut", MountingViewModel.HoldButton(Fixing.Tape, 1));
                    var scissors = Tool("Scissors");
                    var (ringA, ringB) = (scissors.Find("BladeA/Ring"), scissors.Find("BladeB/Ring"));
                    float rings = Vector3.Distance(ringA.position, ringB.position);
                    if (job.Progress < .1f) ringsOpen = rings;
                    // The work moves on as the cut ends: check the scissors at the most closed moment seen.
                    if (job.Progress >= closest)
                    {
                        closest = job.Progress;
                        ringsClosed = rings;
                        // In the strip's own frame: x along it, z across it, y up.
                        var strip = Box(tape, tape);
                        var lower = Box(scissors.Find("BladeA/Blade"), tape);
                        var upper = Box(scissors.Find("BladeB/Blade"), tape);
                        Assert.LessOrEqual(Mathf.Min(lower.min.z, upper.min.z), strip.min.z, "from its near edge");
                        Assert.GreaterOrEqual(Mathf.Max(lower.max.z, upper.max.z), strip.max.z, "past its far edge");
                        Assert.LessOrEqual(lower.max.y, strip.max.y + .01f, "one blade under the tape");
                        Assert.GreaterOrEqual(upper.min.y, strip.min.y - .01f, "the other over it");
                        // The pivot is on the line where the strip as long as the board ends; the rest is the tail.
                        float kept = (tape.InverseTransformPoint(scissors.position).x - strip.min.x) / strip.size.x;
                        Assert.AreEqual(tapeScale.x / tape.localScale.x, kept, .02f, "cut where the strip the board needs ends");
                    }
                    cut = true;
                }
                if (job.Stage == MountStage.Fasten && job.Fastener == 2)
                {
                    Assert.AreEqual(SoundFx.ScissorSnip, WorkshopSound.SeatSound(job), "the snip as the cut ends");
                    Assert.IsFalse(Tool("TapeRoll").gameObject.activeSelf || Tool("Scissors").gameObject.activeSelf, "roll and scissors put down");
                    Assert.AreEqual(tapeScale, tape.localScale, "a strip as long as the plate needs");
                    Assert.LessOrEqual(w.TapeAway, lastAway, "carried towards the plate");
                    lastAway = w.TapeAway;
                    StringAssert.Contains("lay", MountingViewModel.HoldButton(Fixing.Tape, 2));
                    laid |= w.TapeAway < .5f;
                }
                if (job.Stage == MountStage.Explain)
                {
                    Assert.AreEqual(SoundFx.PropPress, WorkshopSound.SeatSound(job));
                    Assert.Less(Off(), .01f, "on the plate");
                    Assert.IsFalse(Tool("TapeRoll").gameObject.activeSelf || Tool("Scissors").gameObject.activeSelf, "tools put away");
                    Assert.AreEqual(tapeScale, tape.localScale, "the whole strip is down");
                }
            });
            CollectionAssert.AreEqual(new[] { AssemblyGuide.Insulation, "powerBoard" }, order);
            Assert.IsTrue(sawRoll && pulled && cut && laid);
            Assert.Greater(closest, .7f, "the scissors were seen nearly closed");
            Assert.Greater(ringsOpen, ringsClosed * 1.3f, "the finger rings spread as the blades open, and come together as they close");
            Assert.AreEqual(tapeAt, tape.localPosition, "back as the bench shows it");
            Assert.AreEqual(tapeScale, tape.localScale);
            Assert.AreEqual(children, drone.childCount, "the roll and scissors are gone");
        }

        [Test]
        public void TheTapeCardSaysWhatToDoInEveryLanguage()
        {
            var step = AssemblyGuide.Step(AssemblyGuide.Insulation, false);
            StringAssert.Contains("scissors", step.Action);
            var pull = MountingViewModel.HoldButton(Fixing.Tape, 0);
            var cut = MountingViewModel.HoldButton(Fixing.Tape, 1);
            var lay = MountingViewModel.HoldButton(Fixing.Tape, 2);
            Loc.Missing.Clear();
            foreach (var language in new[] { Language.Turkish, Language.Arabic })
            {
                Loc.Set(language);
                foreach (var text in new[] { step.Action, step.How, step.Why, step.Mistake })
                    Assert.AreNotEqual(text, Loc.T(text), $"{language}: {text}");
                Assert.AreNotEqual(pull, MountingViewModel.HoldButton(Fixing.Tape, 0), language.ToString());
                Assert.AreNotEqual(cut, MountingViewModel.HoldButton(Fixing.Tape, 1), language.ToString());
                Assert.AreNotEqual(lay, MountingViewModel.HoldButton(Fixing.Tape, 2), language.ToString());
            }
            Loc.Set(Language.English);
            Assert.AreEqual("Insulating tape", MountingViewModel.Title(AssemblyGuide.Insulation, 0, 1));
            CollectionAssert.IsEmpty(Loc.Missing);
        }

        // Issue #152: where the model has no hole, a screw would go into solid carbon.
        static IEnumerable<string> FramesWithModels() => Catalog.Parse(File.ReadAllText("data/parts/catalog.json")).Parts.Where(p => p.Slot == "frame").Select(p => p.Id);

        [Test]
        public void EveryScrewGoesIntoAModelledHoleOfThePartAndOfTheFrame([ValueSource(nameof(FramesWithModels))] string frame)
        {
            var bench = BenchFixture.Create(created);
            bench.Install("frame", frame);
            var drone = bench.Mounts[0].mount.parent;
            var workshop = Workshop(bench);
            var faults = new List<string>();
            int holes = 0;
            foreach (string slot in new[] { "motor", "camera", "companionComputer", "flightController", "esc", "propeller" })
                foreach (var part in bench.Catalog.Parts.Where(p => p.Slot == slot))
                {
                    if (slot == "propeller") bench.Install("motor", bench.FpvLayout ? "tmotor-velox-v2207-v3-kv1950" : "tmotor-mn3508-kv380");
                    bench.Install(slot, part.Id);
                    workshop.Begin(new[] { slot });
                    Work(workshop, w =>
                    {
                        if (w.Job.Stage != MountStage.Explain && (w.Job.Stage != MountStage.Fasten || w.Job.Fastener < w.Job.Step.Fasteners - 1 || w.Job.Progress < .5f)) return; // by then the part has come down
                        if (w.Job.Step.Fixing == Fixing.Press) return;
                        string what = $"{part.Id} on {frame}";
                        if (w.Points.Count != w.Job.Step.Fasteners) faults.Add($"{what}: {w.Points.Count} points for {w.Job.Step.Fasteners} fasteners");
                        if (w.Job.Step.Fixing == Fixing.Plug) return;
                        for (int n = 0; n < w.Points.Count; n++)
                        {
                            holes++;
                            var (at, axis) = w.Points[n];
                            float deep = slot == "motor" || slot == "camera" && bench.FpvLayout ? w.Lengths[n] - .5f : 3.5f;
                            var parts = bench.Mounts.Where(m => m.slot == slot && m.Shows).SelectMany(m => Solids(m.mount, false));
                            var frames = Solids(bench.Mounts.First(m => m.slot == "frame").mount, slot == "companionComputer");
                            // A straight 2 mm pin along the screw's axis meets nothing on its way in, up to the bottom of the thread.
                            foreach (var f in parts.Concat(frames))
                            {
                                string hit = Hits(drone, f, at + axis * .3f, at - axis * deep, slot == "motor" && bench.FpvLayout && PartScaleTooBig(part) ? null : "");
                                if (hit != null) faults.Add($"{what}: the screw at {at} meets {hit}");
                            }
                            // And its head has something to press on, all round the hole.
                            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > .5f ? Vector3.right : Vector3.up).normalized;
                            float r = slot == "propeller" ? 4 : w.Job.Step.Fixing == Fixing.Nuts ? 2.2f : slot == "camera" ? 1.6f : 2.55f;
                            int touches = Enumerable.Range(0, 8).Select(i => Quaternion.AngleAxis(i * 45, axis) * side * r)
                                .Count(d => parts.Concat(frames).Any(f => Hits(drone, f, at + d + axis * .5f, at + d - axis * .5f, "") != null));
                            // At a slot's end the head presses on three sides; in its middle, on both.
                            if (touches < 4) faults.Add($"{what}: the head at {at} presses on {touches} of 8 places");
                        }
                    });
                    bench.Remove(slot);
                }
            Assert.Greater(holes, 100);
            CollectionAssert.IsEmpty(faults.Distinct().Take(1), string.Join("\n", faults.Distinct().Take(30)));
        }

        // A nut used to turn from 12 mm above its seat: in the air over a stack's bolt end of 2 mm or a propeller shaft of 3.
        // A screw or a nut turns only on its thread: a screw from where its tip enters the hole, a nut from the end of the
        // bolt or shaft it goes on, which shows (or, where none stands out, on its seat).
        [Test]
        public void NothingIsTurnedInTheAir([Values("tbs-source-one-v5", "readytosky-zd550")] string frame)
        {
            var bench = BenchFixture.Create(created);
            bench.Install("frame", frame);
            var build = frame == "tbs-source-one-v5"
                ? new[] { ("motor", "tmotor-velox-v2207-v3-kv1950"), ("esc", "speedybee-bls-50a-4in1"), ("flightController", "speedybee-f7-v3"), ("propeller", "hqprop-ethix-s5-5x4x3"), ("camera", "caddx-ratel-2") }
                : new[] { ("motor", "tmotor-air2216-ii-kv920"), ("esc", "speedybee-bls-50a-4in1"), ("flightController", "speedybee-f7-v3"), ("propeller", "apc-10x4-5-mr"), ("companionComputer", "modalai-voxl-2") };
            foreach (var (slot, id) in build) Assert.IsTrue(bench.Install(slot, id), id);
            var drone = bench.Mounts[0].mount.parent;
            var workshop = Workshop(bench);
            workshop.Begin(build.Select(p => p.Item1));
            var faults = new List<string>();
            var nuts = new HashSet<string>();
            int seen = 0;
            Work(workshop, w =>
            {
                if (w.Job.Stage != MountStage.Fasten || w.Job.Step.Fixing != Fixing.Screws && w.Job.Step.Fixing != Fixing.Nuts) return;
                for (int i = w.Job.Fastener; i < w.FastenerModels.Count; i++)
                {
                    seen++;
                    var (at, axis) = w.Points[i];
                    float up = Vector3.Dot(w.FastenerModels[i].localPosition - at, axis);
                    string what = $"{w.Job.Step.Slot} {i} on {frame}";
                    if (w.Job.Step.Fixing == Fixing.Screws)
                    {
                        if (up - w.Lengths[i] > .05f) faults.Add($"{what}: its tip is {up - w.Lengths[i]:0.0} mm above the hole");
                        continue;
                    }
                    float thread = Thread(bench, drone, at, axis);
                    if (up > thread + .05f) faults.Add($"{what}: it is {up:0.0} mm up, the bolt or shaft only {thread:0.0}");
                    if (thread > 1) nuts.Add(w.Job.Step.Slot);
                }
            });
            Assert.Greater(seen, 20);
            CollectionAssert.IsEmpty(faults.Distinct(), string.Join("\n", faults.Distinct()));
            CollectionAssert.AreEquivalent(new[] { "esc", "flightController", "propeller" }, nuts, "each nut runs down a thread that shows");
        }

        // Issue #189: an MN motor's propeller is screwed into the bell's holes; on any other motor a nut holds it.
        [Test]
        public void OnAnMnMotorThePropellerIsScrewedIntoTheBell(
            [Values("tmotor-mn3508-kv380", "tmotor-mn4014-kv400")] string motor)
        {
            var bench = BenchFixture.Create(created);
            Assert.IsTrue(bench.Install("frame", "tarot-iron-man-650-tl65b01"));
            Assert.IsTrue(bench.Install("motor", motor));
            Assert.IsTrue(bench.Install("propeller", "tmotor-p14x4-8-cf"));
            var drone = bench.Mounts[0].mount.parent;
            Vector2 Flat(Transform t) { var p = drone.InverseTransformPoint(t.position); return new Vector2(p.x, p.z); }
            var props = bench.Mounts.Where(m => m.slot == "propeller" && m.Shows).ToArray();
            Assert.AreEqual(4, props.Length);
            foreach (var prop in props)
            {
                var model = DroneBuildView.ShownModel(prop).transform;
                var bell = DroneBuildView.ShownModel(bench.Mounts[prop.restsOn]).GetComponentsInChildren<Transform>(true)
                    .Single(t => t.name == DroneBuildView.BellScrewsName);
                var screws = model.GetComponentsInChildren<Transform>(true).Single(t => t.name == DroneBuildView.PropScrewsName);
                Assert.IsTrue(screws.gameObject.activeInHierarchy, "the screws show");
                Assert.IsFalse(model.GetComponentsInChildren<Transform>(true).Single(t => t.name == DroneBuildView.PropNutName).gameObject.activeSelf, "no nut");
                var holes = bell.Cast<Transform>().Select(Flat).ToArray();
                Assert.AreEqual(4, holes.Length);
                foreach (Transform seat in screws)
                    Assert.Less(holes.Min(h => Vector2.Distance(h, Flat(seat))), .05f, "each screw over a hole of the bell");
            }

            var workshop = Workshop(bench);
            workshop.Begin(new[] { "propeller" });
            int checkedPlaces = 0;
            Work(workshop, w =>
            {
                if (w.Job.Stage != MountStage.Fasten || w.Job.Fastener != 0 || w.Points.Count == 0) return;
                Assert.AreEqual(Fixing.Screws, w.Job.Step.Fixing);
                Assert.AreEqual("Tighten the four screws into the motor's bell.", w.Job.Step.Action);
                Assert.AreEqual(4, w.Points.Count);
                for (int i = 0; i < 4; i++)
                {
                    var (at, axis) = w.Points[i];
                    Assert.Greater(Vector3.Dot(axis, Vector3.up), .99f, "driven from above");
                    Assert.LessOrEqual(Vector3.Dot(w.FastenerModels[i].localPosition - at, axis) - w.Lengths[i], .05f, "it starts in its hole");
                }
                checkedPlaces++;
            });
            Assert.Greater(checkedPlaces, 0);

            Assert.IsTrue(bench.Install("motor", "tmotor-air2216-ii-kv920"));
            foreach (var prop in bench.Mounts.Where(m => m.slot == "propeller" && m.Shows))
            {
                var model = DroneBuildView.ShownModel(prop).transform;
                Assert.IsTrue(model.GetComponentsInChildren<Transform>(true).Single(t => t.name == DroneBuildView.PropNutName).gameObject.activeSelf, "a nut on the AIR's shaft");
                Assert.IsFalse(model.GetComponentsInChildren<Transform>(true).Single(t => t.name == DroneBuildView.PropScrewsName).gameObject.activeSelf);
            }
            Assert.AreEqual(Fixing.Nuts, AssemblyGuide.Step("propeller", false).Fixing);
        }

        // How far a bolt or shaft that shows on the axis stands out of the seat (drone mm).
        static float Thread(AssemblyBench bench, Transform drone, Vector3 at, Vector3 axis)
        {
            float top = 0;
            foreach (var f in bench.Mounts.SelectMany(m => m.mount.GetComponentsInChildren<MeshFilter>()))
            {
                if (f.name != "Bolt" && f.name != "Shaft" || !f.sharedMesh) continue;
                var box = f.sharedMesh.bounds;
                if (Vector3.ProjectOnPlane(drone.InverseTransformPoint(f.transform.TransformPoint(box.center)) - at, axis).magnitude > 2.5f) continue;
                for (int c = 0; c < 8; c++)
                {
                    var corner = box.center + Vector3.Scale(box.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1));
                    top = Mathf.Max(top, Vector3.Dot(drone.InverseTransformPoint(f.transform.TransformPoint(corner)) - at, axis));
                }
            }
            return top;
        }

        static bool PartScaleTooBig(Part motor) => HangarPartModels.StatorSize(motor)?.x > 33;

        // The pieces around a hole: not the screws, nuts and bolts themselves, nor what the screw is turned into.
        static IEnumerable<MeshFilter> Solids(Transform mount, bool skip) => skip ? Enumerable.Empty<MeshFilter>() : mount.GetComponentsInChildren<MeshFilter>()
            .Where(f => !new[] { "Standoff", "Thread", "Body", "Back", "Shaft", "Screw", "Nut", "Washer", "Bolt", "Core", "Windings" }.Contains(f.name) || f.name == "Body" && f.sharedMesh.name.Contains("board"));

        /// Which mesh a short line (drone mm) goes through, or null.
        static string Hits(Transform drone, MeshFilter f, Vector3 from, Vector3 to, string ignore)
        {
            if (ignore == null) return null;
            var m = f.transform.worldToLocalMatrix * drone.localToWorldMatrix;
            Vector3 a = m.MultiplyPoint3x4(from), b = m.MultiplyPoint3x4(to);
            var box = f.sharedMesh.bounds;
            box.Expand(.01f);
            var ray = new Ray(a, b - a);
            if (!box.IntersectRay(ray, out float near) || near > (b - a).magnitude) return null;
            var v = f.sharedMesh.vertices;
            var t = f.sharedMesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
                if (Crosses(a, b - a, v[t[i]], v[t[i + 1]], v[t[i + 2]])) return f.name;
            return null;
        }

        static bool Crosses(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-9f) return false;
            var s = o - a;
            float u = Vector3.Dot(s, p) / det;
            var q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(d, q) / det, k = Vector3.Dot(e2, q) / det;
            return u >= 0 && v >= 0 && u + v <= 1 && k >= 0 && k <= 1;
        }

        [Test]
        public void MotorBellsHideTheCoilsFromTheSideAndExposeThemThroughEndVents()
        {
            var bench = BenchFixture.Create(created);
            foreach (var motor in bench.Build.Choices("motor"))
            {
                Assert.IsTrue(bench.Build["motor"] == motor.Id || bench.Install("motor", motor.Id), motor.Id);
                var meshes = bench.PartMounts("motor").First().GetComponentsInChildren<MeshFilter>();
                var bell = meshes.Single(f => f.name == "Bell");
                var root = bell.transform.parent;
                var foot = meshes.Single(f => f.name == "Base");
                var copper = meshes.Single(f => f.name == "Windings");
                var crown = meshes.Single(f => f.name == "Spokes");
                float radius = bell.sharedMesh.bounds.extents.x;
                var bounds = copper.sharedMesh.bounds;
                Assert.GreaterOrEqual(bounds.min.y, foot.sharedMesh.bounds.max.y - .01f, motor.Id);
                Assert.Less(bounds.max.y, crown.transform.localPosition.y, motor.Id);

                // Sample each coil near both ends, just off the cylinder's triangle seams.
                for (int i = 0; i < 12; i++)
                {
                    var radial = Quaternion.Euler(0, 30 * i + 2, 0) * Vector3.forward * radius;
                    foreach (float y in new[] { bounds.min.y + .2f, bounds.max.y - .2f })
                    {
                        var origin = Vector3.up * y;
                        Assert.IsNotNull(Hits(root, bell, origin + radial * 1.2f, origin + radial * .9f, ""), motor.Id);
                    }
                }

                // Probe the lower -X and upper +X vents separately (different rib counts).
                var below = new Vector3(-.72f * radius, -1, .1f);
                var above = below + Vector3.up * 50;
                Assert.IsNull(Hits(root, foot, below, above, ""), motor.Id);
                var topVent = new Vector3(.72f * radius, 0, .1f);
                Assert.IsNull(Hits(root, crown, topVent, topVent + Vector3.up * 50, ""), motor.Id);
                Assert.IsNotNull(Hits(root, copper, topVent, topVent + Vector3.up * 50, ""), motor.Id);
                Assert.IsNotNull(Hits(root, copper, below, above, ""), motor.Id);

                var holes = root.Cast<Transform>().Where(t => t.name == "Hole").ToArray();
                Assert.AreEqual(4, holes.Length, motor.Id);
                foreach (var hole in holes)
                    Assert.IsNotNull(Hits(root, foot, hole.localPosition, hole.localPosition + Vector3.up * 5, ""), motor.Id);
            }
        }

        [Test]
        public void TheScrewsOfTheModelAreOutWhileTheLearnerPutsThemInAndBackAfterwards()
        {
            var bench = BenchFixture.Create(created);
            bench.Install("companionComputer", "raspberry-pi-5");
            var mount = bench.PartMounts("companionComputer")[0];
            bool Drawn() => mount.GetComponentsInChildren<Transform>().Any(t => t.name == HangarPartModels.FastenersName);
            Assert.AreEqual(HangarPartModels.FastenersName, MountingWorkshop.Fasteners);
            Assert.IsTrue(Drawn());
            var workshop = Workshop(bench);
            workshop.Begin(new[] { "companionComputer" });
            Work(workshop, w => Assert.AreEqual(w.Job.Stage == MountStage.Explain, Drawn(), w.Job.Stage.ToString()));
            Assert.IsTrue(Drawn());
            workshop.Begin(new[] { "companionComputer" });
            Assert.IsFalse(Drawn());
            workshop.Stop();
            Assert.IsTrue(Drawn(), "leaving early loses no screw");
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
