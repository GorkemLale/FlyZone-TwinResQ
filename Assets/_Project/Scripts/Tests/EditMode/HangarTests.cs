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
            part.SetHeld(true);
            for (int i = 0; i < 30; i++) part.Step(.02f);
            Assert.AreEqual(-.2f, part.Model.localPosition.z, 1e-4f);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, part.Model.localRotation), 10, "and turns");
            part.SetHeld(false);
            for (int i = 0; i < 60; i++) part.Step(.02f);
            Assert.AreEqual(0, part.Model.localPosition.magnitude, 1e-4f);
            Assert.AreEqual(0, Quaternion.Angle(Quaternion.identity, part.Model.localRotation), .01f);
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
