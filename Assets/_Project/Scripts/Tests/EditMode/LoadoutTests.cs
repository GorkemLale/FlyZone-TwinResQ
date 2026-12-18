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
        public void ABuildWithErrorsOrUnknownNumbersCannotFly()
        {
            var empty = new DroneBuild(catalog);
            Assert.AreEqual("Fix the errors first.", LoadoutFromBuild.Create(empty).reason);

            var build = Starter();
            build.Install("companionComputer", "raspberry-pi-5"); // mass is TODO(human) in the catalog
            var (loadout, reason) = LoadoutFromBuild.Create(build);
            Assert.IsNull(loadout);
            StringAssert.Contains("weight is unknown", reason);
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
