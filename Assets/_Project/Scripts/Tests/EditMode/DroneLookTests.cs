using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Text;
using FlyZone.Drone;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.UI.Hangar;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    // Issue #120: lights that show which way the drone looks, and the learner's own colours.
    public sealed class DroneLookTests
    {
        readonly List<Object> created = new List<Object>();
        MemorySettingsStore store;
        ISettingsStore before;

        [SetUp]
        public void SetUp() => before = GameSettings.UseStore(store = new MemorySettingsStore());

        [TearDown]
        public void TearDown()
        {
            GameSettings.UseStore(before);
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        static Dictionary<string, string> Slots(string tag) => BenchInspector.DefaultBuilds.Single(b => b.tag == tag).slots
            .Split(';').Select(pair => pair.Split('=')).ToDictionary(kv => kv[0], kv => kv[1]);

        static IEnumerable<string> Tags => BenchInspector.DefaultBuilds.Select(b => b.tag);

        GameObject Drone(string tag)
        {
            var drone = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabBuilder.DefaultPrefabPath));
            created.Add(drone);
            drone.GetComponent<BuiltDroneVisual>().Show(Slots(tag));
            drone.GetComponent<BuiltDroneVisual>().View.ApplyLook(); // OnEnable does this in the game
            return drone;
        }

        static Color Shown(Renderer r)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            return r.HasPropertyBlock() ? block.GetColor("_BaseColor") : r.sharedMaterial.GetColor("_BaseColor");
        }

        static void AreSame(Color expected, Color actual, string what) =>
            Assert.Less(Vector4.Distance(expected, actual), .02f, $"{what}: expected {expected}, was {actual}");

        [TestCaseSource(nameof(Tags))]
        public void InFlightTwoLightsShowTheFrontAndTwoRedOnesTheRear(string tag)
        {
            GameSettings.SetLook(LookPart.Lights, 2);
            var drone = Drone(tag);
            var rings = drone.GetComponent<BuiltDroneVisual>().View.GetComponentsInChildren<Renderer>()
                .Where(r => r.name == HangarPartModels.FrontLightName || r.name == HangarPartModels.RearLightName).ToArray();
            Assert.AreEqual(4, rings.Length);
            foreach (var r in rings)
            {
                bool front = drone.transform.InverseTransformPoint(r.bounds.center).z > 0;
                Assert.AreEqual(front, r.name == HangarPartModels.FrontLightName);
                AreSame(front ? DroneLook.Chosen(LookPart.Lights).Color : DroneLook.RearLight, Shown(r), r.name);
            }
        }

        [Test]
        public void TheLightsShineFromAfarAndNeverBlindUpClose()
        {
            var glows = Drone("x500").GetComponentsInChildren<LightGlow>();
            Assert.AreEqual(2, glows.Count(g => g.Front));
            Assert.AreEqual(2, glows.Count(g => !g.Front));
            Assert.AreEqual(0, LightGlow.At(.3f).strength, "the FPV camera sits this close to the front lights");
            Assert.AreEqual(1, LightGlow.At(3.5f).strength);
            Assert.Greater(LightGlow.At(20).size, LightGlow.At(3).size);
        }

        [Test]
        public void NoFrontLightCanBeTakenForARearOne()
        {
            foreach (var s in DroneLook.Choices(LookPart.Lights))
                Assert.Greater(Vector4.Distance(s.Color, DroneLook.RearLight), .7f, s.Name);
        }

        [TestCaseSource(nameof(Tags))]
        public void TheChosenColoursShowInFlight(string tag)
        {
            GameSettings.SetLook(LookPart.Frame, 8);
            GameSettings.SetLook(LookPart.Propellers, 4);
            var drone = Drone(tag);
            var view = drone.GetComponent<BuiltDroneVisual>().View;
            foreach (var part in new[] { LookPart.Frame, LookPart.Propellers })
            {
                var painted = view.Painted(part).Where(r => r.gameObject.activeInHierarchy).ToArray();
                Assert.Greater(painted.Length, part == LookPart.Frame ? 1 : 7, $"{tag} {part}");
                foreach (var r in painted) AreSame(DroneLook.Chosen(part).Color, Shown(r), r.name);
            }
            foreach (var disc in drone.GetComponent<PropSpinner>().Discs)
            {
                var r = disc.GetComponentInChildren<Renderer>(true);
                var expected = DroneLook.Chosen(LookPart.Propellers).Color;
                expected.a = r.sharedMaterial.GetColor("_BaseColor").a;
                AreSame(expected, Shown(r), "disc");
            }
        }

        [Test]
        public void TheBlurFadesInWithTheChosenColourAndTheBladesOut()
        {
            GameSettings.SetLook(LookPart.Propellers, 4);
            var drone = Drone("x500");
            var spinner = drone.GetComponent<PropSpinner>();
            var disc = spinner.Discs[0];
            var r = disc.GetComponentInChildren<Renderer>(true);
            var full = DroneLook.Chosen(LookPart.Propellers).Color;
            full.a = r.sharedMaterial.GetColor("_BaseColor").a;
            bool between = false;
            for (int i = 0; i < 60; i++)
            {
                spinner.Turn(0, .4f, true, .004f);
                if (disc.activeSelf && spinner.Blades[0].activeSelf)
                {
                    between = true;
                    Assert.Less(Shown(r).a, full.a);
                }
            }
            Assert.IsTrue(between, "for a moment both show");
            Assert.AreEqual((true, false), (disc.activeSelf, spinner.Blades[0].activeSelf));
            AreSame(full, Shown(r), "disc");
            for (int i = 0; i < 200; i++) spinner.Turn(0, 0, false, .02f);
            Assert.AreEqual((false, true), (disc.activeSelf, spinner.Blades[0].activeSelf));
        }

        [Test]
        public void OriginalGivesThePartsTheirOwnColourBack()
        {
            var view = Drone("x500").GetComponent<BuiltDroneVisual>().View;
            GameSettings.SetLook(LookPart.Frame, 3);
            view.ApplyLook();
            Assert.IsTrue(view.Painted(LookPart.Frame).All(r => r.HasPropertyBlock()));
            GameSettings.SetLook(LookPart.Frame, 0);
            view.ApplyLook();
            Assert.IsFalse(view.Painted(LookPart.Frame).Any(r => r.HasPropertyBlock()));
        }

        [Test]
        public void ColoursNeverChangeHowTheDroneFlies()
        {
            var plain = Drone("zd550-mission").GetComponent<BuiltDroneVisual>();
            var build = new DroneBuild(plain.View.Catalog);
            foreach (var pair in Slots("zd550-mission")) build.Install(pair.Key, pair.Value);
            var first = LoadoutFromBuild.Create(build).loadout;
            foreach (var part in DroneLook.Parts) GameSettings.SetLook(part, 5);
            var painted = Drone("zd550-mission").GetComponent<BuiltDroneVisual>();
            var second = LoadoutFromBuild.Create(build).loadout;
            Assert.AreEqual((first.TotalMassKg, first.MotorMaxThrustN, first.ArmLengthM), (second.TotalMassKg, second.MotorMaxThrustN, second.ArmLengthM));
            CollectionAssert.AreEqual(plain.GetComponentsInChildren<BoxCollider>().Select(c => (c.center, c.size)),
                painted.GetComponentsInChildren<BoxCollider>().Select(c => (c.center, c.size)));
        }

        [Test]
        public void AChoiceIsKeptAndABrokenOneFallsBack()
        {
            int changes = 0;
            void Count() => changes++;
            GameSettings.Changed += Count;
            GameSettings.SetLook(LookPart.Propellers, 6);
            GameSettings.SetLook(LookPart.Propellers, 6);
            GameSettings.SetLook(LookPart.Propellers, 99);
            GameSettings.Changed -= Count;
            Assert.AreEqual(1, changes);
            GameSettings.UseStore(new MemorySettingsStore());
            Assert.AreEqual(0, GameSettings.Look(LookPart.Propellers));
            GameSettings.UseStore(store); // as after a restart: nothing is remembered outside the store
            Assert.AreEqual("Blue", DroneLook.Chosen(LookPart.Propellers).Name);
            GameSettings.ResetToDefaults(); // the settings menu's reset is not about the drone's colours
            Assert.AreEqual("Blue", DroneLook.Chosen(LookPart.Propellers).Name);
            store.SetInt("FlyZone.Look.Propellers", 99);
            Assert.AreEqual(0, GameSettings.Look(LookPart.Propellers));
        }

        [Test]
        public void TheKeysGoRoundAllColoursBothWays()
        {
            Assert.AreEqual(DroneLook.Parts.Length, BenchInput.ColourKeys.Length);
            int count = DroneLook.Choices(LookPart.Lights).Length;
            DroneLook.Cycle(LookPart.Lights, -1);
            Assert.AreEqual(count - 1, GameSettings.Look(LookPart.Lights));
            for (int i = 0; i < count; i++) DroneLook.Cycle(LookPart.Lights, 1);
            Assert.AreEqual(count - 1, GameSettings.Look(LookPart.Lights));
            DroneLook.Cycle(LookPart.Lights, 1);
            Assert.AreEqual(0, GameSettings.Look(LookPart.Lights));
        }

        [Test]
        public void ThePanelNamesThePartItsKeyAndTheColour()
        {
            var language = Loc.Current;
            Loc.Set(Language.English);
            GameSettings.SetLook(LookPart.Frame, 1);
            Assert.AreEqual("Frame (Z): Red", BenchPanelViewModel.ColourLabel(LookPart.Frame));
            Assert.AreEqual("Front lights (C): White", BenchPanelViewModel.ColourLabel(LookPart.Lights));
            Loc.Set(language);
        }
    }
}
