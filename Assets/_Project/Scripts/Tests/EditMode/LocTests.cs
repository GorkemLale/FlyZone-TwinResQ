using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.Drone;
using FlyZone.Hangar.Parts;
using FlyZone.Missions;
using FlyZone.UI.Hangar;
using FlyZone.UI.Missions;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    // Issues #79 and #145: the game speaks Turkish by default; L goes on to Arabic and English. English stays exactly as it was.
    public sealed class LocTests
    {
        Catalog catalog;

        [SetUp]
        public void SetUp()
        {
            catalog = Catalog.Parse(File.ReadAllText("data/parts/catalog.json"), gameNames: true);
            Loc.Set(Language.English);
            Loc.Missing.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            Loc.Set(Language.English);
            Loc.Missing.Clear();
        }

        [Test]
        public void TurkishNumbersUseADecimalCommaAndThePercentSignInFront()
        {
            Loc.Set(Language.Turkish);
            Assert.AreEqual("3,75 kg", Loc.F("{0:F2} kg", 3.754));
            Assert.AreEqual("%54", Loc.F("{0:F0}%", 54.2));
            Assert.AreEqual("EĞİTİM UÇUŞU 1", Loc.Upper(Loc.T("Training flight 1")));
            Assert.AreEqual("GÜÇ KARTI", Loc.Upper(Loc.T("Power board")));
            Loc.Set(Language.English);
            Assert.AreEqual("3.75 kg", Loc.F("{0:F2} kg", 3.754));
            Assert.AreEqual("54%", Loc.F("{0:F0}%", 54.2));
            Assert.AreEqual("TRAINING FLIGHT 1", Loc.Upper("Training flight 1"));
        }

        // Found by playing: in Arabic "Home" ended one line of the bench's hints and what it does began the next.
        [Test]
        public void AKeyAndWhatItDoesStayOnOneLine()
        {
            Assert.AreEqual("B\u00A0\u00A0Bench     Esc\u00A0\u00A0Back", Loc.Keys("B  Bench     Esc  Back"));
            StringAssert.Contains("Home\u00A0\u00A0Reset\n", BenchPanelViewModel.Controls(overview: false, atBench: true));
            StringAssert.DoesNotContain("Esc  ", InfoCardViewModel.Controls);
        }

        [Test]
        public void SwitchingLanguageTellsThePanelsAndTheHintTheHintNamesTheNextLanguage()
        {
            int changes = 0;
            void Count() => changes++;
            Loc.Changed += Count;
            try
            {
                Assert.AreEqual("L\u00A0\u00A0Türkçe", Loc.SwitchHint);
                Loc.Toggle();
                Assert.AreEqual(Language.Turkish, Loc.Current);
                Assert.AreEqual("L\u00A0\u00A0العربية", Loc.SwitchHint);
                Loc.Set(Language.Turkish);
                Assert.AreEqual(1, changes, "setting the same language again changes nothing");
                Loc.Toggle();
                Assert.AreEqual(Language.Arabic, Loc.Current);
                Assert.AreEqual("\u2068L\u00A0\u00A0English\u2069", Loc.SwitchHint);
                Loc.Toggle();
                Assert.AreEqual(Language.English, Loc.Current, "round to the first");
            }
            finally
            {
                Loc.Changed -= Count;
            }
        }

        [Test]
        public void EveryTranslationUsesTheSamePlaceholdersAsItsEnglishKey()
        {
            var placeholder = new Regex(@"\{(\d+)(?::[^}]*)?\}");
            string Signature(string s) => string.Join(",", placeholder.Matches(s).Cast<Match>().Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x));
            foreach (var pair in Turkish.Strings.Concat(Arabic.Strings))
            {
                Assert.AreEqual(Signature(pair.Key), Signature(pair.Value), pair.Key);
                Assert.IsNotEmpty(pair.Value, pair.Key);
            }
        }

        [Test]
        public void ArabicKeepsTheDigitsAndShieldsNumbersAndNames()
        {
            Loc.Set(Language.Arabic);
            Assert.IsTrue(Loc.RightToLeft);
            Assert.AreEqual("3.75", Loc.Number(3.754, "F2"));
            StringAssert.Contains("\u20683.75\u2069", Loc.F("{0:F2} kg", 3.754), "a number keeps its own direction");
            Assert.AreEqual("\u2068−0.04 kg\u2069", Loc.Isolate("−0.04 kg"));
            Loc.Set(Language.Turkish);
            Assert.IsFalse(Loc.RightToLeft);
            Assert.AreEqual("−0.04 kg", Loc.Isolate("−0.04 kg"));
        }

        [Test]
        public void TheSavedLanguageIsReadBackAndTheGameStartsInTurkish()
        {
            foreach (Language language in System.Enum.GetValues(typeof(Language)))
                Assert.AreEqual(language, Loc.Parse(language.ToString()));
            Assert.AreEqual(Language.Turkish, Loc.Parse(""));
            Assert.AreEqual(Language.Turkish, Loc.Parse("Klingon"));
            Assert.AreEqual(Language.Turkish, Loc.Parse("7"));
        }

        [Test]
        public void ArabicSaysEverythingTurkishSays()
        {
            CollectionAssert.AreEquivalent(Turkish.Strings.Keys, Arabic.Strings.Keys);
            var arabicLetter = new Regex(@"\p{IsArabic}");
            foreach (var pair in Arabic.Strings.Where(p => p.Key.Length > 14))
                Assert.IsTrue(arabicLetter.IsMatch(pair.Value), pair.Key);
        }

        // Every English literal handed to Loc.T or Loc.F in the game code has a Turkish entry (and so an Arabic one).
        [Test]
        public void EveryTextTheCodeTranslatesHasATurkishEntry()
        {
            var missing = new List<string>();
            foreach (var file in Directory.GetFiles("Assets/_Project/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                if (file.Replace('\\', '/').Contains("/Tests/")) continue;
                foreach (var literal in LiteralsInLocCalls(File.ReadAllText(file)))
                    if (!Turkish.Strings.ContainsKey(literal)) missing.Add($"{Path.GetFileName(file)}: {literal}");
            }
            Assert.IsEmpty(missing, string.Join("\n", missing));
        }

        // English output is the same text as before, and the rules engine's English message is its template filled in.
        [Test]
        public void EnglishTextIsUnchanged()
        {
            Assert.AreEqual(("Ready to fly", true), BenchPanelViewModel.Status(false, new Metrics { HoverThrottle = .5 }));
            Assert.AreEqual("It will hover near 54% throttle.", BenchPanelViewModel.FlyHint(null, new Metrics { HoverThrottle = .54 }));
            Assert.AreEqual("Take off to 1 m", MissionHudViewModel.ObjectiveText(ObjectiveDefinition.Takeoff(1f)));
            Assert.AreEqual(" Hover is near 64%.", FlightHelpText.HoverHint(.64f));
            foreach (var f in Findings())
                Assert.AreEqual(f.Message, BenchPanelViewModel.Message(f));
        }

        // Everything a player can see, in the other languages, with nothing left untranslated.
        [Test]
        public void ASweepOverEveryScreenFindsNothingUntranslated([Values(Language.Turkish, Language.Arabic)] Language language)
        {
            Loc.Set(language);
            var shown = new List<string>();

            // Bench panel.
            foreach (var slot in BenchPanelViewModel.Slots)
            {
                shown.Add(BenchPanelViewModel.SlotLabel(slot));
                shown.Add(BenchPanelViewModel.RestingNote(slot, 12));
            }
            shown.Add(BenchPanelViewModel.Status(true, new Metrics()).text);
            shown.Add(BenchPanelViewModel.Status(false, new Metrics()).text);
            shown.Add(BenchPanelViewModel.Status(false, new Metrics { HoverThrottle = .5 }).text);
            shown.Add(BenchPanelViewModel.FlyHint(null, new Metrics { HoverThrottle = .5 }));
            foreach (var reason in new[] { "Fix the errors first.", "Fit the missing parts first.", "Some part masses are unknown, so the weight is unknown.",
                         "The motor's thrust is unknown.", "The frame's size is unknown.",
                         "Too heavy for these motors, as far as we can estimate. Choose a lighter battery or stronger motors." })
                shown.Add(BenchPanelViewModel.FlyHint(reason, new Metrics()));
            shown.Add(BenchPanelViewModel.Controls(true));
            shown.Add(BenchPanelViewModel.Controls(false));
            shown.Add(BenchPanelViewModel.FlyButton);
            shown.Add(BenchPanelViewModel.ColourHint);
            foreach (FlyZone.Core.MissionChoice mission in System.Enum.GetValues(typeof(FlyZone.Core.MissionChoice)))
                shown.Add(BenchPanelViewModel.MissionButton(mission));
            shown.Add(BenchPanelViewModel.MissionHint(FlyZone.Core.MissionChoice.SearchRescue, false, false));
            shown.Add(BenchPanelViewModel.MissionHint(FlyZone.Core.MissionChoice.SearchRescue, true, false));
            foreach (var kit in new[] { new SearchKit(false, 1, false), new SearchKit(true, 4, true) })
            {
                shown.Add(SearchHudViewModel.CameraLine(kit, 1, 12));
                shown.Add(SearchHudViewModel.Keys(kit));
            }
            foreach (var place in FlyZone.EditorTools.SearchMissionBuilder.Places())
                shown.Add(SearchHudViewModel.Guide(false, 3, null, 2, false, place.Name, 0, 10));
            shown.Add(SearchHudViewModel.Guide(true, 3, null, 2, false, null, 0, 10));
            shown.Add(SearchHudViewModel.Guide(false, 3, 1, 2, false, null, 0, 10));
            shown.Add(SearchHudViewModel.Guide(false, 3, null, 2, false, null, 0, 10));
            shown.Add(SearchHudViewModel.Guide(false, 3, null, 2, false, "Village", 0, 10, 9, 5));
            shown.Add(SearchHudViewModel.Guide(false, 3, null, 2, true, null, 0, 10));
            shown.AddRange(SearchTexts());
            shown.Add(Loc.T("COLOURS"));
            foreach (var part in FlyZone.Core.DroneLook.Parts)
            {
                shown.Add(BenchPanelViewModel.ColourLabel(part));
                shown.AddRange(FlyZone.Core.DroneLook.Choices(part).Select(c => Loc.T(c.Name)));
            }
            shown.AddRange(BenchPanelViewModel.Numbers(new Metrics
            {
                AllUpWeightG = 2060, ThrustToWeight = 3.4, HoverThrottle = .3, FlightTimeMin = 19, PayloadPowerW = 23,
            }));
            shown.AddRange(Findings().Select(BenchPanelViewModel.FindingText));

            // Part cards, built from the catalog the way the Part Definitions builder does.
            foreach (var card in PartDefinitionMapper.Map(catalog))
            {
                shown.Add(InfoCardViewModel.Description(card));
                shown.AddRange(card.specs.Select(InfoCardViewModel.Spec));
                shown.AddRange(card.choices.SelectMany(c => c.specs).Select(InfoCardViewModel.Spec));
                shown.Add(InfoCardViewModel.ChoiceLabel(0, card.displayName, true));
            }
            shown.Add(InfoCardViewModel.Spec(new PartSpec { label = "Mass", value = "TODO(human)", unit = "g" }));
            shown.Add(InfoCardViewModel.FlightEffect((null, null)));
            shown.Add(InfoCardViewModel.FlightEffect((.12, -4)));
            shown.Add(InfoCardViewModel.EffectHint("motor"));
            shown.AddRange(InfoCardViewModel.EffectHint("propeller").Split('\n'));
            shown.Add(InfoCardViewModel.Title);
            shown.Add(InfoCardViewModel.ChoicesTitle(true));
            shown.Add(InfoCardViewModel.ChoicesTitle(false));
            shown.Add(InfoCardViewModel.Controls);

            // Mission HUD, through a real mission run.
            shown.AddRange(MissionTexts());

            // Flight help.
            shown.AddRange(KeyList.Flight.Concat(KeyList.Workshop).Append(KeyList.Gamepad).SelectMany(r => new[] { r.keys, r.meaning }));
            shown.Add(FlightHelpText.Status(false, .5f, true, .2f, .05f));
            shown.Add(FlightHelpText.Status(false, 0f, false, float.NaN, .05f, 1.2f));
            shown.Add(FlightHelpText.Status(true, .6f, false, 1.5f, .05f));
            shown.Add(FlightHelpText.Status(false, 0f, true, 0f, .05f, .6f, armingLocked: true));
            shown.Add(FlightHelpText.Status(false, 0f, true, 0f, .05f, .6f, crashed: true));
            shown.Add(FlightHelpText.Status(false, 0f, true, 0f, .05f, .6f, grounded: true));
            shown.Add(FlightHelpText.Status(true, .6f, true, 1f, .05f, .6f, motorPower: .5f));
            shown.Add(FlightHelpText.Assist(on: true, acro: false));
            shown.Add(FlightHelpText.Assist(on: false, acro: false));
            shown.Add(FlightHelpText.Assist(on: false, acro: true));
            shown.Add(FlightHelpText.KeysHidden);
            // On-screen sticks.
            foreach (bool on in new[] { true, false })
            {
                var sticks = new FakeSticks { HoverAssistOn = on };
                shown.Add(FlyZone.UI.Flight.StickHudViewModel.LeftLabel(sticks));
                shown.Add(FlyZone.UI.Flight.StickHudViewModel.ThrottleText(sticks));
                shown.Add(FlyZone.UI.Flight.StickHudViewModel.Tag(sticks));
            }
            shown.Add(FlyZone.UI.Flight.StickHudViewModel.RightLabel);
            shown.Add(FlyZone.UI.Flight.StickHudViewModel.HoverLabel);
            // Settings menu.
            shown.Add(FlyZone.UI.Missions.SettingsViewModel.Title);
            shown.Add(FlyZone.UI.Missions.SettingsViewModel.Paused);
            shown.Add(FlyZone.UI.Missions.SettingsViewModel.AltitudeHold);
            shown.Add(FlyZone.UI.Missions.SettingsViewModel.Acro);
            shown.Add(FlyZone.UI.Missions.SettingsViewModel.Wind);
            shown.Add(FlyZone.UI.Missions.SettingsViewModel.Volume(.5f));
            shown.Add(FlyZone.UI.Missions.SettingsViewModel.Sensitivity(.6f));
            shown.AddRange(new[] { FlyZone.UI.Missions.SettingsViewModel.AltitudeHoldNote, FlyZone.UI.Missions.SettingsViewModel.AcroNote, FlyZone.UI.Missions.SettingsViewModel.FullScreen,
                FlyZone.UI.Missions.SettingsViewModel.Quality, FlyZone.UI.Missions.SettingsViewModel.QualityNote, FlyZone.UI.Missions.SettingsViewModel.Hint,
                FlyZone.UI.Missions.SettingsViewModel.KeysInFlight, FlyZone.UI.Missions.SettingsViewModel.KeysInWorkshop });
            foreach (SettingsGroup group in System.Enum.GetValues(typeof(SettingsGroup))) shown.Add(SettingsViewModel.Group(group));
            foreach (FlyZone.Core.PictureQuality quality in System.Enum.GetValues(typeof(FlyZone.Core.PictureQuality))) shown.Add(SettingsViewModel.QualityChoice(quality));
            shown.AddRange(new[] { SettingsViewModel.ControllerSet, SettingsViewModel.ControllerCancel, SettingsViewModel.ControllerInvert,
                SettingsViewModel.ControllerReset, SettingsViewModel.ControllerWaiting,
                SettingsViewModel.ControllerStatus(null, null), SettingsViewModel.ControllerStatus(null, "TX12"),
                SettingsViewModel.ControllerStatus(FlyZone.Core.ControllerControl.Yaw, null),
                SettingsViewModel.ControllerStatus(FlyZone.Core.ControllerControl.Arm, null),
                SettingsViewModel.ThrottlePercent(.5f), SettingsViewModel.AxisPercent(-.4f) });
            foreach (FlyZone.Core.ControllerControl control in FlyZone.Core.ControllerSettings.All)
                shown.Add(SettingsViewModel.ControllerLabel(control));
            // Start screen.
            shown.Add(StartMenu.Tagline);
            shown.Add(StartMenu.Hint);
            foreach (var item in StartMenu.Items) shown.AddRange(new[] { StartMenu.Text(item), StartMenu.Note(item, true), StartMenu.Note(item, false) });
            shown.AddRange(new[] { StartMenu.WhichFlight, StartMenu.FlightHint });
            foreach (var flight in StartMenu.Flights)
            {
                shown.Add(StartMenu.Text(flight));
                if (flight.HasValue) shown.Add(StartMenu.Note(flight.Value));
            }
            shown.Add(FlyZone.UI.Missions.SettingsViewModel.Defaults);
            shown.Add(FlyZone.UI.Missions.SettingsViewModel.Hangar);
            shown.Add(FlyZone.UI.Missions.SettingsViewModel.Resume(true));
            shown.Add(FlyZone.UI.Missions.SettingsViewModel.Resume(false));
            shown.Add(FlyZone.UI.QuitButton.Text(false));
            shown.Add(FlyZone.UI.QuitButton.Text(true));
            foreach (FlyZone.Core.WindStrength wind in System.Enum.GetValues(typeof(FlyZone.Core.WindStrength)))
                shown.Add(FlyZone.UI.Missions.SettingsViewModel.WindChoice(wind));

            // Pre-flight check.
            shown.AddRange(new[] { PreflightViewModel.Title, PreflightViewModel.Front, PreflightViewModel.Clockwise,
                PreflightViewModel.Anticlockwise, PreflightViewModel.ArmBlocked, PreflightViewModel.BatteryTag(6) });
            for (var step = PreflightStep.Propellers; step < PreflightStep.Done; step++)
            {
                shown.Add(PreflightViewModel.StepLabel(step, PreflightStep.Battery));
                shown.Add(PreflightViewModel.Heading(step));
                shown.Add(PreflightViewModel.Body(step, 6, 10000));
                shown.Add(PreflightViewModel.Button(step));
            }
            shown.Add(PreflightViewModel.Body(PreflightStep.Battery, 4));
            shown.Add(PreflightViewModel.Body(PreflightStep.Battery));

            Assert.IsEmpty(Loc.Missing, "untranslated: " + string.Join(" | ", Loc.Missing));
            if (language == Language.Turkish) Assert.That(string.Join("\n", shown), Does.Contain("Şasi").And.Contain("Uçmaya hazır").And.Contain("%30"));
        }

        IEnumerable<string> SearchTexts()
        {
            var mission = ScriptableObject.CreateInstance<MissionDefinition>();
            try
            {
                var find = ObjectiveDefinition.FindPeople(3);
                mission.Configure("Search and rescue", new[] { find }, 60f, 20f, new ScoreWeights(1f, 1f, 1f, 1f), Vector3.zero, 1f);
                yield return MissionHudViewModel.Title(mission);
                yield return MissionHudViewModel.RowText(find, ObjectiveRowState.Current, 1);
                var drone = new FakeTelemetry();
                drone.At(new Vector3(0f, 5f, 0f));
                using (var runner = new MissionRunner(mission, drone))
                {
                    runner.Tick(.02f);
                    yield return MissionHudViewModel.Status(runner);
                    yield return MissionHudViewModel.ResultDetail(runner);
                    runner.CameTooClose();
                    for (int i = 0; i < 3; i++) runner.PersonFound();
                    yield return MissionHudViewModel.ResultDetail(runner);
                }
            }
            finally
            {
                Object.DestroyImmediate(mission);
            }
        }

        IEnumerable<string> MissionTexts()
        {
            var mission = ScriptableObject.CreateInstance<MissionDefinition>();
            try
            {
                var steps = new[]
                {
                    ObjectiveDefinition.Takeoff(1f), ObjectiveDefinition.Hover(1f, 2f), ObjectiveDefinition.Gate(0), ObjectiveDefinition.Land(),
                };
                mission.Configure("Training flight 1", steps, 60f, 20f, new ScoreWeights(1f, 1f, 1f), Vector3.zero, 1f);
                yield return MissionHudViewModel.Title(mission);
                yield return MissionHudViewModel.RetryHint;
                foreach (var step in steps) yield return MissionHudViewModel.ObjectiveText(step);

                var drone = new FakeTelemetry();
                drone.At(new Vector3(0f, .23f, 0f));
                using (var runner = new MissionRunner(mission, drone))
                {
                    yield return MissionHudViewModel.Status(runner);           // waiting
                    drone.At(new Vector3(0f, 1.5f, 0f));
                    runner.Tick(.02f);
                    runner.Tick(.02f);
                    yield return MissionHudViewModel.Status(runner);           // hovering
                    for (int i = 0; i < 120; i++) runner.Tick(.02f);
                    yield return MissionHudViewModel.Status(runner);           // gates
                    yield return MissionHudViewModel.Status(runner, true);
                    yield return MissionHudViewModel.PointerDistance(12);
                    runner.GatePassed(0, GateDirection.Backward);
                    yield return MissionHudViewModel.Status(runner);
                    runner.GatePassed(2, GateDirection.Forward);
                    yield return MissionHudViewModel.Status(runner);
                    drone.Crash();
                    yield return MissionHudViewModel.Status(runner);           // crashed
                    yield return MissionHudViewModel.ResultTitle(runner.State, runner.FailReason);
                    yield return MissionHudViewModel.ResultScore(runner.Result);
                    yield return MissionHudViewModel.ResultDetail(runner);
                }
                foreach (var state in new[] { MissionState.Completed, MissionState.Failed })
                    yield return MissionHudViewModel.ResultTitle(state, MissionFailReason.TimedOut);
                yield return MissionHudViewModel.ResultTitle(MissionState.Failed, MissionFailReason.Crashed);
                yield return MissionHudViewModel.ResultScore(new MissionResult());
                yield return MissionHudViewModel.ResultDetail(new MissionResult(), 4);
            }
            finally
            {
                Object.DestroyImmediate(mission);
            }
        }

        // Builds that raise every rule: the reference build with each catalog part swapped in, an empty build,
        // and made-up parts with unknown and clashing numbers.
        IEnumerable<Finding> Findings()
        {
            var reference = catalog.ReferenceBuilds["zd550-class-reference"]
                .Where(p => !string.IsNullOrEmpty(p.Value)).ToDictionary(p => p.Key, p => p.Value);
            foreach (var f in RulesEngine.Evaluate(new Dictionary<string, string>(), catalog).Findings) yield return f;
            foreach (var part in catalog.Parts)
            {
                var build = new Dictionary<string, string>(reference) { [part.Slot] = part.Id };
                foreach (var f in RulesEngine.Evaluate(build, catalog).Findings) yield return f;
            }

            Part P(string slot, string id) => new Part { Slot = slot, Id = id, Name = "Test " + id };
            var unknown = new[]
            {
                P("frame", "f"), P("motor", "m"), P("esc", "e"), P("propeller", "p"), P("battery", "b"), P("flightController", "c"),
                P("lidar", "l"),
            };
            foreach (var f in Evaluate(unknown)) yield return f;

            var known = new[]
            {
                new Part { Slot = "frame", Id = "f", Name = "Frame", MassG = 500, MaxPropIn = 5 },
                new Part { Slot = "motor", Id = "m", Name = "Motor", MassG = 100, MaxThrustG = 300, HoverCurrentA = 3, MinCells = 3, MaxCells = 4, MaxCurrentA = 30 },
                new Part { Slot = "esc", Id = "e", Name = "ESC", MassG = 20, Channels = 1, ContinuousCurrentA = 32, MinCells = 2, MaxCells = 4, Protocols = new[] { "PWM" } },
                new Part { Slot = "propeller", Id = "p", Name = "Prop", MassG = 10, DiameterIn = 10 },
                new Part { Slot = "battery", Id = "b", Name = "Pack", MassG = 600, Cells = 6, CapacityMah = 3000 },
                new Part { Slot = "flightController", Id = "c", Name = "FC", MassG = 30, EscProtocols = new[] { "DShot600" } },
                new Part { Slot = "lidar", Id = "l", Name = "Lidar", MassG = 200, PowerW = 5 },
            };
            foreach (var f in Evaluate(known)) yield return f;              // cells, protocols, diameter, thrust, pack voltage
            known[1].MaxThrustG = 900;
            known[2].ContinuousCurrentA = 20;
            foreach (var f in Evaluate(known)) yield return f;              // warning thrust, ESC too small
            known[4].Cells = null;
            foreach (var f in Evaluate(known)) yield return f;              // cell count unknown
            known[4].Cells = 4;
            known[1].MinCells = null;
            foreach (var f in Evaluate(known)) yield return f;              // cell range unknown
        }

        static Finding[] Evaluate(Part[] parts) =>
            RulesEngine.Evaluate(parts.ToDictionary(p => p.Slot, p => p.Id), new Catalog(parts)).Findings;

        // String literals inside Loc.T( … ) and Loc.F( … ) calls, across lines, with C# escapes undone.
        static IEnumerable<string> LiteralsInLocCalls(string source)
        {
            foreach (Match call in Regex.Matches(source, @"Loc\.[TF]\("))
            {
                int depth = 1;
                for (int i = call.Index + call.Length; i < source.Length && depth > 0; i++)
                {
                    char c = source[i];
                    if (c == '(') depth++;
                    else if (c == ')') depth--;
                    else if (c == '"' && source[i - 1] != '@' && source[i - 1] != '$')
                    {
                        var text = new StringBuilder();
                        for (i++; i < source.Length && source[i] != '"'; i++)
                        {
                            if (source[i] != '\\') { text.Append(source[i]); continue; }
                            char next = source[++i];
                            text.Append(next == 'n' ? '\n' : next == 't' ? '\t' : next);
                        }
                        yield return text.ToString();
                    }
                }
            }
        }
    }
}
