using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Drone;
using FlyZone.Hangar.Bench;
using FlyZone.UI.Hangar;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public sealed class LoadoutTests
    {
        Catalog catalog;

        [SetUp]
        public void SetUp() => catalog = Catalog.Parse(File.ReadAllText("data/parts/catalog.json"));

        [TearDown]
        public void TearDown() => LoadoutSession.Clear();

        DroneBuild Starter()
        {
            var build = new DroneBuild(catalog);
            foreach (var pair in catalog.ReferenceBuilds["starter-compatible"].Where(p => p.Value != null))
                build.Install(pair.Key, pair.Value);
            return build;
        }

        [Test]
        public void AFinishedBuildGivesMassThrustAndArmFromTheCatalog()
        {
            var build = Starter();
            var (loadout, reason) = LoadoutFromBuild.Create(build);
            Assert.IsNull(reason);
            Assert.AreEqual(build.Metrics.AllUpWeightG.Value / 1000, loadout.TotalMassKg, 1e-5);
            var motor = build.Part("motor");
            Assert.AreEqual(motor.MaxThrustG.Value / 1000 * 9.81, loadout.MotorMaxThrustN, 1e-4);
            Assert.AreEqual(.25f, loadout.ArmLengthM, 1e-6f, "X500 V2: 500 mm wheelbase");
            Assert.AreEqual(build.Metrics.HoverThrottle.Value, loadout.HoverThrottle, 1e-5, "flight hovers where the panel says");
            Assert.AreEqual(build["frame"], loadout.Build["frame"]);
        }

        [Test]
        public void ABuildWithErrorsCannotFlyButAnUnknownMassIsEstimated()
        {
            var empty = new DroneBuild(catalog);
            Assert.AreEqual("Fit the missing parts first.", LoadoutFromBuild.Create(empty).reason);

            var build = Starter();
            build.Install("companionComputer", "raspberry-pi-5"); // mass is TODO(human) in the catalog
            var (loadout, reason) = LoadoutFromBuild.Create(build);
            Assert.IsNull(reason);
            var estimate = LoadoutFromBuild.Estimates(build).Single();
            Assert.AreEqual(("raspberry-pi-5", false), (estimate.Part.Id, estimate.Thrust));
            Assert.Greater(estimate.Grams, 0);
            Assert.IsNull(build.Metrics.AllUpWeightG, "the rules engine still says it does not know");
            Assert.AreEqual(Starter().Metrics.AllUpWeightG.Value + estimate.Grams, loadout.TotalMassKg * 1000, 1e-2);

            Assert.AreEqual(("Ready to fly, with estimates", true), BenchPanelViewModel.Status(false, build.Metrics, estimated: true));
            StringAssert.Contains("Blueberry Pi 5 (weight ≈ 16 g)", BenchPanelViewModel.EstimateNote(new[] { new Estimate(Named("raspberry-pi-5"), false, 16) }));
            StringAssert.Contains("≈", BenchPanelViewModel.Numbers(build.Metrics, loadout).First());
            Assert.IsNull(BenchPanelViewModel.EstimateNote(LoadoutFromBuild.Estimates(Starter())));
            Assert.IsFalse(BenchPanelViewModel.Numbers(Starter().Metrics, LoadoutFromBuild.Create(Starter()).loadout).Any(n => n.Contains("≈")));
        }

        static Part Named(string id) =>
            Catalog.Parse(System.IO.File.ReadAllText("data/parts/catalog.json"), gameNames: true).Parts.Single(p => p.Id == id);

        // Issue #139: a learner who filled every slot without an error was locked out by a value no source gives.
        [Test]
        public void EveryBuildWithoutErrorsFliesUnlessItIsTooHeavy()
        {
            string[] Ids(string slot) => catalog.Parts.Where(p => p.Slot == slot).Select(p => p.Id).ToArray();
            int flown = 0, estimated = 0, tooHeavy = 0;
            foreach (var frame in Ids("frame"))
            foreach (var motor in Ids("motor"))
            foreach (var esc in Ids("esc"))
            foreach (var propeller in Ids("propeller"))
            foreach (var battery in Ids("battery"))
            foreach (var controller in Ids("flightController"))
            {
                var build = new DroneBuild(catalog);
                foreach (var (slot, id) in new[] { ("frame", frame), ("motor", motor), ("esc", esc), ("propeller", propeller), ("battery", battery), ("flightController", controller) })
                    build.Install(slot, id);
                if (build.HasErrors) continue;
                var (loadout, reason) = LoadoutFromBuild.Create(build);
                if (loadout == null)
                {
                    StringAssert.StartsWith("Too heavy", reason, string.Join(", ", build.Slots.Values));
                    tooHeavy++;
                    continue;
                }
                Assert.Less(loadout.HoverThrottle, .7f);
                flown++;
                if (LoadoutFromBuild.Estimates(build).Length > 0) estimated++;
            }
            Assert.Greater(flown, 20);
            Assert.Greater(estimated, 10);
            Assert.Greater(tooHeavy, 0, "an estimate must not let an overloaded drone fly");
        }

        [Test]
        public void AnUnknownThrustIsEstimatedFromTheMotorsMass()
        {
            var build = new DroneBuild(catalog);
            build.Install("frame", "readytosky-zd550");
            build.Install("motor", "tmotor-velox-v2207-v3-kv1950");
            var estimate = LoadoutFromBuild.Estimates(build).Single();
            Assert.IsTrue(estimate.Thrust);
            Assert.That(estimate.Grams, Is.InRange(400, 1500), "a small motor, so less than the big ones");
        }

        [Test]
        public void AHeavierBatteryRaisesFlightMassAndHoverThrottle()
        {
            // Every battery that flies on the reference build: heavier packs need more throttle to hover.
            var flights = catalog.Parts.Where(p => p.Slot == "battery").Select(battery =>
            {
                var build = new DroneBuild(catalog);
                foreach (var pair in catalog.ReferenceBuilds["zd550-class-reference"].Where(p => p.Value != null))
                    build.Install(pair.Key, pair.Value);
                build.Install("battery", battery.Id);
                return LoadoutFromBuild.Create(build).loadout;
            }).Where(l => l != null).OrderBy(l => l.TotalMassKg).ToArray();
            Assert.GreaterOrEqual(flights.Length, 2);
            for (int i = 1; i < flights.Length; i++)
                Assert.Greater(flights[i].HoverThrottle, flights[i - 1].HoverThrottle);
        }

        [Test]
        public void TheConfigCopyTakesTheLoadoutAndTheAssetStaysUnchanged()
        {
            var asset = ScriptableObject.CreateInstance<DroneConfig>();
            asset.ApplyDefaults();
            var before = (asset.TotalMass, asset.MotorMaxThrust, asset.ArmLength);
            var loadout = new DroneLoadout(1.5f, 8f, .25f, new Dictionary<string, string>());
            var copy = LoadoutApplier.Apply(asset, loadout);
            try
            {
                Assert.AreNotSame(asset, copy);
                Assert.AreEqual((1.5f, 8f, .25f), (copy.TotalMass, copy.MotorMaxThrust, copy.ArmLength));
                Assert.AreEqual(loadout.HoverThrottle, DroneConfigMath.HoverThrottle(copy.TotalMass, copy.MotorMaxThrust), 1e-6f);
                Assert.AreEqual(before, (asset.TotalMass, asset.MotorMaxThrust, asset.ArmLength), "base asset unchanged");
                Assert.AreSame(asset, LoadoutApplier.Apply(asset, null), "no loadout flies the base config");
            }
            finally
            {
                Object.DestroyImmediate(copy);
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void TheSessionHoldsTheLastLoadoutUntilCleared()
        {
            Assert.IsNull(LoadoutSession.Current);
            var loadout = new DroneLoadout(1, 5, .2f, null);
            LoadoutSession.Set(loadout);
            Assert.AreSame(loadout, LoadoutSession.Current);
            LoadoutSession.Clear();
            Assert.IsNull(LoadoutSession.Current);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new DroneLoadout(0, 5, .2f, null));
        }

        [Test]
        public void HintsTellWhatTheDroneWillFeelLike()
        {
            Assert.AreEqual(" Hover is near 64%.", FlightHelpText.HoverHint(.64f));
            Assert.AreEqual(" This drone is too heavy to lift off.", FlightHelpText.HoverHint(1.2f));
            Assert.AreEqual("", FlightHelpText.HoverHint(0));
            Assert.AreEqual("It will hover near 28% throttle.", BenchPanelViewModel.FlyHint(null, new Metrics { HoverThrottle = .28 }));
            Assert.AreEqual("Fix the errors first.", BenchPanelViewModel.FlyHint("Fix the errors first.", new Metrics()));
        }
    }
}
