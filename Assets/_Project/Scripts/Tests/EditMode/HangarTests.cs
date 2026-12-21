using System.Collections.Generic;
using FlyZone.Hangar.Parts;
using FlyZone.Hangar.Stands;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public class HangarTests
    {
        sealed class FakeSource : IRaycastSource
        {
            public PartStand stand;
            public ShelfPart part;
            public (PartStand, ShelfPart) Hit(Ray ray) => (stand, part);
        }

        readonly List<Object> created = new List<Object>();

        T Make<T>(T o) where T : Object
        {
            created.Add(o);
            return o;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o) Object.DestroyImmediate(o);
            created.Clear();
        }

        ShelfPart Shelf(string slot, string id)
        {
            var part = Make(new GameObject(id)).AddComponent<ShelfPart>();
            var model = new GameObject("Model").transform;
            model.SetParent(part.transform, false);
            part.Configure(slot, id, model, new Vector3(0, 0, -.2f), 90);
            part.gameObject.AddComponent<BoxCollider>();
            return part;
        }

        [Test]
        public void TheFirstClickOpensTheShelfAndTheSecondTakesThePart()
        {
            var root = Make(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var definition = Make(ScriptableObject.CreateInstance<PartDefinition>());
            var highlight = Make(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            var selection = root.AddComponent<StandSelection>();
            var strip = root.GetComponent<MeshRenderer>();
            var normal = strip.sharedMaterial;
            var stand = root.AddComponent<PartStand>();
            var part = Shelf("motor", "m1");
            stand.Configure(definition, strip, highlight, part);
            var source = new FakeSource { stand = stand, part = part };
            int opened = 0;
            var picked = new List<ShelfPart>();
            selection.StandSelected += _ => opened++;
            selection.PartPicked += picked.Add;

            selection.Process(source, default, false);
            Assert.AreSame(highlight, strip.sharedMaterial, "the shelf lights up under the pointer");

            selection.CanSelect = () => false;
            selection.Process(source, default, true);
            Assert.AreEqual(0, opened, "not while the camera moves or a part is mounted");

            selection.CanSelect = null;
            selection.Process(source, default, true);
            Assert.AreEqual((1, 0), (opened, picked.Count), "from afar a click on a part means its shelf");
            Assert.IsTrue(stand.Selected);

            selection.Process(source, default, true);
            CollectionAssert.AreEqual(new[] { part }, picked);
            Assert.AreEqual(1, opened);

            source.part = null;
            selection.Process(source, default, true);
            Assert.AreEqual(1, picked.Count, "between the parts there is nothing to take");
            source.stand = null;
            selection.Process(source, default, true);
            Assert.AreSame(normal, strip.sharedMaterial);
        }

        [Test]
        public void APartComesForwardUnderThePointerAndGoesBack()
        {
            var part = Shelf("motor", "m1");
            ShelfPart.SharedTurn = 0;
            part.SetHeld(true);
            for (int i = 0; i < 30; i++) part.Step(.02f);
            Assert.AreEqual(-.2f, part.Model.localPosition.z, 1e-4f);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, part.Model.localRotation), 10, "and turns");
            part.SetHeld(false);
            for (int i = 0; i < 80; i++) part.Step(.02f);
            Assert.AreEqual(0, part.Model.localPosition.magnitude, 1e-4f);
            Assert.AreEqual(0, Quaternion.Angle(Quaternion.identity, part.Model.localRotation), .01f);
        }

        // Issue #152: every part used to start turning from the front. Issue #183: it now catches up softly instead of whipping round.
        [Test]
        public void TheNextPartGoesOnTurningWhereTheLastOneWas([Values(0, 170, 345)] float start)
        {
            ShelfPart first = Shelf("motor", "m1"), second = Shelf("esc", "e1");
            ShelfPart.SharedTurn = start;
            float Seen(ShelfPart p) => p.Model.localEulerAngles.y;
            void Both(int steps)
            {
                for (int i = 0; i < steps; i++)
                {
                    var before = (first.Model.localRotation, second.Model.localRotation);
                    first.Step(.02f);
                    second.Step(.02f);
                    Assert.Less(Quaternion.Angle(before.Item1, first.Model.localRotation), 7, "no jump");
                    Assert.Less(Quaternion.Angle(before.Item2, second.Model.localRotation), 7, "no jump");
                }
            }
            first.SetHeld(true);
            Both(150);
            Assert.AreEqual(0, Mathf.DeltaAngle(start + 270, Seen(first)), .5f, "it caught up with the common angle, 90 degrees a second");
            first.SetHeld(false);
            Both(100);
            Assert.AreEqual(0, Mathf.DeltaAngle(0, Seen(first)), .1f, "it faces the front on its shelf");
            Assert.AreEqual(0, Mathf.DeltaAngle(start + 270, ShelfPart.SharedTurn), .1f, "the angle waits while nothing is held");
            second.SetHeld(true);
            Both(150);
            Assert.AreEqual(0, Mathf.DeltaAngle(start + 540, Seen(second)), .5f);
            // From one straight to the other.
            second.SetHeld(false);
            first.SetHeld(true);
            Both(150);
            Assert.AreEqual(0, Mathf.DeltaAngle(start + 810, Seen(first)), .5f);
        }

        [Test]
        public void ACardHoldsAPartUpWhateverThePointerDoesAndGivesItBack()
        {
            var root = Make(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var selection = root.AddComponent<StandSelection>();
            var stand = root.AddComponent<PartStand>();
            ShelfPart a = Shelf("motor", "m1"), b = Shelf("motor", "m2");
            stand.Configure(Make(ScriptableObject.CreateInstance<PartDefinition>()), root.GetComponent<MeshRenderer>(), root.GetComponent<MeshRenderer>().sharedMaterial, a, b);
            var source = new FakeSource { stand = stand, part = a };
            var held = new List<ShelfPart>();
            selection.HeldChanged += held.Add;
            selection.Select(stand);
            selection.Process(source, default, false);
            CollectionAssert.AreEqual(new[] { a }, held, "the card hears what the pointer is on");

            selection.Ask(b);
            selection.Process(source, default, false);
            Assert.AreEqual((false, true), (a.Held, b.Held));
            int picked = 0;
            selection.PartPicked += _ => picked++;
            selection.Process(source, default, true);
            Assert.AreEqual(1, picked, "a click takes the part it lands on, whatever the card holds up");

            selection.Ask(null);
            selection.Process(source, default, false);
            Assert.AreEqual((true, false), (a.Held, b.Held));
            CollectionAssert.AreEqual(new[] { a, b, null, a }, held);

            b.SetTaken(true);
            selection.Ask(b);
            Assert.IsFalse(b.Held, "it is on the drone");
            b.SetTaken(false);
            Assert.IsTrue(b.Held, "taken off the drone, it shows itself");
        }

        [Test]
        public void ACarriedPartArrivesOnceAndLeavesItsPlaceEmpty()
        {
            var part = Shelf("motor", "m1");
            int arrived = 0;
            part.Carry(new Vector3(0, 1, -2), .5f, () => arrived++);
            part.Step(.25f);
            Assert.IsTrue(part.Carried);
            Assert.Less(part.Model.position.z, -.5f, "on its way");
            part.Step(.3f);
            part.Step(.3f);
            Assert.AreEqual(1, arrived);

            part.SetTaken(true);
            Assert.IsFalse(part.Model.gameObject.activeSelf);
            Assert.IsFalse(part.GetComponent<Collider>().enabled);
            part.SetTaken(false);
            Assert.IsTrue(part.Model.gameObject.activeSelf, "taken off the drone, it is back on the shelf");
            Assert.AreEqual(Vector3.zero, part.Model.localPosition);
        }
    }
}
