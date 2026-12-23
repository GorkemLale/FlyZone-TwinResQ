using System.Collections.Generic;
using System.Linq;
using FlyZone.Core.Text;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
using FlyZone.Hangar.Stands;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    // Issue #143: a garage with every part of the catalog on labelled shelves behind the bench.
    public sealed class GarageTests
    {
        readonly List<Object> created = new List<Object>();
        AssemblyBench bench;
        PartDefinition[] parts;
        PartStand[] stands;
        Bounds[] places;
        PartsWall wall;

        [SetUp]
        public void SetUp()
        {
            Loc.Set(Language.English);
            bench = BenchFixture.Create(created);
            parts = created.OfType<PartDefinition>().ToArray();
            (stands, places) = GarageBuilder.Shelves(parts, bench, null);
            wall = stands[0].GetComponentInParent<PartsWall>();
            created.Add(wall.gameObject);
        }

        [TearDown]
        public void TearDown()
        {
            Loc.Set(Language.English);
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void CabinetFlangesStayOutsideTheLabelArea()
        {
            var flanges = wall.GetComponentsInChildren<Renderer>().Where(r => r.name == "Flange").OrderBy(r => r.bounds.center.x).ToArray();
            Assert.AreEqual(2, flanges.Length);
            Assert.Less(flanges[0].bounds.max.x, GarageBuilder.ShelfLeft);
            Assert.Greater(flanges[1].bounds.min.x, GarageBuilder.ShelfLeft + GarageBuilder.ShelfWidth);
        }

        [Test]
        public void PaintedMortarIsRecessedWithSubtleContrast()
        {
            var map = GarageTextures.Blocks(256);
            int seam = map.Index(0, 32), face = map.Index(64, 32);
            Assert.Less(map.Height[seam], map.Height[face]);
            Assert.That(map.Albedo[face].r - map.Albedo[seam].r, Is.InRange(.01f, .18f));
        }

        static Bounds Box(ShelfPart part) => HangarPartModels.WorldBounds(part.Model);

        [Test]
        public void EveryPartOfTheCatalogIsOnItsShelfOnceInTheOrderOfTheNumberKeys()
        {
            CollectionAssert.AreEqual(parts, stands.Select(s => s.Definition));
            for (int i = 0; i < parts.Length; i++)
            {
                CollectionAssert.AreEqual(parts[i].data.choices.Select(c => c.id), stands[i].Parts.Select(p => p.Id), parts[i].data.slot);
                foreach (var part in stands[i].Parts)
                {
                    Assert.AreEqual(parts[i].data.slot, part.Slot);
                    Assert.AreSame(part, wall.Find(part.Slot, part.Id));
                }
            }
            Assert.AreEqual(parts.Sum(p => p.data.choices.Length), wall.Parts.Length);
        }

        [Test]
        public void PartsAreShownAtTheirRealSizeWithoutTouchingEachOther()
        {
            float millimetre = bench.Mounts[0].mount.parent.lossyScale.x;
            foreach (var part in wall.Parts)
                Assert.AreEqual(millimetre, part.Model.Find("Millimetres/Visual").lossyScale.x, 1e-6f, part.Id);

            var boxes = wall.Parts.Select(p => (p.Id, box: Box(p))).ToArray();
            for (int i = 0; i < boxes.Length; i++)
                for (int j = i + 1; j < boxes.Length; j++)
                    Assert.IsFalse(boxes[i].box.Intersects(boxes[j].box), $"{boxes[i].Id} touches {boxes[j].Id}");
            foreach (var (id, box) in boxes)
            {
                Assert.Less(box.max.z, GarageBuilder.WallZ + .001f, id + " goes into the wall");
                foreach (float y in GarageBuilder.Boards)
                    Assert.IsFalse(box.max.x < GarageBuilder.ShelfLeft + GarageBuilder.ShelfWidth && box.min.y < y - .002f && box.max.y > y + .002f, id + " goes through a shelf");
            }
        }

        [Test]
        public void TheLargestPropellersOnTheBenchStayClearOfTheShelves([Values("readytosky-zd550", "tarot-iron-man-650-tl65b01")] string frame)
        {
            bench.Install("frame", frame);
            bench.Install("motor", "tmotor-mn4014-kv400");
            bench.Install("propeller", "tmotor-p16x5-4-cf");
            float back = bench.Mounts.Where(m => m.Shows).SelectMany(m => m.mount.GetComponentsInChildren<Renderer>()).Max(r => r.bounds.max.z);
            Assert.Greater(back, .3f, "the propellers are measured");
            Assert.Less(back, GarageBuilder.ShelfFrontZ - .05f);
        }

        [Test]
        public void EveryPartCanBeSeenBetweenThePanels()
        {
            var free = Is.InRange(GarageBuilder.FreeLeft, GarageBuilder.FreeRight);
            for (int i = 0; i < stands.Length; i++)
            {
                var (eye, turn, angle) = GarageBuilder.ViewOf(places[i]);
                foreach (var part in stands[i].Parts)
                {
                    float Across(Vector3 at)
                    {
                        var seen = Quaternion.Inverse(turn) * (at - eye);
                        Assert.Greater(seen.z, .1f, part.Id + " is in front of the camera");
                        return seen.x / (seen.z * Mathf.Tan(angle * Mathf.Deg2Rad / 2) * GarageBuilder.Aspect);
                    }
                    var middle = Box(part).center;
                    Assert.That(Across(middle), free, part.Id + " on the shelf");
                    part.SetHeld(true);
                    for (int step = 0; step < 20; step++) part.Step(.02f);
                    Assert.That(Across(Box(part).center), free, part.Id + " under the pointer");
                    Assert.Less(Vector3.Distance(Box(part).center, eye), Vector3.Distance(middle, eye), part.Id + " comes closer");
                }
            }
        }

        // A part on the shelf is as it comes from the shop: the tape under a power board and the damper under a flight
        // controller go on at the bench. The quiz shows copies of the shelf's models, so it shows neither either.
        [Test]
        public void ShelfPartsComeWithoutTheTapeOrTheDamper()
        {
            string[] Names(IEnumerable<Transform> roots) => roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.name).ToArray();
            var shelf = Names(wall.Parts.Select(p => p.Model));
            CollectionAssert.DoesNotContain(shelf, FlyZone.Core.DroneBuildView.InsulationName);
            CollectionAssert.DoesNotContain(shelf, FlyZone.Core.DroneBuildView.DamperName);
            var onBench = Names(bench.Mounts.Where(m => m.visual).Select(m => m.visual.transform));
            CollectionAssert.Contains(onBench, FlyZone.Core.DroneBuildView.InsulationName, "the bench's models still have the tape");
            CollectionAssert.Contains(onBench, FlyZone.Core.DroneBuildView.DamperName, "and the damper");
            Assert.IsTrue(wall.Find("powerBoard", "holybro-pm07").Model.GetComponentsInChildren<Renderer>(true).Any(), "the board itself is there");
        }

        [Test]
        public void APartOnTheDroneIsMissingFromItsShelfAndComesBack()
        {
            ShelfPart first = wall.Find("motor", "tmotor-mn3508-kv380"), second = wall.Find("motor", "tmotor-mn4014-kv400");
            bench.Install("motor", first.Id);
            wall.Refresh();
            Assert.IsTrue(first.Taken);
            Assert.IsFalse(first.Model.gameObject.activeSelf);
            Assert.IsFalse(first.GetComponent<Collider>().enabled, "an empty place cannot be clicked");

            bench.Install("motor", second.Id);
            wall.Refresh();
            Assert.AreEqual((false, true), (first.Taken, second.Taken));
            Assert.IsTrue(first.Model.gameObject.activeSelf);

            bench.Remove("motor");
            wall.Refresh();
            Assert.IsFalse(wall.Parts.Any(p => p.Taken && p.Slot == "motor"));
            Assert.IsTrue(second.GetComponent<Collider>().enabled);
        }

        [Test]
        public void APickedPartIsCarriedToTheBenchAndTheWorkStarts()
        {
            var go = new GameObject("Workshop");
            created.Add(go);
            var settings = ScriptableObject.CreateInstance<HangarCameraSettings>();
            created.Add(settings);
            var workshop = go.AddComponent<MountingWorkshop>();
            workshop.Configure(null, bench, null, null, settings, HangarPartModels.Workshop(go.transform), null);
            bench.Installed += workshop.queue.Add;
            bench.Remove("motor");
            var motor = wall.Find("motor", "tmotor-mn3508-kv380");

            var prop = wall.Find("propeller", "tmotor-p14x4-8-cf");
            workshop.Pick(prop);
            Assert.IsFalse(prop.Carried);
            BenchInput.Choose(null, bench, prop.Slot, prop.Id);
            Assert.IsNull(bench.Build["propeller"]);
            Assert.AreEqual("motor", workshop.NextSlot);

            workshop.Pick(motor);
            Assert.IsTrue(motor.Carried);
            Assert.IsNull(bench.Build.Part("motor"), "not before it is there");
            workshop.Pick(wall.Find("esc", "tmotor-air-40a"));
            Assert.IsFalse(wall.Find("esc", "tmotor-air-40a").Carried, "one part at a time");
            for (int i = 0; i < 200 && motor.Carried; i++) motor.Step(.02f);
            Assert.AreEqual(motor.Id, bench.Build["motor"]);
            Assert.AreEqual("motor", workshop.Job?.Step.Slot);
            workshop.Stop();
        }

        [Test]
        public void SignsAndLabelsCanBePaintedInEnglishAndTurkish([Values(Language.English, Language.Turkish)] Language language)
        {
            Loc.Set(language);
            foreach (var part in parts)
            {
                string sign = GarageTextures.SignText(part.data.slot);
                Assert.IsTrue(PartCanvas.CanWrite(sign), sign);
                foreach (var choice in part.data.choices)
                    CollectionAssert.AreEqual(choice.displayName.Where(char.IsLetterOrDigit), GarageTextures.Writable(choice.displayName).Where(char.IsLetterOrDigit), choice.displayName);
            }
            Assert.AreEqual(language == Language.Turkish ? "ESC'LER" : "ESCS", GarageTextures.SignText("esc"));
            CollectionAssert.IsEmpty(Loc.Missing);
        }

        [Test]
        public void TheSignsFollowTheLanguage()
        {
            var board = wall.GetComponentsInChildren<Renderer>().First(r => r.name == "Sign");
            var english = board.sharedMaterial;
            Loc.Set(Language.Turkish);
            wall.GetComponent<WorkshopSign>().Repaint();
            Assert.AreNotSame(english, board.sharedMaterial);
            Loc.Set(Language.English);
            wall.GetComponent<WorkshopSign>().Repaint();
            Assert.AreSame(english, board.sharedMaterial);
        }
    }
}
