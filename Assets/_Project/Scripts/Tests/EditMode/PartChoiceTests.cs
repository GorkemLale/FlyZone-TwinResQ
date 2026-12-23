using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FlyZone.Core.Text;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
using FlyZone.Hangar.Stands;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.Tests.EditMode
{
    // Issue #183: a chosen part is mounted there and then, choosing is clear, and parts come off the shelf calmly.
    public sealed class PartChoiceTests
    {
        const float Frame = .02f;
        readonly List<Object> created = new List<Object>();
        AssemblyBench bench;
        PartsWall wall;
        HangarCameraController controller;
        MountingWorkshop workshop;

        // EditMode does not run OnEnable, which wires the pieces together in the game.
        static void Enable(Object o) =>
            o.GetType().GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(o, null);

        [SetUp]
        public void SetUp()
        {
            Loc.Set(Language.English);
            bench = BenchFixture.Create(created);
            var parts = created.OfType<PartDefinition>().ToArray();
            var (stands, _) = GarageBuilder.Shelves(parts, bench, null);
            wall = stands[0].GetComponentInParent<PartsWall>();
            created.Add(wall.gameObject);
            Enable(wall);

            var settings = ScriptableObject.CreateInstance<HangarCameraSettings>();
            created.Add(settings);
            CinemachineCamera View(string name)
            {
                var go = new GameObject(name);
                created.Add(go);
                return go.AddComponent<CinemachineCamera>();
            }

            var rig = new GameObject("Rig");
            created.Add(rig);
            rig.SetActive(false);
            rig.AddComponent<Camera>();
            rig.AddComponent<StandSelection>();
            rig.AddComponent<CinemachineBrain>();
            controller = rig.AddComponent<HangarCameraController>();
            controller.Configure(settings, View("Overview"), stands, stands.Select(s => View(s.name)).ToArray(), View("Bench"));
            rig.SetActive(true);
            Enable(controller);

            var room = new GameObject("Workshop");
            created.Add(room);
            workshop = room.AddComponent<MountingWorkshop>();
            workshop.Configure(controller, bench, null, null, settings, HangarPartModels.Workshop(room.transform), null);
            Enable(workshop);
        }

        [TearDown]
        public void TearDown()
        {
            if (workshop) workshop.Stop();
            foreach (var o in created)
                if (o) Object.DestroyImmediate(o);
            created.Clear();
        }

        // What Update does in the game, frame by frame.
        void Run(float seconds)
        {
            for (float t = 0; t < seconds; t += Frame)
            {
                float dt = Mathf.Min(Frame, seconds - t);
                foreach (var part in wall.Parts)
                    if (part.enabled) part.Step(dt);
                workshop.Present(dt);
            }
        }

        ShelfPart Free(string slot, int index = 0)
        {
            bench.Remove(slot);
            return wall.Parts.Where(p => p.Slot == slot).ElementAt(index);
        }

        // #208: Key.None enters through the click handlers. One garage per route, with all five delays.
        [TestCase(Key.B, "bench")]
        [TestCase(Key.None, "bench")]
        [TestCase(Key.LeftArrow, "frame")]
        [TestCase(Key.RightArrow, "esc")]
        [TestCase(Key.Escape, null)]
        [TestCase(Key.None, "camera")]
        public void LeavingWhileTheMotorComesForwardGivesItUpAndStartsWaitingWorkAtTheBench(Key key, string destination)
        {
            var motor = Free("motor");
            var home = motor.Model.localPosition;
            var camera = Free("camera");
            Assert.IsTrue(bench.Install(camera.Slot, camera.Id));
            int installs = 0;
            bench.Installed += _ => installs++;
            foreach (int ms in new[] { 0, 50, 80, 150, 300 })
            {
                controller.ShowPart(motor.Slot);
                Assert.IsTrue(controller.Pick(motor.Id));
                Run(ms / 1000f);
                Assert.AreSame(motor, workshop.Chosen);
                Assert.Less(motor.Forward, 1);

                if (key != Key.None) controller.Navigate(key);
                else if (destination == "bench") controller.ShowBench(); // OnBenchClicked
                else controller.GetComponent<StandSelection>().Select(camera.GetComponentInParent<PartStand>());

                Assert.AreEqual(destination, controller.AtBench ? "bench" : controller.CurrentPart?.data.slot);
                Assert.IsNull(workshop.Chosen, $"choice still pending after leaving at {ms} ms");
                Assert.IsNull(controller.ChosenPart);
                Assert.IsNull(controller.HeldPart);
                Assert.IsFalse(motor.Held);
                if (!controller.AtBench)
                {
                    Assert.IsFalse(controller.Busy());
                    controller.ShowBench();
                }
                Assert.AreEqual(camera.Slot, workshop.Job?.Step.Slot);
                Run(3); // past the original delivery time
                Assert.AreEqual(0, installs, $"late delivery after leaving at {ms} ms");
                Assert.IsNull(bench.Build[motor.Slot]);
                Assert.IsFalse(motor.Taken || motor.Carried);
                Assert.Less(Vector3.Distance(home, motor.Model.localPosition), 1e-4f);
            }

            // Choosing the same part again must let Carry open the bench without starting the camera first.
            controller.ShowPart(motor.Slot);
            Assert.IsTrue(controller.Pick(motor.Id));
            Run(1);
            Assert.IsTrue(motor.Carried && controller.AtBench);
            Assert.IsFalse(workshop.Active);
            Run(3);
            Assert.AreEqual(1, installs);
            Assert.AreEqual(motor.Id, bench.Build[motor.Slot]);
            Assert.AreEqual(motor.Slot, workshop.Job?.Step.Slot);
            Assert.IsNull(workshop.Chosen);
            Assert.IsFalse(motor.Carried);
        }

        [Test]
        public void ABlockedEscOrAnInstalledPartNeverStartsADelivery()
        {
            const string single = "tmotor-air-40a", stack = "speedybee-bls-50a-4in1";
            Assert.IsTrue(bench.Install("esc", single));
            Assert.IsTrue(bench.Install("powerBoard", "holybro-pm07"));
            controller.ShowPart("esc");
            int changes = 0;
            bench.Changed += () => changes++;
            BenchInput.Choose(controller, bench, "esc", single);
            BenchInput.Choose(controller, bench, "esc", stack);
            Assert.IsNull(workshop.Chosen);
            workshop.Pick(wall.Find("esc", stack));
            Assert.IsNull(workshop.Chosen);
            Assert.AreEqual(0, changes);
            Assert.AreEqual(single, bench.Build["esc"]);
            Assert.AreEqual("holybro-pm07", bench.Build["powerBoard"]);

            Assert.IsTrue(bench.Remove("powerBoard"));
            BenchInput.Choose(controller, bench, "esc", stack);
            Run(3);
            Assert.AreEqual(stack, bench.Build["esc"]);
            Assert.AreEqual("esc", workshop.Job?.Step.Slot);
            Assert.IsFalse(wall.Find("esc", single).Taken);
        }

        [Test]
        public void AFrameSwapDuringInsulationReturnsTheBoardAndClearsItsJobs()
        {
            var board = wall.Find("powerBoard", "holybro-pm07");
            controller.ShowPart(board.Slot);
            BenchInput.Choose(controller, bench, board.Slot, board.Id);
            Run(3);
            Assert.AreEqual(AssemblyGuide.Insulation, workshop.Job?.Step.Slot);
            Assert.IsTrue(board.Taken);
            Assert.IsTrue(bench.Install("frame", "holybro-x500-v2"));
            Assert.IsFalse(board.Taken);
            Assert.IsFalse(workshop.Active || workshop.LidOpen);
            Assert.AreEqual(0, workshop.Waiting);
            CollectionAssert.AreEqual(new[] { "frame" }, workshop.queue.Take());
            Assert.IsEmpty(bench.PartMounts(board.Slot));
        }

        [Test]
        public void ANewMotorReturnsTheOldMotorAndPropellersAndEndsTheirWork()
        {
            var old = wall.Find("motor", "tmotor-mn3508-kv380");
            var next = wall.Find("motor", "tmotor-mn4014-kv400");
            var prop = wall.Find("propeller", "tmotor-p14x4-8-cf");
            bench.Install("motor", old.Id);
            controller.ShowPart("motor");
            BenchInput.Choose(controller, bench, old.Slot, old.Id);
            Assert.IsTrue(old.Taken);
            Assert.IsNull(workshop.Chosen);

            controller.ShowPart("propeller");
            BenchInput.Choose(controller, bench, prop.Slot, prop.Id);
            Run(3);
            Assert.IsTrue(prop.Taken);
            Assert.AreEqual("propeller", workshop.Job?.Step.Slot);
            workshop.HoldButton = true;
            Assert.IsFalse(bench.Install("motor", old.Id));
            Assert.IsTrue(workshop.Active, "a repeat choice must leave the work alone");

            int changes = 0;
            bench.Changed += () => changes++;
            Assert.IsTrue(bench.Install("motor", next.Id));
            Assert.AreEqual(1, changes);
            Assert.IsFalse(workshop.Active);
            Assert.IsFalse(workshop.HoldButton);
            Assert.IsFalse(controller.Busy());
            CollectionAssert.AreEqual(new[] { "motor" }, workshop.queue.Take());
            Assert.IsEmpty(bench.PartMounts("propeller"));
            Assert.AreEqual(4, bench.PartMounts("motor").Length);
            Assert.IsTrue(next.Taken);
            foreach (var returned in new[] { old, prop })
            {
                Assert.IsFalse(returned.Taken);
                Assert.IsTrue(returned.Model.gameObject.activeSelf);
                Assert.IsTrue(returned.GetComponent<Collider>().enabled);
            }

            controller.ShowPart("propeller");
            Assert.IsTrue(controller.Pick(prop.Id));
            Run(3);
            Assert.AreEqual("propeller", workshop.Job?.Step.Slot, "mounting starts again after a fresh choice");
        }

        [Test]
        public void AFrameSwapClosesTheOpenStackAndClearsWaitingPartsBeforeReseating()
        {
            var drone = bench.Mounts[0].mount.parent;
            var home = drone.localPosition;
            var camera = bench.Mounts.Single(m => m.slot == "camera").mount;
            var seat = camera.localPosition;
            bench.Install("frame", "tbs-source-one-v5");
            bench.Install("esc", "speedybee-bls-50a-4in1");
            bench.Install("flightController", "speedybee-f7-v3");
            bench.Install("camera", "caddx-ant");
            controller.ShowBench();
            Assert.AreEqual("esc", workshop.Job?.Step.Slot);
            Assert.IsTrue(workshop.LidOpen);
            Assert.AreEqual(2, workshop.Waiting);

            bench.Install("frame", "readytosky-zd550");
            Assert.IsFalse(workshop.Active);
            Assert.IsFalse(workshop.LidOpen);
            Assert.AreEqual(0, workshop.Waiting);
            Assert.AreEqual(home, drone.localPosition);
            Assert.AreEqual(seat, camera.localPosition);
            Assert.IsTrue(camera.gameObject.activeSelf);
            CollectionAssert.AreEqual(new[] { "frame" }, wall.Parts.Where(p => p.Taken).Select(p => p.Slot));
            Assert.AreEqual("motor", workshop.NextSlot);
        }

        [Test]
        public void APropellerOnItsWayToAChangedMotorGoesBack([Values(false, true)] bool replace)
        {
            bench.Install("motor", "tmotor-mn3508-kv380");
            var prop = wall.Find("propeller", "tmotor-p14x4-8-cf");
            var home = prop.Model.localPosition;
            controller.ShowPart("propeller");
            controller.Pick(prop.Id);
            Run(1);
            Assert.IsTrue(prop.Carried);
            if (replace) bench.Install("motor", "tmotor-mn4014-kv400");
            else bench.Remove("motor");
            Run(2);
            Assert.IsNull(workshop.Chosen);
            Assert.IsFalse(workshop.Active);
            Assert.IsNull(bench.Build["propeller"]);
            Assert.IsFalse(prop.Taken || prop.Carried);
            Assert.Less(Vector3.Distance(home, prop.Model.localPosition), 1e-4f);
        }

        // The learner's report: a motor was chosen, Esc pressed in the middle of its work, then a camera chosen, and the motor
        // was mounted instead of the camera.
        [Test]
        public void AChoiceIsMountedThereAndThenBeforeWorkLeftFromBefore()
        {
            var motor = Free("motor");
            var camera = Free("camera");

            controller.ShowPart("motor");
            Assert.IsTrue(controller.Pick(motor.Id));
            Run(3);
            Assert.AreEqual(motor.Id, bench.Build["motor"]);
            Assert.AreEqual("motor", workshop.Job?.Step.Slot, "the motor came to the bench and its work began");

            controller.ShowPart("camera"); // away from the bench in the middle of it
            Assert.IsFalse(workshop.Active);
            Assert.IsTrue(controller.Pick(camera.Id));
            Run(3);
            Assert.AreEqual(camera.Id, bench.Build["camera"]);
            Assert.AreEqual("camera", workshop.Job?.Step.Slot, "what was chosen goes on now");
            Assert.AreEqual(0, workshop.Waiting, "nothing else is mounted after it unasked");
            Assert.AreEqual(4, bench.PartMounts("motor").Length, "the motors stay on the drone");
        }

        [Test]
        public void GoingAwayBeforeThePartIsThereGivesTheChoiceUp()
        {
            var motor = Free("motor");
            var home = motor.Model.localPosition;
            controller.ShowPart("motor");
            controller.Pick(motor.Id);
            Run(1);
            Assert.IsTrue(motor.Carried, "on its way to the bench");
            Assert.IsTrue(controller.AtBench);
            Assert.IsTrue(controller.Busy(), "nothing else is taken while it flies");

            controller.ShowPart("esc");
            Assert.IsFalse(controller.Busy());
            Assert.IsNull(workshop.Chosen);
            Run(2);
            Assert.IsFalse(motor.Carried);
            Assert.IsNull(bench.Build["motor"], "it went back to its shelf");
            Assert.Less(Vector3.Distance(home, motor.Model.localPosition), 1e-4f);
            Assert.IsFalse(workshop.Active);
        }

        [Test]
        public void AnotherChoiceBeforeTheFlightTakesThePlaceOfTheFirst()
        {
            var first = Free("motor");
            var second = wall.Parts.Where(p => p.Slot == "motor").ElementAt(1);
            var third = wall.Parts.Where(p => p.Slot == "motor").ElementAt(2);
            var home = first.Model.localPosition;
            controller.ShowPart("motor");
            controller.Pick(first.Id);
            Run(.3f);
            Assert.AreSame(first, controller.ChosenPart);
            Assert.AreSame(first, controller.HeldPart, "a chosen part is held up first");

            controller.LookAt(third.Id);
            Assert.AreSame(first, controller.HeldPart, "pointing at another row does not put the chosen part back");

            Assert.IsTrue(controller.Pick(second.Id), "it has not flown yet: the choice can still change");
            Assert.AreSame(second, controller.ChosenPart);
            Assert.IsFalse(first.Held);
            Run(3);
            Assert.AreEqual(second.Id, bench.Build["motor"]);
            Assert.AreEqual("motor", workshop.Job?.Step.Slot);
            Assert.Less(Vector3.Distance(home, first.Model.localPosition), 1e-4f, "the first one went back");
        }

        [Test]
        public void ChoosingTheShownPartAgainSendsItWithoutWaiting()
        {
            var motor = Free("motor");
            controller.ShowPart("motor");
            controller.Pick(motor.Id);
            Run(.6f);
            Assert.AreEqual(1, motor.Forward);
            Assert.IsFalse(motor.Carried, "a part chosen with a key is shown for a moment");
            controller.Pick(motor.Id);
            Assert.IsTrue(motor.Carried);
        }

        [Test]
        public void APartComesOffTheShelfCalmlyAndCatchesUpWithTheTurnSoftly([Values(0, 90, 179)] float behind)
        {
            var part = wall.Parts.First(p => p.Slot == "esc");
            var home = part.Model.localPosition;
            ShelfPart.SharedTurn = behind; // where the last part was shown; this one starts from the front
            part.SetHeld(true);
            float fastestMove = 0, fastestTurn = 0, inFront = -1, reach = 0;
            for (int i = 0; i < 200; i++)
            {
                var (at, turn) = (part.Model.localPosition, part.Model.localRotation);
                part.Step(Frame);
                fastestMove = Mathf.Max(fastestMove, Vector3.Distance(at, part.Model.localPosition) / Frame);
                fastestTurn = Mathf.Max(fastestTurn, Quaternion.Angle(turn, part.Model.localRotation) / Frame);
                reach = Mathf.Max(reach, Vector3.Distance(home, part.Model.localPosition));
                if (inFront < 0 && part.Forward >= 1) inFront = (i + 1) * Frame;
            }
            Assert.GreaterOrEqual(inFront, .45f, "it does not shoot out of the shelf");
            Assert.LessOrEqual(fastestMove, 1.6f * reach / ShelfPart.ReachSeconds, "eased: no sudden speed");
            Assert.LessOrEqual(fastestTurn, 60 + ShelfPart.MaxCatchUpDegreesPerSecond + 1, "the catch-up turn is never a whip");
            Assert.AreEqual(0, Mathf.DeltaAngle(ShelfPart.SharedTurn, part.Model.localEulerAngles.y), .5f, "then it shows the common angle");

            part.SetHeld(false);
            for (int i = 0; i < 150; i++)
            {
                part.Step(Frame);
                float crooked = Mathf.Abs(Mathf.DeltaAngle(0, part.Model.localEulerAngles.y));
                Assert.GreaterOrEqual(part.Forward + 1e-3f, Mathf.Min(1, crooked / 60), "it turns straight before it goes back into the shelf");
            }
            Assert.Less(Vector3.Distance(home, part.Model.localPosition), 1e-4f);
            Assert.AreEqual(0, Mathf.DeltaAngle(0, part.Model.localEulerAngles.y), .01f);
        }
    }
}
