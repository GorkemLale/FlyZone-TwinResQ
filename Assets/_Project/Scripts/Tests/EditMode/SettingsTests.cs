using System.Collections.Generic;
using System.Reflection;
using FlyZone.Core;
using FlyZone.Core.Text;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using FlyZone.UI.Missions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.Tests.EditMode
{
    /// <summary>
    /// Every EditMode test gets settings in memory, so tests never touch the editor's PlayerPrefs and a G pressed in one
    /// test cannot change another (issue #99).
    /// </summary>
    [SetUpFixture]
    public sealed class SettingsInMemory
    {
        ISettingsStore previous;

        [OneTimeSetUp]
        public void Swap() => previous = GameSettings.UseStore(new MemorySettingsStore());

        [OneTimeTearDown]
        public void Restore() => GameSettings.UseStore(previous);

        /// <summary>A fresh, empty store for one test.</summary>
        public static void Fresh()
        {
            GameSettings.UseStore(new MemorySettingsStore());
            GameSettings.AltitudeHoldDefault = true;
        }
    }

    /// <summary>Issue #99: the settings menu and the settings it writes.</summary>
    public sealed class SettingsTests
    {
        const float Dt = .02f;
        readonly List<Object> created = new List<Object>();
        float timeScale = 1f;

        [SetUp]
        public void SetUp()
        {
            SettingsInMemory.Fresh();
            timeScale = 1f;
            SettingsPresenter.GetTimeScale = () => timeScale;
            SettingsPresenter.SetTimeScale = s => timeScale = s;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            SettingsPresenter.GetTimeScale = () => Time.timeScale;
            SettingsPresenter.SetTimeScale = s => Time.timeScale = s;
            SettingsInMemory.Fresh();
            Loc.Set(Language.English);
        }

        [Test]
        public void SettingsStartAtDefaultsAreClampedSavedAndAnnounced()
        {
            Assert.IsNull(GameSettings.AltitudeHoldChoice);
            Assert.AreEqual(WindStrength.Light, GameSettings.Wind);
            Assert.AreEqual(1f, GameSettings.Volume);
            Assert.AreEqual(GameSettings.DefaultSensitivity, GameSettings.Sensitivity);
            Assert.AreEqual(KeyboardTuning.DefaultAxisScale, GameSettings.DefaultSensitivity, "the menu's default matches the keyboard tuning");
            Assert.IsTrue(GameSettings.AcroAllowed);

            int changes = 0;
            void Count() => changes++;
            GameSettings.Changed += Count;
            try
            {
                var store = new MemorySettingsStore();
                GameSettings.UseStore(store);
                GameSettings.SetAltitudeHold(false);
                GameSettings.SetWind(WindStrength.Strong);
                GameSettings.SetVolume(2f);
                GameSettings.SetSensitivity(0f);
                GameSettings.SetAcroAllowed(false);
                Assert.AreEqual(5, changes);
                GameSettings.SetWind(WindStrength.Strong);
                Assert.AreEqual(5, changes, "setting the same value again is quiet");

                GameSettings.UseStore(new MemorySettingsStore());
                Assert.AreEqual(WindStrength.Light, GameSettings.Wind, "another store, other values");
                GameSettings.UseStore(store);
                Assert.AreEqual(false, GameSettings.AltitudeHoldChoice, "the choices stay in their store");
                Assert.AreEqual(WindStrength.Strong, GameSettings.Wind);
                Assert.AreEqual(1f, GameSettings.Volume, "volume is clamped to 100%");
                Assert.AreEqual(GameSettings.MinSensitivity, GameSettings.Sensitivity);
                Assert.IsFalse(GameSettings.AcroAllowed);

                GameSettings.SetVolume(float.NaN);
                Assert.AreEqual(GameSettings.DefaultVolume, GameSettings.Volume);
                GameSettings.SetWind((WindStrength)7);
                Assert.AreEqual(GameSettings.DefaultWind, GameSettings.Wind);

                GameSettings.ResetToDefaults();
                Assert.IsNull(GameSettings.AltitudeHoldChoice, "the assist goes back to the drone's own default");
                Assert.AreEqual(WindStrength.Light, GameSettings.Wind);
                Assert.IsTrue(GameSettings.AcroAllowed);
                GameSettings.AltitudeHoldDefault = false;
                Assert.IsFalse(GameSettings.AltitudeHoldOn);
            }
            finally
            {
                GameSettings.Changed -= Count;
            }
        }

        [Test]
        public void TheWindSettingScalesTheConfiguredWind()
        {
            Assert.AreEqual(0f, GameSettings.WindScale(WindStrength.Off));
            Assert.AreEqual(1f, GameSettings.WindScale(WindStrength.Light));
            Assert.AreEqual(2.5f, GameSettings.WindScale(WindStrength.Strong));

            var wind = new WindSettings(.8f, 90f, .5f, 5f, 25f, .2f);
            WindSettings strong = wind.Scaled(2.5f);
            Assert.AreEqual(2f, strong.Speed, 1e-5f);
            Assert.AreEqual(1.25f, strong.GustSpeed, 1e-5f);
            Assert.AreEqual(.5f, strong.VerticalTurbulence, 1e-5f);
            Assert.AreEqual(90f, strong.FromDegrees, "the direction does not change");
            Assert.IsTrue(wind.Scaled(0f).Calm, "Off is still air");
        }

        (DronePilot pilot, FlightInput input) Drone(bool configAssist)
        {
            var config = ScriptableObject.CreateInstance<DroneConfig>();
            created.Add(config);
            config.ApplyDefaults();
            config.AltHoldOnByDefault = configAssist;
            var go = new GameObject("Drone");
            created.Add(go);
            go.AddComponent<Rigidbody>();
            var quad = go.AddComponent<QuadBody>();
            typeof(QuadBody).GetField("config", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(quad, config);
            var input = go.AddComponent<FlightInput>();
            go.AddComponent<FlightController>();
            var pilot = go.AddComponent<DronePilot>();
            pilot.Init();
            return (pilot, input);
        }

        [Test]
        public void ThePilotFollowsTheSettingsLive()
        {
            var (fresh, _) = Drone(configAssist: false);
            Assert.IsFalse(fresh.AltitudeHoldOn, "with no choice made, the config decides");
            Assert.IsFalse(GameSettings.AltitudeHoldOn, "and the menu shows the same");

            GameSettings.SetAltitudeHold(true);
            Assert.IsTrue(fresh.AltitudeHoldOn, "the menu's switch acts at once");
            fresh.ToggleAltitudeHold();
            Assert.AreEqual(false, GameSettings.AltitudeHoldChoice, "G is remembered");

            var (next, _) = Drone(configAssist: true);
            Assert.IsFalse(next.AltitudeHoldOn, "the next flight starts with the saved choice");

            next.ToggleFlightMode();
            Assert.AreEqual(FlightMode.Acro, next.Mode);
            GameSettings.SetAcroAllowed(false);
            Assert.AreEqual(FlightMode.Angle, next.Mode, "turning acro off levels the drone again");
            next.ToggleFlightMode();
            Assert.AreEqual(FlightMode.Angle, next.Mode, "and M stays in angle mode");
        }

        [Test]
        public void ArrowKeyStrengthFollowsTheSensitivity([Values(.3f, 1f)] float sensitivity)
        {
            GameSettings.SetSensitivity(sensitivity);
            var go = new GameObject("Input");
            created.Add(go);
            var input = go.AddComponent<FlightInput>();
            for (int i = 0; i < 100; i++)
            {
                input.ApplyRawAxes(0f, 0f, 0f, 0f);
                input.ApplyKeyboard(0f, false, 0f, 0f, 0f, 1f, Dt);
            }

            Assert.AreEqual(sensitivity, Mathf.Abs(input.Roll), 1e-3f);
        }

        [Test]
        public void TheMenuPausesTheGameAndHoldsArmingWithoutTouchingThePreflightLock()
        {
            var droneGo = new GameObject("Drone");
            created.Add(droneGo);
            var input = droneGo.AddComponent<FlightInput>();
            input.ApplyRawAxes(0f, 0f, 0f, 0f);
            input.ApplyKeyboard(0f, false, 0f, 0f, 0f, 0f, Dt);

            var menuGo = new GameObject("Settings");
            created.Add(menuGo);
            menuGo.AddComponent<UIDocument>();
            var menu = menuGo.AddComponent<SettingsPresenter>();
            menu.Configure(input);
            menu.Init();

            menu.Open();
            Assert.IsTrue(menu.IsOpen);
            Assert.AreEqual(0f, timeScale, "paused");
            Assert.IsFalse(input.TryArm(), "no arming while paused");
            Assert.IsFalse(input.ArmingLocked, "the pre-flight lock is its own");

            input.ArmingLocked = true; // the pre-flight check locks meanwhile
            menu.Close();
            Assert.AreEqual(1f, timeScale);
            Assert.IsTrue(input.ArmingLocked, "closing keeps the pre-flight lock");
            Assert.IsFalse(input.TryArm());
            input.ArmingLocked = false;
            Assert.IsTrue(input.TryArm(), "arming works again once both locks are off");

            menu.Toggle();
            Assert.IsTrue(menu.IsOpen);
            menu.Toggle();
            Assert.IsFalse(menu.IsOpen);
            Assert.AreEqual("<Keyboard>/escape", SettingsPresenter.ToggleBinding);
        }

        // Issue #132: a player has no Stop button.
        [Test]
        public void QuittingAsksFirst()
        {
            var before = GameExit.Leave;
            int left = 0;
            GameExit.Leave = () => left++;
            try
            {
                var button = new Button();
                var quit = new FlyZone.UI.QuitButton(button);
                Assert.AreEqual("Quit game", button.text);
                quit.Click();
                Assert.AreEqual(0, left, "the first click only asks");
                Assert.AreEqual("Click again to quit", button.text);
                quit.Reset();
                quit.Click();
                Assert.AreEqual(0, left, "asks again once the question was dropped");
                quit.Click();
                Assert.AreEqual(1, left);
                Assert.IsFalse(quit.Asking);
                Assert.IsFalse(button.focusable, "Space and Enter belong to the game");
            }
            finally
            {
                GameExit.Leave = before;
            }
        }

        [Test]
        public void BothScreensHaveAQuitButton()
        {
            foreach (var screen in new[] { ("BenchPanel", "quit"), ("Settings", "set-quit") })
            {
                var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"Assets/_Project/Art/UI/{screen.Item1}.uxml");
                Assert.IsNotNull(asset.CloneTree().Q<Button>(screen.Item2), screen.Item1);
            }
        }

        [Test]
        public void TheHelpListsEscAndTheMenuHasItsTexts()
        {
            StringAssert.Contains("Esc     settings / pause", FlightHelpText.Controls);
            Assert.AreEqual("SETTINGS", SettingsViewModel.Title);
            Assert.AreEqual("Sound 80%", SettingsViewModel.Volume(.8f));
            Assert.AreEqual("Arrow key strength 60%", SettingsViewModel.Sensitivity(.6f));
            Assert.AreEqual("Strong", SettingsViewModel.WindChoice(WindStrength.Strong));
            Loc.Set(Language.Turkish);
            Assert.AreEqual("AYARLAR", SettingsViewModel.Title);
        }
    }
}
