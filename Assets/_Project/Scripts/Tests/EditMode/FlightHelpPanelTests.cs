using System.Collections.Generic;
using System.Reflection;
using FlyZone.Core;
using FlyZone.Core.Text;
using FlyZone.Drone;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Language = FlyZone.Core.Text.Language;

namespace FlyZone.Tests.EditMode
{
    /// <summary>The panel at the top left in flight, with its real layout (play-test of 2026-12-24).</summary>
    public sealed class FlightHelpPanelTests
    {
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        readonly List<Object> created = new List<Object>();
        FlightHelpOverlay help;
        DronePilot pilot;
        VisualElement tree;

        [SetUp]
        public void SetUp()
        {
            SettingsInMemory.Fresh();
            Menus.Reset();
            Loc.Set(Language.English);
            var config = ScriptableObject.CreateInstance<DroneConfig>();
            config.ApplyDefaults();
            var drone = new GameObject("Drone", typeof(Rigidbody), typeof(QuadBody));
            created.Add(config);
            created.Add(drone);
            typeof(QuadBody).GetField("config", Hidden).SetValue(drone.GetComponent<QuadBody>(), config);
            pilot = drone.AddComponent<DronePilot>();
            pilot.Init();
            help = drone.AddComponent<FlightHelpOverlay>();
            Call("Awake");
            tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/Art/UI/FlightHelp.uxml").CloneTree();
            help.Tree = tree;
            Call("ShowKeys");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            Menus.Reset();
            SettingsInMemory.Fresh();
            Loc.Set(Language.English);
        }

        void Call(string method) => typeof(FlightHelpOverlay).GetMethod(method, Hidden).Invoke(help, null);
        bool Shown(string name) => tree.Q(name).style.display.value == DisplayStyle.Flex;
        string Text(string name) => tree.Q<Label>(name).text;

        [Test]
        public void TheHiddenListSaysHowToGetItBack()
        {
            Assert.IsTrue(Shown("help-keys"));
            Assert.IsFalse(Shown("help-hidden"), "the open list says it itself");

            typeof(FlightHelpOverlay).GetField("showControls", Hidden).SetValue(help, false);
            foreach (var language in new[] { Language.English, Language.Turkish, Language.Arabic })
            {
                Loc.Set(language);
                Call("ShowKeys");
                Assert.IsFalse(Shown("help-keys"));
                Assert.IsTrue(Shown("help-hidden"));
                StringAssert.Contains("F1", Text("help-hidden"));
                StringAssert.Contains("Fn + F1", Text("help-hidden"), "on many laptops F1 alone is a key for sound or brightness");
            }

            typeof(FlightHelpOverlay).GetField("showControls", Hidden).SetValue(help, true);
            Call("ShowKeys");
            Assert.IsTrue(Shown("help-keys"));
            Assert.IsFalse(Shown("help-hidden"));
        }

        [Test]
        public void AfterAWonMissionThePanelNamesTheWayOnAndNotTheArmKey()
        {
            Call("LateUpdate");
            StringAssert.Contains("Press Space", Text("help-status"));
            var input = pilot.GetComponent<FlyZone.Drone.Input.FlightInput>();
            input.Grounded = true;
            foreach (var (language, space) in new[] { (Language.English, "Space"), (Language.Turkish, "Boşluk"), (Language.Arabic, "المسافة") })
            {
                Loc.Set(language);
                Call("LateUpdate");
                string last = Text("help-status").Split('\n')[^1];
                StringAssert.Contains("R", last);
                StringAssert.Contains("H", last);
                StringAssert.DoesNotContain(space, Text("help-status"));
            }

            Loc.Set(Language.English);
            input.Grounded = false;
            Call("LateUpdate");
            StringAssert.Contains("Press Space", Text("help-status"));
        }

        [Test]
        public void TheAssistSwitchedOffStandsOutUntilItIsOnAgain()
        {
            bool Loud() => tree.Q("help-assist").ClassListContains("is-off");
            Call("LateUpdate");
            StringAssert.Contains("Hover assist ON", Text("help-assist"));
            Assert.IsFalse(Loud());
            StringAssert.Contains("Motor power 0%", Text("help-status"));

            pilot.ToggleAltitudeHold();
            Call("LateUpdate");
            StringAssert.Contains("press G to switch it on", Text("help-assist"));
            Assert.IsTrue(Loud());
            StringAssert.Contains("Throttle 0%", Text("help-status"), "now the throttle is the pilot's");

            pilot.ToggleFlightMode();
            Call("LateUpdate");
            StringAssert.Contains("ACRO", Text("help-assist"));
            Assert.IsFalse(Loud(), "G does nothing in acro mode");

            pilot.ToggleFlightMode();
            pilot.ToggleAltitudeHold();
            Call("LateUpdate");
            Assert.IsFalse(Loud());
        }
    }
}
