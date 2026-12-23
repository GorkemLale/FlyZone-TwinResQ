using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
using FlyZone.UI.Hangar;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public sealed class DroneBuildTests
    {
        Catalog catalog;

        [SetUp]
        public void SetUp() => catalog = Catalog.Parse(File.ReadAllText("data/parts/catalog.json"));

        DroneBuild From(string reference)
        {
            var build = new DroneBuild(catalog);
            foreach (var pair in catalog.ReferenceBuilds[reference].Where(p => p.Value != null))
                Assert.IsTrue(build.Install(pair.Key, pair.Value), pair.Key);
            return build;
        }

        // A 4-in-1 ESC shares the battery itself: the bench never fits it beside a power distribution board, and says why.
        [Test]
        public void AFourInOneEscAndADistributionBoardNeverGoOnTogether()
        {
            const string fourInOne = "speedybee-bls-50a-4in1", single = "tmotor-air-40a", plain = "holybro-pm02-v3";
            var boards = new[] { "holybro-pm07", "matek-pdb-hex", "holybro-pm03d" }; // PM03D: outputs not counted, but it has them
            var build = new DroneBuild(catalog);
            Assert.IsTrue(build.Install("frame", "readytosky-zd550"));
            Assert.IsTrue(build.Install("esc", fourInOne));
            foreach (var board in boards)
            {
                Assert.AreEqual(DroneBuild.EscFirst, build.Blocker("powerBoard", board), board);
                Assert.IsFalse(build.CanMount("powerBoard", board) || build.Install("powerBoard", board), board);
            }
            Assert.IsTrue(build.CanMount("powerBoard"), "the slot stays open");
            Assert.IsTrue(build.Install("powerBoard", plain), "a power module without ESC outputs goes on");
            Assert.IsFalse(build.Findings.Any(f => f.RuleId == "esc-board-clash"));

            Assert.IsTrue(build.Remove("powerBoard") && build.Remove("esc"));
            Assert.IsTrue(build.Install("powerBoard", boards[0]));
            Assert.IsTrue(build.Install("esc", single), "single ESCs share the board");
            Assert.AreEqual(DroneBuild.BoardFirst, build.Blocker("esc", fourInOne));
            Assert.IsFalse(build.Install("esc", fourInOne));
            Assert.AreEqual(single, build["esc"]);

            // A build that has both (saved before this rule) is an error, and either part can still be taken off.
            var both = new DroneBuild(catalog, new Dictionary<string, string>
                { ["esc"] = fourInOne, ["powerBoard"] = boards[1], ["frame"] = "readytosky-zd550" });
            Assert.IsTrue(both.Findings.Any(f => f.RuleId == "esc-board-clash" && f.Severity == "error"));
            Assert.IsFalse(both.Findings.Any(f => f.RuleId == "not-needed"), "not also \"not needed\"");
            Assert.IsNull(both.Blocker("esc", fourInOne), "what is on can come off");
            Assert.IsTrue(both.Remove("powerBoard"));

            foreach (var reference in catalog.ReferenceBuilds)
            {
                var parts = reference.Value.Where(p => p.Value != null).ToDictionary(p => p.Key, p => p.Value);
                Assert.IsFalse(new DroneBuild(catalog, parts).Findings.Any(f => f.RuleId == "esc-board-clash"), reference.Key);
            }
            foreach (var language in new[] { FlyZone.Core.Text.Language.Turkish, FlyZone.Core.Text.Language.Arabic })
            {
                FlyZone.Core.Text.Loc.Set(language);
                foreach (var why in new[] { DroneBuild.EscFirst, DroneBuild.BoardFirst })
                    Assert.AreNotEqual(why, FlyZone.Core.Text.Loc.T(why), language + ": " + why);
            }
            FlyZone.Core.Text.Loc.Set(FlyZone.Core.Text.Language.English);
        }

        [Test]
        public void MatchesTheRulesEngineForTheSameParts()
        {
            var build = From("zd550-class-reference");
            var (findings, metrics) = RulesEngine.Evaluate(catalog.ReferenceBuilds["zd550-class-reference"], catalog);
            CollectionAssert.AreEqual(findings.Select(f => f.RuleId + f.Severity + f.Message),
                build.Findings.Select(f => f.RuleId + f.Severity + f.Message));
            Assert.AreEqual(metrics.AllUpWeightG, build.Metrics.AllUpWeightG);
            Assert.AreEqual(metrics.HoverThrottle, build.Metrics.HoverThrottle);
            Assert.AreEqual(metrics.FlightTimeMin, build.Metrics.FlightTimeMin);
        }

        // Issue #71: every slot offers real alternatives, and each one installs on the bench and adds its mass.
        [TestCase("camera", "caddx-ant")]
        [TestCase("companionComputer", "modalai-voxl-2")]
        [TestCase("gnss", "holybro-micro-m10-gps")]
        [TestCase("gimbalCamera", "siyi-zr10")]
        [TestCase("gimbalCamera", "siyi-zr30")]
        [TestCase("lidar", "livox-mid-360")]
        [TestCase("lidar", "benewake-tfmini-s")]
        public void NewAlternativesInstallAndAddTheirMass(string slot, string id)
        {
            var build = From("starter-compatible");
            build.Remove(slot);
            double? before = build.Metrics.AllUpWeightG;
            Assert.IsTrue(build.Install(slot, id));
            Assert.AreEqual(id, build[slot]);
            Assert.AreEqual(before.Value + build.Part(slot).MassG.Value, build.Metrics.AllUpWeightG.Value, 1e-9);
        }

        [Test]
        public void EverySlotOffersAtLeastThreeChoices()
        {
            var build = new DroneBuild(catalog);
            foreach (string slot in catalog.Parts.Select(p => p.Slot).Distinct())
                Assert.GreaterOrEqual(build.Choices(slot).Count(), 3, slot);
        }

        [Test]
        public void EmptyRequiredSlotsAreErrorsAndACompatibleBuildHasNone()
        {
            var empty = new DroneBuild(catalog);
            Assert.AreEqual(6, empty.Findings.Count(f => f.RuleId == "missing-slot" && f.Severity == "error"));
            StringAssert.StartsWith("Choose a part", empty.Findings.First().Message);
            Assert.IsTrue(empty.HasErrors);

            var starter = From("starter-compatible");
            Assert.IsFalse(starter.HasErrors, string.Join("\n", starter.Findings.Select(f => f.Message)));
            Assert.IsTrue(starter.Metrics.HoverThrottle > 0);
        }

        [Test]
        public void PropellersNeedMotorsEvenWhenRestoredInReverseOrder()
        {
            var saved = new Dictionary<string, string> { ["propeller"] = "tmotor-p14x4-8-cf" };
            saved["motor"] = "tmotor-mn3508-kv380";
            Assert.IsEmpty(new DroneBuild(catalog, saved).Slots, "neither part can be restored without a frame");
            saved["frame"] = "readytosky-zd550";
            var build = new DroneBuild(catalog, saved);
            Assert.AreEqual(saved["propeller"], build["propeller"]);
            Assert.IsTrue(build.Remove("motor"));
            Assert.IsNull(build["propeller"]);
            Assert.IsFalse(build.Install("propeller", saved["propeller"]));
            Assert.IsTrue(build.Findings.Any(f => f.RuleId == "missing-slot" && f.Slots.Contains("propeller")));
            Assert.IsTrue(build.Install("motor", saved["motor"]));
            Assert.IsTrue(build.Install("propeller", saved["propeller"]));

            saved.Remove("motor");
            Assert.IsNull(new DroneBuild(catalog, saved)["propeller"]);
        }

        [Test]
        public void EverySlotHasASeatAndNeedsAFrame()
        {
            var build = new DroneBuild(catalog);
            Assert.IsNull(build.MountedOn("frame"));
            foreach (string slot in AssemblyGuide.Order.Where(s => s != "frame"))
            {
                Assert.AreEqual(slot == "propeller" ? "motor" : "frame", build.MountedOn(slot), slot);
                Assert.IsFalse(build.Install(slot, build.Choices(slot).First().Id), slot);
            }
        }

        [Test]
        public void ChangingTheFrameTakesOffEveryPartIncludingThePropellersAndStack([Values(false, true)] bool replace)
        {
            var build = new DroneBuild(catalog);
            foreach (string slot in AssemblyGuide.Order)
            {
                string id = slot switch
                {
                    "frame" => "tbs-source-one-v5",
                    "esc" => "speedybee-bls-50a-4in1",
                    "powerBoard" => "holybro-pm02-v3", // a module without distribution outputs fits beside the 4-in-1
                    "flightController" => "speedybee-f7-v3",
                    _ => build.Choices(slot).First().Id,
                };
                Assert.IsTrue(build.Install(slot, id), slot);
            }
            Assert.AreEqual("esc", build.MountedOn("flightController"));
            Assert.IsFalse(build.Install("frame", build["frame"]));
            Assert.AreEqual(AssemblyGuide.Order.Length, build.Slots.Count);

            if (replace)
            {
                Assert.IsTrue(build.Install("frame", "readytosky-zd550"));
                CollectionAssert.AreEqual(new[] { "frame" }, build.Slots.Keys);
                Assert.AreEqual("readytosky-zd550", build["frame"]);
            }
            else
            {
                Assert.IsTrue(build.Remove("frame"));
                Assert.IsEmpty(build.Slots);
            }
            CollectionAssert.AreEqual(AssemblyGuide.Order, build.LastRemoved.Select(p => p.Slot));
        }

        [Test]
        public void ThePowerBoardComesOffWithTheFrameButDoesNotCarryThePartsItPowers()
        {
            var build = ReadyDrone.Build(catalog);
            Assert.AreEqual("frame", build.MountedOn("powerBoard"));
            Assert.IsTrue(build.Remove("powerBoard"));
            CollectionAssert.AreEqual(new[] { "powerBoard" }, build.LastRemoved.Select(p => p.Slot));
            Assert.AreEqual(ReadyDrone.Parts["esc"], build["esc"]);
            Assert.AreEqual(ReadyDrone.Parts["flightController"], build["flightController"]);
            Assert.IsTrue(build.Findings.Any(f => f.RuleId == "power-distribution" && f.Severity == "error"));

            Assert.IsTrue(build.Install("powerBoard", "holybro-pm07"));
            Assert.IsTrue(build.Install("frame", "holybro-x500-v2"));
            CollectionAssert.AreEqual(new[] { "frame" }, build.Slots.Keys);
            Assert.IsTrue(build.LastRemoved.Any(p => p.Id == "holybro-pm07"));
            StringAssert.Contains(BenchPanelViewModel.SlotLabel("powerBoard"), BenchPanelViewModel.ReturnedParts(build));
        }

        [Test]
        public void RechoosingInstalledPartsKeepsPropsOutUntilTheMotorsComeOff([Values] bool replace)
        {
            var build = ReadyDrone.Build(catalog);
            build.PropsOut = true;
            var before = build.Metrics;
            foreach (string slot in new[] { "frame", "motor", "propeller" })
                Assert.IsFalse(build.Install(slot, build[slot]));
            Assert.IsTrue(build.PropsOut);
            Assert.IsTrue(LoadoutFromBuild.Create(build).loadout.PropsOut);
            Assert.AreSame(before, build.Metrics);
            Assert.IsEmpty(build.LastRemoved);

            Assert.IsTrue(replace ? build.Install("motor", "tmotor-mn4014-kv400") : build.Remove("motor"));
            CollectionAssert.AreEqual(new[] { "motor", "propeller" }, build.LastRemoved.Select(p => p.Slot));
            Assert.IsFalse(build.PropsOut);
            Assert.IsNull(LoadoutFromBuild.Create(build).loadout);
            if (!replace) Assert.IsTrue(build.Install("motor", ReadyDrone.Parts["motor"]));
            Assert.IsTrue(build.Install("propeller", ReadyDrone.Parts["propeller"]));
            Assert.IsFalse(build.PropsOut);
        }

        [Test]
        public void OnlyARealMotorChangeTakesOffThePropellers()
        {
            var build = From("starter-compatible");
            var prop = build["propeller"];
            var esc = build["esc"];
            var before = build.Metrics;
            Assert.IsFalse(build.Install("motor", build["motor"]));
            Assert.IsFalse(build.Install("motor", "not-a-motor"));
            Assert.AreSame(before, build.Metrics);
            Assert.AreEqual(prop, build["propeller"]);
            Assert.IsEmpty(build.LastRemoved);

            Assert.IsTrue(build.Install("motor", "tmotor-mn3508-kv380"));
            Assert.IsNull(build["propeller"]);
            Assert.AreEqual(esc, build["esc"], "the ESC is fixed to the arm");
            CollectionAssert.AreEqual(new[] { "motor", "propeller" }, build.LastRemoved.Select(p => p.Slot));
            Assert.IsTrue(build.Findings.Any(f => f.RuleId == "missing-slot" && f.Slots.Contains("propeller")));
            Assert.AreEqual(RulesEngine.Evaluate(build.Slots, catalog).Metrics.AllUpWeightG, build.Metrics.AllUpWeightG);
            Assert.IsTrue(build.Install("propeller", prop), "the propeller must be chosen again");
            Assert.IsEmpty(build.LastRemoved);
        }

        [TestCase("tbs-source-one-v5", "speedybee-bls-50a-4in1", true)]
        [TestCase("tbs-source-one-v5", "tmotor-air-40a", false)]
        [TestCase("readytosky-zd550", "speedybee-bls-50a-4in1", false)]
        public void ControllerFollowsOnlyTheEscItSitsOn(string frame, string esc, bool stacked)
        {
            foreach (bool replace in new[] { false, true })
            {
                var build = new DroneBuild(catalog);
                build.Install("frame", frame);
                build.Install("esc", esc);
                build.Install("flightController", "speedybee-f7-v3");
                build.Install("receiver", "radiomaster-rp1-v2");
                Assert.AreEqual(stacked ? "esc" : "frame", build.MountedOn("flightController"));
                Assert.IsFalse(build.Install("esc", esc));
                Assert.IsNotNull(build["flightController"]);
                Assert.IsTrue(replace ? build.Install("esc", "holybro-tekko32-f4-45a") : build.Remove("esc"));
                Assert.AreEqual(stacked, build["flightController"] == null);
                Assert.AreEqual("radiomaster-rp1-v2", build["receiver"]);
            }
        }

        [Test]
        public void InstallReplacesRemoveClearsAndInvalidPartsAreRefused()
        {
            var build = new DroneBuild(catalog);
            Assert.IsFalse(build.Install("motor", "readytosky-zd550"), "a frame is not a motor");
            Assert.IsFalse(build.Install("motor", "no-such-part"));
            Assert.IsTrue(build.Install("frame", "readytosky-zd550"));
            Assert.IsFalse(build.Install("frame", "readytosky-zd550"), "same part again changes nothing");
            Assert.IsTrue(build.Install("frame", "holybro-x500-v2"));
            Assert.AreEqual("holybro-x500-v2", build["frame"]);
            Assert.IsFalse(build.Findings.Any(f => f.RuleId == "missing-slot" && f.Slots.Contains("frame")));
            Assert.IsTrue(build.Remove("frame"));
            Assert.IsNull(build["frame"]);
            Assert.IsFalse(build.Remove("frame"));
            Assert.IsTrue(build.Findings.Any(f => f.RuleId == "missing-slot" && f.Slots.Contains("frame")));
        }

        [Test]
        public void AHeavierBatteryRaisesWeightAndHoverThrottle()
        {
            var light = From("zd550-class-reference");
            var heavy = From("zd550-class-reference");
            light.Install("battery", "tattu-5200mah-4s-35c");
            Assert.Less(light.Metrics.AllUpWeightG, heavy.Metrics.AllUpWeightG);
            Assert.Less(light.Metrics.HoverThrottle, heavy.Metrics.HoverThrottle);
        }

        [Test]
        public void VariantScaleFollowsTheCatalogAndUnknownSizesFollowTheMass()
        {
            Part P(string id) => catalog.Parts.Single(p => p.Id == id);
            Assert.AreEqual(500f / 550f, PartScale.Frame(P("holybro-x500-v2"), P("readytosky-zd550")), 1e-5f);
            var prop = PartScale.Of(P("apc-10x4-5-mr"), P("tmotor-p14x4-8-cf"));
            Assert.AreEqual(10f / 14f, prop.x, 1e-5f);
            Assert.AreEqual(1f, prop.y);
            // No size in the catalog: same density as the reference, so length scales with the cube root of the mass.
            Assert.AreEqual(Mathf.Pow(436.5f / 1517, 1f / 3), PartScale.Of(P("tattu-5200mah-4s-35c"), P("tattu-10000mah-6s-25c")).x, 1e-4f);
            Assert.AreEqual(Vector3.one, PartScale.Of(P("holybro-m9n-gps-v2"), P("holybro-m10-gps-v2")), "same size in the catalog");
            Assert.AreEqual(Vector3.one, PartScale.Of(P("holybro-blheli-s-20a"), P("tmotor-air-40a")), "neither size nor mass known");
        }
    }

    public sealed class HangarBenchStateTests
    {
        [Test]
        public void ArrowsBrowsePastTheLastStandToTheBenchAndBack()
        {
            var state = new HangarState(2, false, hasBench: true);
            Assert.IsTrue(state.Next(false));
            Assert.AreEqual(0, state.Stand);
            state.Next(false);
            Assert.IsTrue(state.Next(false));
            Assert.IsTrue(state.Bench);
            Assert.IsNull(state.Stand);
            state.Next(false);
            Assert.AreEqual(0, state.Stand);
            Assert.IsTrue(state.Previous(false));
            Assert.IsTrue(state.Bench);
            Assert.IsFalse(state.ShowBench(false), "already there");
            Assert.IsTrue(state.Back(false));
            Assert.IsFalse(state.Bench);
        }

        [Test]
        public void WithoutABenchNothingChanges()
        {
            var state = new HangarState(2, false);
            Assert.IsFalse(state.ShowBench(false));
            state.Previous(false);
            Assert.AreEqual(1, state.Stand);
            state.Next(false);
            Assert.AreEqual(0, state.Stand);
        }
    }

    public sealed class BenchPanelTextTests
    {
        [TearDown]
        public void TearDown() => Loc.Set(Language.English);

        [Test]
        public void TheCardExplainsOnlyTheConflictingEscOrBoard([Values] Language language)
        {
            Loc.Set(language);
            const string stack = "speedybee-bls-50a-4in1", board = "holybro-pm07";
            var build = ReadyDrone.Build(Catalog.Parse(File.ReadAllText("data/parts/catalog.json")));
            Assert.AreEqual(Loc.T(DroneBuild.BoardFirst), InfoCardViewModel.MountBlocker(build, "esc", stack));
            Assert.IsNull(InfoCardViewModel.MountBlocker(build, "esc", "holybro-tekko32-f4-45a"));
            var before = build.Metrics;
            Assert.IsFalse(build.Install("esc", stack));
            Assert.AreSame(before, build.Metrics);
            Assert.IsEmpty(build.LastRemoved);
            Assert.AreEqual(board, build["powerBoard"]);
            Assert.AreEqual(ReadyDrone.Parts["esc"], build["esc"]);

            Assert.IsTrue(build.Remove("powerBoard"));
            Assert.IsTrue(build.Install("esc", stack));
            Assert.AreEqual(Loc.T(DroneBuild.EscFirst), InfoCardViewModel.MountBlocker(build, "powerBoard", board));
            Assert.IsNull(InfoCardViewModel.MountBlocker(build, "powerBoard", "holybro-pm02-v3"));
        }

        [TestCase(Language.English, "Back on the shelves", "Propellers ×4", "Mount the frame first")]
        [TestCase(Language.Turkish, "Raflara dönen parçalar", "Pervaneler ×4", "Önce şasiyi tak")]
        [TestCase(Language.Arabic, "القطع التي عادت إلى الرفوف", "المراوح ×4", "ركّب الهيكل أولًا")]
        public void TheBenchNamesReturnedPartsAndExplainsMissingSupports(Language language, string heading, string props, string frame)
        {
            Loc.Set(language);
            var build = ReadyDrone.Build(Catalog.Parse(File.ReadAllText("data/parts/catalog.json"), gameNames: true));
            Assert.IsNull(BenchPanelViewModel.ReturnedParts(build));
            string oldMotor = build.Part("motor").Name;
            StringAssert.Contains(oldMotor, InfoCardViewModel.RemoveLabel(oldMotor));
            build.Install("motor", "tmotor-mn4014-kv400");
            var notice = BenchPanelViewModel.ReturnedParts(build);
            StringAssert.StartsWith(heading, notice);
            StringAssert.Contains(oldMotor, notice);
            StringAssert.Contains(props, notice);
            StringAssert.DoesNotContain(BenchPanelViewModel.SlotLabel("battery"), notice);
            Assert.IsNull(InfoCardViewModel.MountBlocker(build, "propeller"));
            build.Remove("motor");
            Assert.AreEqual(Loc.T("Mount the motors first"), InfoCardViewModel.MountBlocker(build, "propeller"));
            build.Remove("frame");
            Assert.AreEqual(frame, InfoCardViewModel.MountBlocker(build, "propeller"));
            Assert.AreEqual(frame, InfoCardViewModel.MountBlocker(build, "battery"));
            Assert.IsNull(InfoCardViewModel.MountBlocker(build, "frame"));
        }

        [Test]
        public void RestingNoteNamesThePartAndKeepsAcronyms()
        {
            Assert.AreEqual("! The gimbal camera hangs 5 mm below the landing gear, so the drone would land on it.",
                BenchPanelViewModel.RestingNote("gimbalCamera", 5.4f));
            StringAssert.Contains("The GNSS hangs", BenchPanelViewModel.RestingNote("gnss", 3));
            Assert.IsNull(BenchPanelViewModel.RestingNote(null, 0));
        }

        [Test]
        public void UnknownNumbersShowADashAndMissionPowerOnlyWhenPresent()
        {
            var lines = BenchPanelViewModel.Numbers(new Metrics { AllUpWeightG = 2840, HoverThrottle = .345 }).ToArray();
            CollectionAssert.AreEqual(new[]
            {
                "Weight  2.84 kg", "Thrust ÷ weight  —", "Hover throttle  35%", "Flight time  —"
            }, lines);
            Assert.AreEqual(5, BenchPanelViewModel.Numbers(new Metrics { PayloadPowerW = 25 }).Count());
            Assert.AreEqual(13, BenchPanelViewModel.Slots.Distinct().Count());
        }

        [Test]
        public void StatusSaysReadyOnlyWithoutErrorsAndWithKnownNumbers()
        {
            Assert.AreEqual(("Not ready to fly yet", false), BenchPanelViewModel.Status(true, new Metrics { HoverThrottle = .4 }));
            Assert.IsFalse(BenchPanelViewModel.Status(false, new Metrics()).ready);
            Assert.AreEqual(("Ready to fly", true), BenchPanelViewModel.Status(false, new Metrics { HoverThrottle = .4 }));
        }

        [Test]
        public void ChoiceButtonsNameTheirKeyAndInstalledState()
        {
            Assert.AreEqual("1   Tattu", InfoCardViewModel.ChoiceLabel(0, "Tattu", false));
            Assert.AreEqual("3   Tattu   ✓ on your drone", InfoCardViewModel.ChoiceLabel(2, "Tattu", true));
            Assert.AreEqual("Tattu", InfoCardViewModel.ChoiceLabel(9, "Tattu", false));
        }
    }

    public sealed class AssemblyBenchBuilderTests
    {
        readonly List<Object> created = new List<Object>();
        AssemblyBench bench;

        [SetUp]
        public void SetUp() => bench = BenchFixture.Create(created);

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
        }

        static readonly string[] BodySlots =
            { "battery", "flightController", "camera", "receiver", "companionComputer", "gnss", "gimbalCamera", "lidar" };

        // Active renderers of one mount, as boxes in drone millimetres.
        IEnumerable<Bounds> Boxes(PartMount m, bool risers = true)
        {
            var drone = m.mount.parent;
            foreach (var r in m.mount.GetComponentsInChildren<Renderer>())
            {
                if (!risers && BenchFixture.IsRiser(r.transform)) continue;
                var b = new Bounds(drone.InverseTransformPoint(r.bounds.center), Vector3.Scale(r.bounds.size, new Vector3(1000, 1000, 1000)));
                yield return b;
            }
        }

        static bool Overlap(Bounds a, Bounds b, float tolerance) =>
            Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x) > tolerance &&
            Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y) > tolerance &&
            Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z) > tolerance;

        // Issue #73: with the biggest parts on the ZD550, no two body parts touch and none enters a propeller disc.
        [Test]
        public void BodyPartsNeitherOverlapNorEnterAPropellerDisc(
            [Values("siyi-a8-mini", "siyi-zr10", "siyi-zr30")] string gimbal,
            [Values("unitree-l2", "livox-mid-360", "benewake-tfmini-s")] string lidar,
            [Values("holybro-m10-gps-v2", "holybro-micro-m10-gps")] string gnss,
            [Values("raspberry-pi-5", "modalai-voxl-2")] string companion)
        {
            foreach (var (slot, id) in new[]
            {
                ("motor", "tmotor-mn3508-kv380"), ("esc", "tmotor-air-40a"), ("propeller", "tmotor-p14x4-8-cf"),
                ("battery", "tattu-10000mah-6s-25c"), ("flightController", "holybro-pixhawk-6c"), ("camera", "caddx-ratel-2"),
                ("receiver", "radiomaster-rp1-v2"), ("companionComputer", companion), ("gnss", gnss),
                ("gimbalCamera", gimbal), ("lidar", lidar),
            })
                Assert.IsTrue(bench.Install(slot, id), id);

            var body = bench.Mounts.Where(m => BodySlots.Contains(m.slot)).ToArray();
            for (int i = 0; i < body.Length; i++)
            for (int j = i + 1; j < body.Length; j++)
                foreach (var a in Boxes(body[i]))
                foreach (var b in Boxes(body[j]))
                    Assert.IsFalse(Overlap(a, b, 1.5f), $"{body[i].slot} touches {body[j].slot}");

            float radius = (float)bench.Build.Part("propeller").DiameterIn.Value * 25.4f / 2;
            foreach (var prop in bench.Mounts.Where(m => m.slot == "propeller"))
            {
                var centre = prop.mount.localPosition;
                var discY = Boxes(prop).Aggregate((x, y) => { x.Encapsulate(y); return x; });
                foreach (var m in body)
                foreach (var b in Boxes(m))
                {
                    if (b.max.y < discY.min.y || b.min.y > discY.max.y) continue;
                    float dx = Mathf.Max(b.min.x - centre.x, 0, centre.x - b.max.x);
                    float dz = Mathf.Max(b.min.z - centre.z, 0, centre.z - b.max.z);
                    Assert.Greater(dx * dx + dz * dz, radius * radius, $"{m.slot} is inside a propeller disc");
                }
            }
        }

        [Test]
        public void APartWithKnownSizeShowsItsOwnModelAtRealSize()
        {
            Assert.IsTrue(bench.Install("gimbalCamera", "siyi-zr10"));
            var mount = bench.Mounts.Single(m => m.slot == "gimbalCamera");
            Assert.IsFalse(mount.visual.activeSelf, "the reference model is hidden");
            var own = mount.variants.Single(v => v.partId == "siyi-zr10").visual;
            Assert.IsTrue(own.activeSelf);
            Assert.AreEqual(Vector3.one, own.transform.localScale);
            // Without the plate and clamps that hang it on the rails: they are the frame's, not the gimbal's.
            var size = Boxes(mount, risers: false).Aggregate((x, y) => { x.Encapsulate(y); return x; }).size;
            Assert.AreEqual(78, size.y, 78 * .12f, "height from the catalog (plus the dampers)");
            Assert.AreEqual(101, size.x, 101 * .12f, "width from the catalog");
        }

        [Test]
        public void ATallGimbalOnASmallFrameCarriesTheDroneAndTheBenchSaysSo()
        {
            // The 5-inch frame has no landing gear (#101): a gimbal hung under it carries it; the ZD550's 260 mm
            // gear clears every catalog gimbal (BenchClearanceTests).
            Assert.IsTrue(bench.Install("frame", "tbs-source-one-v5"));
            var drone = bench.Mounts[0].mount.parent;
            float standing = drone.localPosition.y;
            Assert.IsTrue(bench.Install("gimbalCamera", "siyi-zr30"));
            Assert.AreEqual("gimbalCamera", bench.RestingSlot);
            Assert.Greater(bench.LiftMm, 0);
            Assert.AreEqual(standing + bench.LiftMm * .001f, drone.localPosition.y, 1e-5);
            float lowest = bench.Mounts.Where(m => m.mount.gameObject.activeInHierarchy)
                .SelectMany(m => m.mount.GetComponentsInChildren<Renderer>()).Min(r => r.bounds.min.y);
            Assert.AreEqual(bench.transform.position.y + HangarBenchBuilder.TableHeight, lowest, .004f, "it rests on the table");

            Assert.IsTrue(bench.Install("gimbalCamera", "siyi-a8-mini"));
            Assert.AreEqual("gimbalCamera", bench.RestingSlot, "even a small gimbal, under a frame without landing gear");
            Assert.IsTrue(bench.Remove("gimbalCamera"));
            Assert.IsNull(bench.RestingSlot);
            Assert.AreEqual(0, bench.LiftMm);
            Assert.AreEqual(standing, drone.localPosition.y, 1e-6);
        }

        [Test]
        public void EverySlotHasAMountAndOnlyTheStartFrameIsShown()
        {
            var slots = bench.Mounts.GroupBy(m => m.slot).ToDictionary(g => g.Key, g => g.Count());
            Assert.AreEqual(13, slots.Count);
            Assert.AreEqual(4, slots["motor"]);
            Assert.AreEqual(4, slots["propeller"]);
            Assert.AreEqual(5, slots["esc"], "four on the arms and one 4-in-1 board in the stack");
            Assert.AreEqual(1, bench.Mounts.Count(m => m.stack));
            foreach (var m in bench.Mounts)
            {
                Assert.Greater(m.visual.GetComponentsInChildren<Renderer>(true).Length, 0, m.slot);
                Assert.AreEqual(m.slot == "frame", m.visual.activeSelf, m.slot);
            }
            Assert.AreEqual(HangarBenchBuilder.StartFrameId, bench.Build["frame"]);
        }

        [Test]
        public void APresetCannotShowPropellersWithoutMotors()
        {
            var view = bench.GetComponentInChildren<DroneBuildView>();
            var preset = new Dictionary<string, string> { ["frame"] = bench.Build["frame"], ["propeller"] = "tmotor-p14x4-8-cf" };
            view.Show(preset);
            Assert.IsEmpty(bench.PartMounts("propeller"));
            preset["motor"] = "tmotor-mn3508-kv380";
            view.Show(preset);
            Assert.AreEqual(4, bench.PartMounts("propeller").Length);
        }

        [Test]
        public void AfterFlyNowTheUntouchedBenchIsStillThereToBuildOn()
        {
            try
            {
                Assert.IsTrue(bench.PrepareFlight(allowReadyDrone: true));
                Assert.AreEqual(ReadyDrone.Parts["motor"], LoadoutSession.Current.Build["motor"]);
                var back = BenchFixture.Create(created);
                Assert.IsTrue(back.Untouched);
                CollectionAssert.AreEquivalent(bench.Build.Slots, back.Build.Slots);
            }
            finally
            {
                LoadoutSession.Clear();
            }
        }

        [TestCase("powerBoard", "holybro-pm07", true)]
        [TestCase("frame", "holybro-x500-v2", false)]
        public void FlyNowPreservesEvenASingleChoice(string slot, string id, bool untouched)
        {
            try
            {
                Assert.IsTrue(bench.Untouched);
                Assert.IsTrue(bench.Install(slot, id));
                Assert.AreEqual(untouched, bench.Untouched);
                Assert.IsTrue(bench.PrepareFlight(allowReadyDrone: true));
                var back = BenchFixture.Create(created);
                Assert.AreEqual(id, back.Build[slot]);
                Assert.IsNull(back.Build["motor"], "the ready-made parts stay out of the learner's build");
                Assert.IsTrue(back.Remove("frame"));
                Assert.IsTrue(back.Untouched, "an empty bench");
            }
            finally
            {
                LoadoutSession.Clear();
            }
        }

        [Test]
        public void FlyNowKeepsTheLearnersPartsAndPatternSeparateFromTheReadyDrone()
        {
            try
            {
                Assert.IsTrue(bench.Install("frame", "holybro-x500-v2"));
                Assert.IsTrue(bench.Install("motor", "tmotor-air2216-ii-kv920"));
                Assert.IsTrue(bench.Install("propeller", "apc-10x4-5-mr"));
                bench.PropsOut = true;
                Assert.IsFalse(bench.PrepareFlight(allowReadyDrone: false));
                Assert.IsTrue(bench.PrepareFlight(allowReadyDrone: true));

                var back = BenchFixture.Create(created);
                Assert.IsFalse(LoadoutSession.Current.PropsOut);
                Assert.AreEqual(ReadyDrone.Parts["frame"], LoadoutSession.Current.Build["frame"]);
                CollectionAssert.AreEquivalent(bench.Build.Slots, back.Build.Slots);
                Assert.IsTrue(back.PropsOut);
                Assert.AreEqual(4, back.PartMounts("propeller").Length);
                Assert.IsTrue(back.PartMounts("propeller").All(m => m.localScale.x == -1));
                Assert.IsEmpty(back.Build.LastRemoved);
                Assert.IsTrue(back.Remove("motor"));
                Assert.IsFalse(back.PropsOut);
                Assert.IsEmpty(back.PartMounts("propeller"));
                Assert.IsTrue(back.Mounts.Where(m => m.slot == "propeller").All(m => back.MountScale(m.mount) == Vector3.one));
            }
            finally
            {
                LoadoutSession.Clear();
            }
        }

        [Test]
        public void RepeatingAChoiceDoesNothingAndASmallerFrameMovesTheEmptyMotorSeatsIn()
        {
            var motor = bench.Mounts.First(m => m.slot == "motor");
            float reach = new Vector2(motor.mount.localPosition.x, motor.mount.localPosition.z).magnitude;
            int changes = 0;
            bench.Changed += () => changes++;

            Assert.IsTrue(bench.Install("motor", "tmotor-mn3508-kv380"));
            Assert.IsFalse(BenchInput.Choose(bench, new PartDefinitionData
            {
                slot = "motor", choices = new[] { new PartChoice { id = "tmotor-mn3508-kv380" } }
            }, 0));
            Assert.IsTrue(bench.Mounts.Where(m => m.slot == "motor").All(m => m.visual.activeSelf));
            Assert.IsTrue(bench.Install("frame", "holybro-x500-v2"));
            Assert.IsFalse(bench.Untouched, "the learner's new frame should wait for them if they fly the ready-made drone");
            float smaller = new Vector2(motor.mount.localPosition.x, motor.mount.localPosition.z).magnitude;
            Assert.AreEqual(reach * 500f / 550f, smaller, 1e-3f);

            Assert.IsFalse(bench.Mounts.Where(m => m.slot == "motor").Any(m => m.visual.activeSelf));
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void TheCatalogCopyInAssetsMatchesTheSource()
        {
            Assert.AreEqual(File.ReadAllText(HangarBenchBuilder.CatalogSourcePath),
                File.ReadAllText(HangarBenchBuilder.CatalogAssetPath));
        }
    }
}
