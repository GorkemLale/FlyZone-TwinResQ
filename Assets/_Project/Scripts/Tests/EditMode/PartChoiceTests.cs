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
                foreach (var part in wall.Parts)
                    if (part.enabled) part.Step(Frame);
                workshop.Present(Frame);
            }
        }

        ShelfPart Free(string slot, int index = 0)
        {
            bench.Remove(slot);
            wall.Refresh();
            return wall.Parts.Where(p => p.Slot == slot).ElementAt(index);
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
