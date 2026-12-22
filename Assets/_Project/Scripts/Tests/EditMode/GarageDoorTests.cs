using System.Collections.Generic;
using System.Linq;
using FlyZone.EditorTools;
using FlyZone.Hangar.Parts;
using FlyZone.Hangar.Stands;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    // Issue #195: the learner can turn round in the garage, so its front wall has a real sectional door and an opener.
    public sealed class GarageDoorTests
    {
        readonly List<Object> created = new List<Object>();
        Transform garage;

        [SetUp]
        public void SetUp()
        {
            GarageBuilder.Room();
            garage = GameObject.Find("Garage").transform;
            created.Add(garage.gameObject);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        Transform Part(string name) => garage.GetComponentsInChildren<Transform>().Single(t => t.name == name);

        static Bounds Around(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>();
            var box = renderers[0].bounds;
            foreach (var r in renderers) box.Encapsulate(r.bounds);
            return box;
        }

        static int Count(Transform t, string name) => t.GetComponentsInChildren<Transform>().Count(c => c.name == name);

        [Test]
        public void TheDoorHasPanelsHingesRollersTracksASealAndAHandle()
        {
            var door = Part("SectionalDoor");
            Assert.AreEqual(4, Count(door, "Panel"));
            Assert.Greater(Count(door, "Rib"), 4);
            Assert.AreEqual(9, Count(door, "Hinge"), "three at each of the three joints");
            Assert.AreEqual(10, Count(door, "Roller"), "one at each end of every joint, the top and the bottom");
            Assert.AreEqual(2, Count(door, "Track"));
            Assert.AreEqual(12, Count(door, "TrackBend"), "the tracks bend under the ceiling");
            Assert.AreEqual(2, Count(door, "TrackLevel"));
            Assert.AreEqual(1, Count(door, "BottomSeal"));
            Assert.AreEqual(1, Count(door, "Handle"));
            Assert.AreEqual(2, Count(door, "TorsionSpring"));

            var panels = garage.GetComponentsInChildren<Renderer>().Where(r => r.name == "Panel").Select(r => r.bounds).ToArray();
            var leaf = panels[0];
            foreach (var p in panels) leaf.Encapsulate(p);
            Assert.AreEqual(GarageDoorBuilder.Width, leaf.size.x, .1f, "a single door, about 2.4 m wide");
            Assert.AreEqual(GarageDoorBuilder.Height, leaf.size.y, .01f, "and 2.2 m high");
            Assert.AreEqual(0, leaf.min.y, .01f, "standing on the floor");
            // Every roller runs in its track.
            var tracks = garage.GetComponentsInChildren<Renderer>().Where(r => r.name == "Track").Select(r => r.bounds).ToArray();
            foreach (var roller in garage.GetComponentsInChildren<Renderer>().Where(r => r.name == "Roller"))
                Assert.IsTrue(tracks.Any(t => t.Intersects(roller.bounds)), $"roller at {roller.bounds.center}");
        }

        [Test]
        public void TheOpenerHangsFromTheCeilingWithItsRailArmLightAndButton()
        {
            var opener = Part("DoorOpener");
            foreach (string name in new[] { "MotorHousing", "LightLens", "Rail", "Carriage", "DoorBracket", "WallButton", "CeilingPlate" })
                Assert.AreEqual(1, Count(opener, name), name);
            Assert.AreEqual(2, Count(opener, "Arm"));
            Assert.AreEqual(2, Count(opener, "HangingStrap"));
            float ceiling = GarageBuilder.RoomSize.y;
            Assert.AreEqual(ceiling, Around(Part("CeilingPlate")).max.y, .005f, "screwed to the ceiling");
            var rail = Around(Part("Rail"));
            Assert.AreEqual(0, rail.center.x, .01f, "along the middle of the door");
            Assert.Greater(Around(Part("MotorHousing")).min.y, GarageDoorBuilder.Height, "above the opening");
            // The arm reaches the top panel's bracket.
            var bracket = Around(Part("DoorBracket"));
            var top = garage.GetComponentsInChildren<Renderer>().Where(r => r.name == "Panel").OrderByDescending(r => r.bounds.center.y).First().bounds;
            Assert.IsTrue(bracket.Intersects(top), "the bracket is on the top panel");
        }

        [Test]
        public void ItFitsInTheRoomAndClearsTheBenchTheShelvesAndTheViews()
        {
            var room = new Bounds();
            room.SetMinMax(new Vector3(GarageBuilder.Left - .21f, -.01f, GarageBuilder.FrontZ - .21f),
                new Vector3(GarageBuilder.Right + .21f, GarageBuilder.RoomSize.y + .01f, GarageBuilder.WallZ + .01f));
            var door = new[] { Part("SectionalDoor"), Part("DoorOpener") };
            foreach (var r in door.SelectMany(d => d.GetComponentsInChildren<Renderer>()))
            {
                Assert.IsTrue(room.Contains(r.bounds.min) && room.Contains(r.bounds.max), $"{r.name} at {r.bounds} is outside the room");
            }

            var bench = new GameObject("Bench");
            created.Add(bench);
            GarageBuilder.Bench(bench.transform, HangarBenchBuilder.TableHeight);
            var table = Around(bench.transform);
            var parts = BenchFixture.Create(created);
            var definitions = created.OfType<PartDefinition>().ToArray();
            var (stands, _) = GarageBuilder.Shelves(definitions, parts, null);
            var shelves = Around(stands[0].GetComponentInParent<PartsWall>().transform);
            created.Add(stands[0].GetComponentInParent<PartsWall>().gameObject);
            foreach (var r in door.SelectMany(d => d.GetComponentsInChildren<Renderer>()))
            {
                Assert.IsFalse(r.bounds.Intersects(table), $"{r.name} meets the workbench");
                Assert.IsFalse(r.bounds.Intersects(shelves), $"{r.name} meets the shelves");
                Assert.IsFalse(r.bounds.Contains(HangarBenchBuilder.ViewAt), $"{r.name} is where the bench view looks from");
            }
            // The door is behind the learner; what reaches further in (the level tracks, the opener) runs overhead.
            var leaf = garage.GetComponentsInChildren<Renderer>().Where(r => r.name == "Panel").Select(r => r.bounds.max.z).Max();
            Assert.Less(leaf, HangarBenchBuilder.ViewAt.z - 1);
            foreach (var r in door.SelectMany(d => d.GetComponentsInChildren<Renderer>()).Where(r => r.bounds.max.z > leaf + 1))
                Assert.Greater(r.bounds.min.y, HangarBenchBuilder.ViewAt.y + .3f, $"{r.name} hangs into the room");
        }
    }
}
