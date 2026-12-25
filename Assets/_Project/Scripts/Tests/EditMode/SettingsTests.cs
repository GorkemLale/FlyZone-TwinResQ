using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FlyZone.Core;
using FlyZone.Core.Assistant;
using FlyZone.Core.Text;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using FlyZone.Missions;
using FlyZone.UI.Learning;
using FlyZone.UI.Missions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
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
            Menus.Reset();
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
            Menus.Reset();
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
                Assert.AreEqual(WindStrength.Strong, GameSettings.Wind, "the choices stay in their store");
                Assert.IsNull(GameSettings.AltitudeHoldChoice, "but the assist is on again after a new start");
                Assert.IsTrue(GameSettings.AltitudeHoldOn);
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
            Assert.IsFalse(GameSettings.AltitudeHoldOn, "the menu shows what G did");

            // Play-test of 2026-12-24: a switch left off made the next flight hard, and nobody knew why.
            typeof(DronePilot).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(fresh, null);
            var (next, _) = Drone(configAssist: true);
            Assert.IsTrue(next.AltitudeHoldOn, "the next flight has the assist on again");
            GameSettings.SetAltitudeHold(false);
            var (chosen, _) = Drone(configAssist: true);
            Assert.IsFalse(chosen.AltitudeHoldOn, "switched off in the workshop's menu, it is off for the flight that follows");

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

        static VisualElement Screen(string name) =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"Assets/_Project/Art/UI/{name}.uxml").CloneTree();

        // Issue #146: quitting is on the start screen and in the flight's menu; the garage leads to the start screen.
        [Test]
        public void TheGarageLeadsToTheMenusAndTheFlightCanQuit()
        {
            Assert.IsNotNull(Screen("Settings").Q<Button>("set-quit"));
            Assert.IsNotNull(Screen("BenchPanel").Q<Button>("start-open"));
            Assert.IsNotNull(Screen("BenchPanel").Q<Button>("settings-open"));
        }

        (SettingsPresenter menu, VisualElement tree) Menu(MonoBehaviour arm)
        {
            var go = new GameObject("Settings");
            created.Add(go);
            go.AddComponent<UIDocument>();
            var menu = go.AddComponent<SettingsPresenter>();
            menu.Configure(arm);
            menu.Init();
            var tree = Screen("Settings");
            menu.BindUi(tree);
            return (menu, tree);
        }

        [Test]
        public void InTheGarageTheMenuPausesNothingAndEscOnlyClosesIt()
        {
            var (menu, tree) = Menu(null);
            menu.OnEscape();
            Assert.IsFalse(menu.IsOpen, "Esc belongs to the garage's views");
            menu.Open();
            Assert.AreEqual(1f, timeScale);
            Assert.IsTrue(tree.Q("settings").ClassListContains("is-in-garage"));
            Assert.AreEqual("Done", tree.Q<Button>("set-resume").text);
            Assert.IsFalse(Menus.GameHasInput);
            menu.OnEscape();
            Assert.IsFalse(menu.IsOpen);
            Assert.IsFalse(Menus.AnyOpen);
        }

        [Test]
        public void EveryGroupHasItsPageAndTabGoesRound()
        {
            var (menu, tree) = Menu(null);
            menu.Open();
            foreach (SettingsGroup group in System.Enum.GetValues(typeof(SettingsGroup)))
            {
                Assert.AreEqual(group, menu.Group);
                var shown = tree.Query(className: "is-shown").ToList();
                Assert.AreEqual(1, shown.Count);
                Assert.AreEqual("page-" + group.ToString().ToLowerInvariant(), shown[0].name);
                menu.NextGroup(1);
            }
            Assert.AreEqual(SettingsGroup.Flight, menu.Group);
            menu.NextGroup(-1);
            Assert.AreEqual(SettingsGroup.Keys, menu.Group);
            Assert.Greater(tree.Q("keys-workshop").childCount, 10);
            Assert.Greater(tree.Q("keys-flight").childCount, 10);
        }

        [Test]
        public void TheArrowKeysChangeTheRowTheyStandOn()
        {
            var (menu, tree) = Menu(null);
            menu.Open();
            menu.ChangeRow(1);
            Assert.IsNull(GameSettings.AltitudeHoldChoice, "no row chosen, nothing changes");

            menu.MoveRow(1); // altitude hold
            menu.ChangeRow(-1);
            Assert.IsFalse(GameSettings.AltitudeHoldOn);
            menu.ChangeRow(0);
            Assert.IsTrue(GameSettings.AltitudeHoldOn, "Enter switches");
            Assert.IsTrue(tree.Q("row-althold").ClassListContains("is-current"));

            menu.MoveRow(1);
            menu.MoveRow(1); // wind: off, light, strong
            menu.ChangeRow(1);
            menu.ChangeRow(1);
            Assert.AreEqual(WindStrength.Strong, GameSettings.Wind, "stops at the end");
            menu.ChangeRow(0);
            Assert.AreEqual(WindStrength.Off, GameSettings.Wind, "Enter goes round");
            Loc.Set(Language.Arabic);
            menu.ChangeRow(-1);
            Assert.AreEqual(WindStrength.Light, GameSettings.Wind, "the choices run from right to left");
            Loc.Set(Language.English);

            menu.MoveRow(1); // arrow key strength
            menu.ChangeRow(1);
            Assert.AreEqual(.7f, GameSettings.Sensitivity, 1e-4f);
            for (int i = 0; i < 3; i++) menu.MoveRow(1); // over the garage's two buttons
            Assert.IsTrue(tree.Q("row-althold").ClassListContains("is-current"), "round to the first row");
        }

        static string Standing(VisualElement tree) =>
            string.Join("+", tree.Query(className: "is-current").ToList().Select(e => e.name));

        // The QA plan's UI-02: the buttons under the pages were for the mouse alone.
        [Test]
        public void TheKeyboardReachesEveryButtonUnderEveryPage()
        {
            var arm = new GameObject("Drone").AddComponent<FlightInput>();
            created.Add(arm.gameObject);
            foreach (var (drone, names) in new (MonoBehaviour, string[])[]
                     { (arm, new[] { "set-quit", "set-defaults", "set-hangar", "set-resume" }), (null, new[] { "set-defaults", "set-resume" }) })
            {
                var (menu, tree) = Menu(drone);
                menu.Open();
                foreach (SettingsGroup group in System.Enum.GetValues(typeof(SettingsGroup)))
                {
                    menu.Show(group);
                    Assert.IsEmpty(Standing(tree));
                    var seen = new List<string>();
                    for (menu.MoveRow(1); !seen.Contains(Standing(tree)); menu.MoveRow(1)) seen.Add(Standing(tree));
                    CollectionAssert.AreEqual(names, seen.Skip(seen.Count - names.Length), $"down, in {group}");
                    Assert.AreEqual(seen[0], Standing(tree), "and round to the start");
                    menu.Show(group);
                    menu.MoveRow(-1);
                    Assert.AreEqual("set-resume", Standing(tree), "up goes straight to the last button");
                }
                menu.Close();
            }
        }

        // Many a lesson ends in the air. The survey is on the start screen, so quitting leads there first, once.
        [Test]
        public void QuittingAFlightLeadsToTheSurveyOnce()
        {
            var (leave, hangar) = (GameExit.Leave, SettingsPresenter.LeaveForHangar);
            int left = 0, home = 0;
            GameExit.Leave = () => left++;
            SettingsPresenter.LeaveForHangar = () => home++;
            try
            {
                LearnerTests.SignIn("Ayşe K.", "123", "TURNA-482");
                SurveySession.Current.Played = true;
                var arm = new GameObject("Drone").AddComponent<FlightInput>();
                created.Add(arm.gameObject);
                var (menu, tree) = Menu(arm);
                void Quit()
                {
                    menu.Open();
                    menu.Show(SettingsGroup.Keys); // a page without rows: the first button
                    menu.MoveRow(1);
                    Assert.AreEqual("set-quit", Standing(tree));
                    menu.ChangeRow(0);
                }
                Quit();
                Assert.AreEqual((0, 1, true), (left, home, SurveySession.Current.Due));
                Assert.IsFalse(menu.IsOpen);
                Assert.AreEqual(1f, timeScale, "the garage does not open in a stopped game");
                Quit();
                menu.ChangeRow(0);
                Assert.AreEqual((1, 1), (left, home), "asked once is enough");
            }
            finally
            {
                (GameExit.Leave, SettingsPresenter.LeaveForHangar) = (leave, hangar);
                Learner.Forget();
                SurveySession.Forget();
            }
        }

        [Test]
        public void EnterPressesTheButtonAndTheArrowsOnlyWalkAlongThem()
        {
            var (leave, hangar) = (GameExit.Leave, SettingsPresenter.LeaveForHangar);
            int left = 0, home = 0;
            GameExit.Leave = () => left++;
            SettingsPresenter.LeaveForHangar = () => home++;
            try
            {
                var arm = new GameObject("Drone").AddComponent<FlightInput>();
                created.Add(arm.gameObject);
                var (menu, tree) = Menu(arm);
                menu.Open();
                menu.Show(SettingsGroup.Keys); // a page without rows
                menu.MoveRow(1);
                Assert.AreEqual("set-quit", Standing(tree));

                menu.ChangeRow(-1);
                Assert.AreEqual("set-quit", Standing(tree), "stops at the end");
                menu.ChangeRow(0);
                Assert.AreEqual("Click again to quit", tree.Q<Button>("set-quit").text);
                menu.ChangeRow(1);
                Assert.AreEqual("set-defaults", Standing(tree));
                Assert.AreEqual("Quit game", tree.Q<Button>("set-quit").text, "walking away takes the question back");
                menu.ChangeRow(-1);
                menu.ChangeRow(0);
                Assert.AreEqual(0, left, "it asks again");
                menu.ChangeRow(0);
                Assert.AreEqual(1, left);

                GameSettings.SetVolume(.1f);
                menu.ChangeRow(1);
                Assert.AreEqual(.1f, GameSettings.Volume, "the arrow does not press the button");
                menu.ChangeRow(0);
                Assert.AreEqual(GameSettings.DefaultVolume, GameSettings.Volume);
                Assert.AreEqual("set-defaults", Standing(tree));

                Loc.Set(Language.Arabic);
                menu.ChangeRow(-1);
                Assert.AreEqual("set-hangar", Standing(tree), "the buttons stand from right to left");
                Loc.Set(Language.English);
                Assert.AreEqual(0, home);
                menu.ChangeRow(0);
                Assert.AreEqual(1, home);
                Assert.IsFalse(menu.IsOpen);
                Assert.AreEqual(1f, timeScale);

                menu.Open();
                Assert.IsEmpty(Standing(tree));
                menu.MoveRow(-1);
                menu.ChangeRow(0);
                Assert.IsFalse(menu.IsOpen, "resume");
                Assert.IsFalse(arm.ArmingPaused);
            }
            finally
            {
                (GameExit.Leave, SettingsPresenter.LeaveForHangar) = (leave, hangar);
            }
        }

        [TestCase("Intel(R) UHD Graphics 620", PictureQuality.Fast)]
        [TestCase("Intel(R) HD Graphics 4400", PictureQuality.Fast)]
        [TestCase("Intel(R) Iris(R) Xe Graphics", PictureQuality.Fast)]
        [TestCase("AMD Radeon(TM) Vega 8 Graphics", PictureQuality.Fast)]
        [TestCase("AMD Radeon(TM) Graphics", PictureQuality.Fast)]
        [TestCase("Microsoft Basic Render Driver", PictureQuality.Fast)]
        [TestCase("Intel(R) Arc(TM) A750 Graphics", PictureQuality.Beautiful)]
        [TestCase("AMD Radeon RX 6600", PictureQuality.Beautiful)]
        [TestCase("NVIDIA GeForce RTX 4060 Laptop GPU", PictureQuality.Beautiful)]
        [TestCase("", PictureQuality.Beautiful)]
        public void ASchoolLaptopStartsWithTheFastPictureUntilItsPlayerChooses(string graphics, PictureQuality first)
        {
            var before = Picture.Graphics;
            Picture.Graphics = () => graphics;
            try
            {
                Assert.AreEqual(first, GameSettings.Quality);
                GameSettings.SetQuality(PictureQuality.Balanced);
                Assert.AreEqual(PictureQuality.Balanced, GameSettings.Quality);
                GameSettings.ResetToDefaults();
                Assert.AreEqual(first, GameSettings.Quality);
                // A choice stays, also after another graphics card.
                GameSettings.SetQuality(first);
                Picture.Graphics = () => first == PictureQuality.Fast ? "NVIDIA" : "Intel(R) UHD Graphics";
                Assert.AreEqual(first, GameSettings.Quality);
            }
            finally
            {
                Picture.Graphics = before;
            }
        }

        [Test]
        public void PictureSettingsAreKeptAndResetWithTheOthers()
        {
            var (isFull, makeFull, graphics) = (Picture.IsFullScreen, Picture.MakeFullScreen, Picture.Graphics);
            Picture.Graphics = () => "NVIDIA";
            bool full = true;
            Picture.IsFullScreen = () => full;
            Picture.MakeFullScreen = f => full = f;
            try
            {
                Assert.AreEqual(PictureQuality.Beautiful, GameSettings.Quality);
                GameSettings.SetQuality(PictureQuality.Fast);
                GameSettings.SetFullScreen(false);
                Assert.AreEqual(PictureQuality.Fast, GameSettings.Quality);
                Assert.IsFalse(GameSettings.FullScreen);
                GameSettings.SetQuality((PictureQuality)9);
                Assert.AreEqual(GameSettings.DefaultQuality, GameSettings.Quality);
                GameSettings.SetQuality(PictureQuality.Balanced);
                GameSettings.ResetToDefaults();
                Assert.AreEqual(PictureQuality.Beautiful, GameSettings.Quality);
                Assert.IsTrue(GameSettings.FullScreen);
            }
            finally
            {
                (Picture.IsFullScreen, Picture.MakeFullScreen, Picture.Graphics) = (isFull, makeFull, graphics);
            }
            float scale = 0, shadows = 0;
            foreach (PictureQuality quality in System.Enum.GetValues(typeof(PictureQuality)))
            {
                var (s, d) = Picture.Of(quality);
                Assert.Greater(s, scale);
                Assert.Greater(d, shadows);
                (scale, shadows) = (s, d);
            }
        }

        [Test]
        public void TheHelpListsEscAndTheMenuHasItsTexts()
        {
            CollectionAssert.Contains(KeyList.Flight, ("Esc", "settings / pause"));
            Assert.AreEqual("SETTINGS", SettingsViewModel.Title);
            Assert.AreEqual("Sound 80%", SettingsViewModel.Volume(.8f));
            Assert.AreEqual("Arrow key strength 60%", SettingsViewModel.Sensitivity(.6f));
            Assert.AreEqual("Strong", SettingsViewModel.WindChoice(WindStrength.Strong));
            Loc.Set(Language.Turkish);
            Assert.AreEqual("AYARLAR", SettingsViewModel.Title);
        }
    }

    /// <summary>
    /// Issue #207: Space in the pause menu switched the motors off. While a menu is open, in the frame in which it opens or
    /// closes, and for keys pressed inside it, the flight does nothing. Outside Play mode Unity sends no key presses, so the
    /// tests take the place of the input callback; keyboard, gamepad and transmitter buttons all go through that callback.
    /// </summary>
    public sealed class FlightKeysInMenusTests
    {
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        readonly List<Object> created = new List<Object>();
        readonly List<System.Action> undo = new List<System.Action>();
        int frame;

        [SetUp]
        public void SetUp()
        {
            SettingsInMemory.Fresh();
            GameSettings.SetAcroAllowed(true);
            Loc.Set(Language.English);
            Menus.Reset();
            frame = 1;
            Menus.Frame = () => frame;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var action in undo) action();
            undo.Clear();
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            Menus.Reset();
            Menus.Frame = () => Time.frameCount;
            SettingsInMemory.Fresh();
            Loc.Set(Language.English);
        }

        T Make<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            created.Add(go);
            return go.AddComponent<T>();
        }

        static void Set(object target, string field, object value) => target.GetType().GetField(field, Hidden).SetValue(target, value);

        // What the input callback (or the component's Update) does when the key goes down.
        static void Press(object target, string field)
        {
            var info = target.GetType().GetField(field, Hidden);
            var press = (Menus.GamePress)info.GetValue(target);
            press.Record();
            info.SetValue(target, press);
        }

        static void LateUpdate(object target) => target.GetType().GetMethod("LateUpdate", Hidden).Invoke(target, null);

        // On the pad with the throttle down and an action map that is on, as after OnEnable in the game.
        FlightInput Input()
        {
            var input = Make<FlightInput>("Drone");
            var map = new InputActionMap("Flight");
            map.AddAction("Arm", InputActionType.Button, "<Keyboard>/space");
            map.Enable();
            undo.Add(map.Dispose);
            Set(input, "_flightMap", map);
            input.ApplyRawAxes(0f, 0f, 0f, 0f);
            input.ApplyKeyboard(0f, false, 0f, 0f, 0f, 0f, .02f);
            return input;
        }

        DronePilot Pilot()
        {
            var config = ScriptableObject.CreateInstance<DroneConfig>();
            created.Add(config);
            config.ApplyDefaults();
            var quad = Make<QuadBody>("Drone");
            Set(quad, "config", config);
            quad.gameObject.AddComponent<FlightInput>();
            quad.gameObject.AddComponent<FlightController>();
            var pilot = quad.gameObject.AddComponent<DronePilot>();
            pilot.Init();
            return pilot;
        }

        MissionDirector Director()
        {
            var mission = ScriptableObject.CreateInstance<MissionDefinition>();
            created.Add(mission);
            mission.Configure("Test", new[] { ObjectiveDefinition.Takeoff(1f) }, 60f, 20f, new ScoreWeights(1f, 1f, 1f), Vector3.zero, 1f);
            var director = Make<MissionDirector>("Mission");
            var runner = new MissionRunner(mission, Make<MockDrone>("Telemetry"));
            undo.Add(runner.Dispose);
            Set(director, "runner", runner);
            return director;
        }

        // The component that takes the key, the press it stores, and what the learner would see change.
        (object target, string press, System.Func<object> state) Key(string key)
        {
            int count = 0;
            switch (key)
            {
                case "Space, motors on":
                {
                    var input = Input();
                    Assert.IsTrue(input.TryArm());
                    return (input, "_arm", () => input.Armed);
                }
                case "Space, motors off":
                {
                    var input = Input();
                    return (input, "_arm", () => input.Armed);
                }
                case "C":
                {
                    var input = Input();
                    input.CameraToggle += () => count++;
                    return (input, "_cameraToggle", () => count);
                }
                case "R, drone":
                {
                    var input = Input();
                    input.Reset += () => count++;
                    return (input, "_reset", () => count);
                }
                case "R, mission":
                {
                    var director = Director();
                    director.Restarted += () => count++;
                    return (director, "restart", () => count);
                }
                case "G":
                {
                    var pilot = Pilot();
                    return (pilot, "assistKey", () => pilot.AltitudeHoldOn);
                }
                case "M":
                {
                    var pilot = Pilot();
                    return (pilot, "modeKey", () => pilot.Mode);
                }
                case "F1":
                {
                    var help = Make<FlightHelpOverlay>("Help");
                    return (help, "helpKey", () => typeof(FlightHelpOverlay).GetField("showControls", Hidden).GetValue(help));
                }
                case "L":
                {
                    string saved = PlayerPrefs.HasKey(Loc.PrefKey) ? PlayerPrefs.GetString(Loc.PrefKey) : null;
                    undo.Add(() =>
                    {
                        if (saved == null) PlayerPrefs.DeleteKey(Loc.PrefKey);
                        else PlayerPrefs.SetString(Loc.PrefKey, saved);
                        PlayerPrefs.Save();
                    });
                    return (Make<FlightHelpOverlay>("Help"), "languageKey", () => Loc.Current);
                }
                case "H":
                {
                    var leave = FlightHelpOverlay.LeaveForHangar;
                    undo.Add(() => FlightHelpOverlay.LeaveForHangar = leave);
                    FlightHelpOverlay.LeaveForHangar = () => count++;
                    return (Make<FlightHelpOverlay>("Help"), "hangarKey", () => count);
                }
                case "Z":
                {
                    var camera = Make<Camera>("Search camera").gameObject.AddComponent<SearchCamera>();
                    typeof(SearchCamera).GetProperty(nameof(SearchCamera.Kit)).SetValue(camera, new SearchKit(true, 4f, false));
                    return (camera, "zoomKey", () => camera.Zoom);
                }
                case "V":
                {
                    var panel = new VisualElement();
                    var hud = Make<SearchHudPresenter>("Search HUD");
                    Set(hud, "panel", panel);
                    return (hud, "resize", () => panel.ClassListContains("is-large"));
                }
                default: // Enter
                {
                    var preflight = Make<PreflightPresenter>("Preflight");
                    preflight.Configure(Input(), null);
                    preflight.Init();
                    return (preflight, "confirm", () => preflight.Checklist.Step);
                }
            }
        }

        [Test]
        public void AKeyOfTheFlightDoesNothingInAMenuAndWorksAgainAfterIt([Values("Space, motors on", "Space, motors off", "C",
            "R, drone", "R, mission", "G", "M", "F1", "L", "H", "Z", "V", "Enter")] string key)
        {
            var (target, press, state) = Key(key);
            var menu = new object();
            object before = state();

            Press(target, press); // first the key, then Esc, in one frame: the order of the callbacks must not matter
            Menus.Open(menu);
            LateUpdate(target);
            Assert.AreEqual(before, state(), "in the frame in which the menu opens");

            frame++;
            Press(target, press);
            LateUpdate(target);
            Assert.AreEqual(before, state(), "while the menu is open");

            frame++;
            Menus.Close(menu);
            Press(target, press);
            LateUpdate(target);
            Assert.AreEqual(before, state(), "in the frame in which the menu closes");

            Press(target, press); // too late for this frame's LateUpdate
            frame++;
            LateUpdate(target);
            Assert.AreEqual(before, state(), "a key pressed in the menu does not wait for the game");

            frame++;
            Press(target, press);
            LateUpdate(target);
            object after = state();
            Assert.AreNotEqual(before, after, "with no menu the key works");
            frame++;
            LateUpdate(target);
            Assert.AreEqual(after, state(), "once per press");
        }

        [Test]
        public void SticksAreLetGoInAMenuAndTheThrottleStays()
        {
            var input = Input();
            input.ApplyRawAxes(.7f, .6f, .6f, .6f);
            float throttle = input.Throttle;
            Assume.That(input.Yaw * input.Pitch * input.Roll, Is.Not.EqualTo(0f));
            Assume.That(throttle, Is.GreaterThan(0f));
            Menus.Open(this);
            LateUpdate(input);
            Assert.AreEqual((0f, 0f, 0f), (input.Yaw, input.Pitch, input.Roll));
            Assert.AreEqual(throttle, input.Throttle, "the drone keeps its throttle for when the game goes on");
        }

        [Test]
        public void AKeyHeldFromTheMenuCountsOnlyAfterItIsPressedAgain()
        {
            var held = new Menus.HeldButtons();
            object w = new object(), s = new object();
            Assert.IsFalse(held.Blocked(w, down: true, freshPress: true));
            Menus.Open(this);
            frame++;
            Assert.IsTrue(held.Blocked(w, down: true, freshPress: false), "held when the menu opened");
            Assert.IsTrue(held.Blocked(s, down: true, freshPress: true), "pressed in the menu");
            Menus.Close(this);
            Assert.IsTrue(held.Blocked(w, down: true, freshPress: false));
            frame++;
            Assert.IsTrue(held.Blocked(w, down: true, freshPress: false), "still held after the menu");
            Assert.IsFalse(held.Blocked(w, down: false, freshPress: false));
            Assert.IsFalse(held.Blocked(w, down: true, freshPress: true));
            Assert.IsTrue(held.Blocked(s, down: true, freshPress: false), "each key on its own");
            Assert.IsFalse(held.Blocked(s, down: true, freshPress: true), "let go and pressed again within one frame");
        }

        // Play-test of 2026-12-25: a won mission holds the motors and nothing else.
        [Test]
        public void WhileTheDroneIsKeptDownItsOtherKeysWork()
        {
            int cameras = 0, resets = 0;
            var input = Input();
            input.CameraToggle += () => cameras++;
            input.Reset += () => resets++;
            input.Grounded = true;
            frame++;
            foreach (string press in new[] { "_arm", "_cameraToggle", "_reset" }) Press(input, press);
            LateUpdate(input);
            Assert.IsFalse(input.Armed);
            Assert.AreEqual((1, 1), (cameras, resets));
        }

        [Test]
        public void TheMotorsCanAlwaysBeSwitchedOffOutsideAMenu()
        {
            var input = Input();
            Assert.IsTrue(input.TryArm());
            input.ApplyRawAxes(1f, 0f, 0f, 0f);
            input.ArmingLocked = true; // the pre-flight check holds the arm switch
            frame++;
            Press(input, "_arm");
            LateUpdate(input);
            Assert.IsFalse(input.Armed);
        }
    }
}
