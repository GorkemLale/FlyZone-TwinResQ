using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core.Rules;
using NUnit.Framework;

namespace FlyZone.Tests.EditMode
{
    public class RulesEngineTests
    {
        private const string Parts = "data/parts";

        private static IEnumerable<string> Fixtures() =>
            Directory.GetFiles(Path.Combine(Parts, "fixtures", "rules"), "*.json");

        [TestCaseSource(nameof(Fixtures))]
        public void MatchesWebEngine(string file)
        {
            var catalog = Catalog.Parse(File.ReadAllText(Path.Combine(Parts, "catalog.json")));
            var fixture = JsonObject.Parse(File.ReadAllText(file));
            if (fixture.TryGetValue("unknownPowerPartId", out var id))
                catalog.Parts.Single(p => p.Id == (string)id).PowerW = null;

            var build = fixture.Object("build").ToDictionary(pair => pair.Key, pair => (string)pair.Value);
            var (findings, metrics) = RulesEngine.Evaluate(build, catalog);
            var expected = fixture.Object("expected");
            var rows = expected.Objects("findings").ToArray();
            Assert.AreEqual(rows.Length, findings.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                Assert.AreEqual(row.Text("ruleId"), findings[i].RuleId);
                Assert.AreEqual(row.Text("severity"), findings[i].Severity);
                Assert.AreEqual(row.Text("message"), findings[i].Message);
                Assert.AreEqual(row.Strings("slots"), findings[i].Slots);
                Assert.AreEqual(row.Strings("partIds"), findings[i].PartIds);
            }

            var numbers = expected.Object("metrics");
            void Check(string key, double? actual)
            {
                if (numbers[key] == null) Assert.IsNull(actual, key);
                else Assert.That(actual, Is.EqualTo(numbers[key]).Within(0.0005), key);
            }
            Check("allUpWeightG", metrics.AllUpWeightG);
            Check("totalMaxThrustG", metrics.TotalMaxThrustG);
            Check("thrustToWeight", metrics.ThrustToWeight);
            Check("hoverThrottle", metrics.HoverThrottle);
            Check("flightTimeMin", metrics.FlightTimeMin);
            Check("payloadPowerW", metrics.PayloadPowerW);
        }

        private static (Finding[] Findings, Metrics Metrics) Evaluate(params Part[] parts) =>
            RulesEngine.Evaluate(parts.ToDictionary(p => p.Slot, p => p.Id), new Catalog(parts));

        [TestCase(19, "error")]
        [TestCase(20, "warning")]
        [TestCase(24, null)]
        public void ChecksEscHeadroom(double amps, string severity)
        {
            var result = Evaluate(
                new Part { Slot = "motor", Id = "m", MaxCurrentA = 20 },
                new Part { Slot = "esc", Id = "e", ContinuousCurrentA = amps });
            Assert.AreEqual(severity, result.Findings.SingleOrDefault(f => f.RuleId == "esc-current")?.Severity);
        }

        // A maker's table: 1500 g is the highest thrust, 20 A the motor's own limit.
        private static Part Measured() => new Part
        {
            Slot = "motor", Id = "m", Name = "Motor", MaxCurrentA = 20, MaxThrustG = 1500,
            FullThrottle = new[] { Row(3, 12, 10, 900), Row(3, 13, 12, 1000), Row(4, 11, 13, 1200), Row(4, 12, 15, 1500) },
        };

        private static ThrottleRow Row(double cells, double inches, double amps, double grams) =>
            new ThrottleRow { Cells = cells, PropIn = inches, CurrentA = amps, ThrustG = grams };

        [TestCase(4, 12, 15, null)] // measured just so
        [TestCase(4, 10, 13, null)] // no more than the 11-inch propeller
        [TestCase(3, 12, 10, null)]
        [TestCase(3, 13, 12, null)]
        [TestCase(2, 12, 6.67, null)] // on fewer cells less, in proportion to the voltage
        [TestCase(4, 13, 20, 12)] // bigger than any the maker tested on 4S: the limit
        [TestCase(3, 14, 20, 13)]
        [TestCase(6, 12, 20, null)] // more cells than were measured: the limit
        public void AMotorDrawsWhatItsMakerMeasured(double cells, double inches, double amps, double? biggest)
        {
            var load = RulesEngine.MotorLoad(Measured(), null, new Part { Slot = "propeller", DiameterIn = inches }, new Part { Slot = "battery", Cells = cells });
            Assert.AreEqual(amps, load.Amps);
            Assert.AreEqual(biggest, load.BiggestTested?.PropIn);
        }

        [Test]
        public void WhatIsNotChosenYetCountsAsInTheRowOfTheHighestThrust()
        {
            Assert.AreEqual(15, RulesEngine.MotorLoad(Measured()).Amps);
            Assert.AreEqual(15, RulesEngine.MotorLoad(Measured(), new Part { Slot = "esc", MaxCells = 6 }).Amps);
            Assert.AreEqual(10, RulesEngine.MotorLoad(Measured(), new Part { Slot = "esc", MaxCells = 3 }).Amps, "the ESC takes no more than 3S");
            Assert.AreEqual(20, RulesEngine.MotorLoad(new Part { Slot = "motor", MaxCurrentA = 20, MaxThrustG = 1500 }).Amps, "nothing measured");
        }

        [TestCase(14, "error")]
        [TestCase(15, "warning")]
        [TestCase(18, null)]
        public void TheEscCarriesWhatTheMotorWasMeasuredToDraw(double amps, string severity)
        {
            var findings = Evaluate(Measured(), new Part { Slot = "esc", Id = "e", Name = "ESC", ContinuousCurrentA = amps }).Findings;
            Assert.AreEqual(severity, findings.SingleOrDefault(f => f.RuleId == "esc-current")?.Severity);
        }

        [Test]
        public void WarnsAboutAPropellerBiggerThanTheMakerTested()
        {
            Finding Warning(double inches) => Evaluate(Measured(), new Part { Slot = "propeller", Id = "p", Name = "Prop", DiameterIn = inches },
                new Part { Slot = "battery", Id = "b", Name = "Pack", Cells = 4 }).Findings.SingleOrDefault(f => f.RuleId == "motor-propeller");
            Assert.IsNull(Warning(12));
            var warning = Warning(14);
            Assert.AreEqual("warning", warning.Severity);
            Assert.AreEqual(new[] { "m", "p" }, warning.PartIds);
            Assert.AreEqual("The maker tested the Motor on 4 cells with propellers of up to 12 inches. The Prop is bigger, so the motor " +
                "draws more current and can overheat. Choose a smaller propeller.", warning.Message);
        }

        [TestCase(4, 8, 2, 3, "The Motor needs at least 4 cells, but the ESC takes at most 3. No battery suits both.")]
        [TestCase(2, 2, 3, 6, "The ESC needs at least 3 cells, but the Motor takes at most 2. No battery suits both.")]
        [TestCase(4, 8, 2, 4, null)]
        public void SaysAtOnceWhenNoBatterySuitsTheEscAndTheMotor(double motorMin, double motorMax, double escMin, double escMax, string message)
        {
            var finding = Evaluate(
                new Part { Slot = "motor", Id = "m", Name = "Motor", MinCells = motorMin, MaxCells = motorMax },
                new Part { Slot = "esc", Id = "e", Name = "ESC", MinCells = escMin, MaxCells = escMax }).Findings.SingleOrDefault(f => f.RuleId == "esc-cells-vs-motor");
            Assert.AreEqual(message, finding?.Message);
            if (message != null) Assert.AreEqual("error", finding.Severity);
        }

        // Four motors of 20 A. Full throttle lasts seconds, so what the board and its lead carry for up to a minute counts.
        [TestCase(60, 79, null, null, "power-board-current error")]
        [TestCase(60, 80, null, null, "power-board-current warning")]
        [TestCase(60, 96, null, null, "")]
        [TestCase(96, null, null, null, "")]
        [TestCase(79, null, null, null, "power-board-current error")]
        [TestCase(60, 96, 30, null, "power-board-lead warning")]
        [TestCase(60, 96, 30, 79, "power-board-lead warning")]
        [TestCase(60, 96, 30, 80, "")]
        public void ThePowerBoardCarriesFullThrottleForAShortTime(double steady, double? burst, double? lead, double? leadBurst, string expected)
        {
            var findings = Evaluate(
                new Part { Slot = "motor", Id = "m", Name = "Motor", MaxCurrentA = 20 },
                new Part
                {
                    Slot = "powerBoard", Id = "b", Name = "Board", ContinuousCurrentA = steady, BurstCurrentA = burst,
                    LeadCurrentA = lead, LeadBurstCurrentA = leadBurst,
                }).Findings;
            Assert.AreEqual(expected, string.Join(", ", findings.Where(f => f.RuleId is "power-board-current" or "power-board-lead")
                .Select(f => f.RuleId + " " + f.Severity)));
        }

        // A learner who picked single ESCs could not make most motors fly, although the makers sell them as sets.
        [TestCase("tmotor-air-40a", "tmotor-mn3508-kv380", true)]
        [TestCase("tmotor-air-40a", "tmotor-mn3508-kv700", true)]
        [TestCase("tmotor-air-40a", "tmotor-air2216-ii-kv920", true)]
        [TestCase("tmotor-air-40a", "tmotor-mn4014-kv400", true)]
        [TestCase("holybro-tekko32-f4-45a", "tmotor-mn3508-kv380", true)]
        [TestCase("holybro-tekko32-f4-45a", "tmotor-mn3508-kv700", true)]
        [TestCase("holybro-tekko32-f4-45a", "tmotor-air2216-ii-kv920", true)]
        [TestCase("holybro-tekko32-f4-45a", "tmotor-mn4014-kv400", true)]
        [TestCase("holybro-blheli-s-20a", "tmotor-mn3508-kv380", true)]
        [TestCase("holybro-blheli-s-20a", "tmotor-mn3508-kv700", true)]
        [TestCase("holybro-blheli-s-20a", "tmotor-air2216-ii-kv920", true)]
        [TestCase("holybro-blheli-s-20a", "tmotor-mn4014-kv400", true)] // on 4S: this ESC takes no more
        [TestCase("hobbywing-xrotor-15a", "tmotor-mn3508-kv380", true)]
        [TestCase("hobbywing-xrotor-15a", "tmotor-mn3508-kv700", true)]
        [TestCase("hobbywing-xrotor-15a", "tmotor-air2216-ii-kv920", false)] // 3S at most: too few cells for these two
        [TestCase("hobbywing-xrotor-15a", "tmotor-mn4014-kv400", false)]
        public void SingleEscsFlyTheMotorsTheyCanCarry(string esc, string motor, bool flies)
        {
            var catalog = Real;
            string[] Of(string slot) => catalog.Parts.Where(p => p.Slot == slot).Select(p => p.Id).ToArray();
            foreach (var controller in new[] { "holybro-pixhawk-6c", "holybro-pixhawk-6x" })
            {
                var builds = from frame in Of("frame") from propeller in Of("propeller") from battery in Of("battery") from board in Of("powerBoard")
                    select new Dictionary<string, string>
                    {
                        ["frame"] = frame, ["motor"] = motor, ["esc"] = esc, ["propeller"] = propeller, ["battery"] = battery,
                        ["flightController"] = controller, ["powerBoard"] = board,
                    };
                Assert.AreEqual(flies, builds.Any(b => RulesEngine.Evaluate(b, catalog).Findings.All(f => f.Severity != "error")), controller);
            }
        }

        [Test]
        public void ZeroMassAndCurrentAreHandledIndependently()
        {
            var result = Evaluate(
                new Part { Slot = "motor", Id = "m", MassG = 0, MaxThrustG = 100, HoverCurrentA = 0 },
                new Part { Slot = "battery", Id = "b", MassG = 0, CapacityMah = 1000 });
            Assert.AreEqual(0, result.Metrics.AllUpWeightG);
            Assert.IsNull(result.Metrics.ThrustToWeight);
            Assert.AreEqual(0, result.Metrics.HoverThrottle);
            Assert.IsNull(result.Metrics.FlightTimeMin);
            Assert.IsTrue(result.Findings.Any(f => f.RuleId == "hover-current"));
        }

        [Test]
        public void PayloadNeedsKnownPackVoltage()
        {
            var result = Evaluate(
                new Part { Slot = "motor", Id = "m", HoverCurrentA = 1 },
                new Part { Slot = "battery", Id = "b", CapacityMah = 1000, Cells = 4 },
                new Part { Slot = "gnss", Id = "g", PowerW = 1 });
            Assert.IsNull(result.Metrics.FlightTimeMin);
            Assert.IsTrue(result.Findings.Any(f => f.RuleId == "pack-voltage"));
        }

        [TestCase(1.005, "1.00")]
        [TestCase(1.125, "1.13")]
        public void FormatsThrustLikeJavaScript(double thrust, string expected)
        {
            var result = Evaluate(new Part { Slot = "motor", Id = "m", MassG = 1, MaxThrustG = thrust });
            StringAssert.Contains($"thrust is {expected} times", result.Findings.Single(f => f.RuleId == "thrust-to-weight").Message);
        }

        // ---- the connection solver (#199) ----

        private static Catalog Real => Catalog.Parse(File.ReadAllText(Path.Combine(Parts, "catalog.json")));

        private static IEnumerable<Dictionary<string, string>> Builds()
        {
            yield return new Dictionary<string, string>
            {
                ["frame"] = "readytosky-zd550", ["motor"] = "tmotor-mn3508-kv380", ["esc"] = "tmotor-air-40a",
                ["propeller"] = "apc-12x4-5-mr", ["battery"] = "tattu-10000mah-6s-25c", ["flightController"] = "holybro-pixhawk-6x",
                ["powerBoard"] = "holybro-pm07", ["receiver"] = "radiomaster-rp1-v2", ["companionComputer"] = "raspberry-pi-5",
                ["gnss"] = "holybro-m10-gps-v2", ["gimbalCamera"] = "siyi-a8-mini", ["lidar"] = "livox-mid-360",
            };
            yield return new Dictionary<string, string>
            {
                ["frame"] = "holybro-s500-v2", ["esc"] = "tmotor-air-40a", ["flightController"] = "ardupilot-apm-2-8",
                ["receiver"] = "radiomaster-rp1-v2", ["gnss"] = "holybro-m10-gps-v2", ["powerBoard"] = "matek-pdb-hex",
            };
        }

        [Test]
        public void ConnectionsIgnoreTheOrderOfTheParts()
        {
            var catalog = Real;
            foreach (var build in Builds())
            {
                var parts = build.Values.Select(id => catalog.Parts.FirstOrDefault(p => p.Id == id)).Where(p => p != null).ToList();
                Assert.AreEqual(build.Count, parts.Count, "every id of the test build is in the catalog");
                string Text(IEnumerable<Part> order) => string.Join("\n", Connections.Check(order.ToList()).Select(f => $"{f.Severity}:{f.RuleId}:{f.Message}"));
                var expected = Text(parts);
                for (int shift = 1; shift < parts.Count; shift++)
                    Assert.AreEqual(expected, Text(parts.Skip(shift).Concat(parts.Take(shift))), $"rotated by {shift}");
                Assert.AreEqual(expected, Text(Enumerable.Reverse(parts)), "reversed");
            }
        }

        [Test]
        public void TheComputerCableTakesAPortAtBothEnds()
        {
            var fc = new Part { Slot = "flightController", Id = "fc", Name = "FC", SerialPorts = 3, EthernetPorts = 1 };
            var lidar = new Part { Slot = "lidar", Id = "l", Name = "LiDAR", Links = new[] { "ethernet" }, Host = "companionComputer" };
            Part Computer(double serial) => new Part { Slot = "companionComputer", Id = "c", Name = "PC", EthernetPorts = 1, SerialPorts = serial };
            Assert.IsEmpty(Connections.Check(new List<Part> { fc, Computer(1), lidar }), "the cable moves to serial");
            Assert.AreEqual(new[] { "companion-link" }, Connections.Check(new List<Part> { fc, Computer(0), lidar }).Select(f => f.RuleId).ToArray());
        }

        // Second review of #199: a cable that cannot be laid at both ends takes no port at either end.
        [Test]
        public void ATwoEndedCableIsLaidWholeOrNotAtAll()
        {
            var fc = new Part { Slot = "flightController", Id = "fc", Name = "FC", SerialPorts = 1, EthernetPorts = 0 };
            var gnss = new Part { Slot = "gnss", Id = "g", Name = "GNSS" };
            var computer = new Part { Slot = "companionComputer", Id = "c", Name = "PC", EthernetPorts = 1, SerialPorts = 0 };
            var findings = Connections.Check(new List<Part> { fc, gnss, computer });
            Assert.AreEqual(new[] { "companion-link" }, findings.Select(f => f.RuleId).ToArray(), "the GNSS keeps the serial port");
        }

        [Test]
        public void OneFirmwareMustSuitEveryPart()
        {
            var fc = new Part
            {
                Slot = "flightController", Id = "fc", Name = "FC",
                FirmwareMax = new Dictionary<string, string> { ["PX4"] = "1.13", ["ArduPilot"] = "4.3" },
                Specs = new Dictionary<string, object> { ["firmware"] = new List<object> { "PX4", "ArduPilot" } },
            };
            var gnss = new Part { Slot = "gnss", Id = "g", Name = "GNSS", FirmwareMin = new Dictionary<string, string> { ["PX4"] = "1.14" } };
            Part Lidar(string min) => new Part { Slot = "lidar", Id = "l", Name = "LiDAR", FirmwareMin = new Dictionary<string, string> { ["ArduPilot"] = min } };
            string[] Firmware(params Part[] parts) => Evaluate(parts).Findings.Where(f => f.RuleId == "firmware-version").Select(f => f.Message).ToArray();
            Assert.IsEmpty(Firmware(fc, gnss), "ArduPilot carries the GNSS");
            Assert.IsEmpty(Firmware(fc, gnss, Lidar("4.3")));
            var both = Firmware(fc, gnss, Lidar("4.4"));
            Assert.AreEqual(1, both.Length, "each runs on one firmware, but not on the same one");
            StringAssert.Contains("all of these parts at once", both[0]);
        }

        [Test]
        public void AFrameWithABuiltInBoardFeedsSingleEscs()
        {
            var esc = new Part { Slot = "esc", Id = "e", Name = "ESC", Channels = 1 };
            Part Frame(object outputs) => new Part
            {
                Slot = "frame", Id = "f", Name = "Frame", EscOutputs = outputs as double?,
                Specs = outputs == null ? new Dictionary<string, object>() : new Dictionary<string, object> { ["escOutputs"] = outputs }
            };
            Assert.IsEmpty(Connections.Check(new List<Part> { Frame(4.0), esc }));
            Assert.AreEqual(new[] { "power-distribution" }, Connections.Check(new List<Part> { Frame(null), esc }).Select(f => f.RuleId).ToArray());
        }

        [Test]
        public void ACatalogKeyOfAnotherTypeDoesNotBreakParsing()
        {
            const string json = "{\"version\":1,\"parts\":[{\"id\":\"cam\",\"slot\":\"camera\",\"name\":\"Cam\",\"manufacturer\":\"X\",\"massG\":5," +
                                "\"source\":\"https://example.com\",\"specs\":{\"outputs\":\"CVBS\",\"serialPorts\":\"two\"}}],\"referenceBuilds\":[]}";
            var part = Catalog.Parse(json).Parts.Single();
            Assert.IsNull(part.Outputs);
            Assert.IsNull(part.SerialPorts);
        }

        [Test]
        public void PrintsALiHvPackVoltageLikeJavaScript()
        {
            var result = Evaluate(
                new Part { Slot = "battery", Id = "b", Name = "Pack", Cells = 7, Chemistry = "LiHV" },
                new Part { Slot = "gimbalCamera", Id = "g", Name = "Gimbal", Specs = new Dictionary<string, object> { ["inputVoltageV"] = "11-30" } });
            StringAssert.Contains("reaches 30.5 V", result.Findings.Single(f => f.RuleId == "supply-voltage").Message);
        }

        [Test]
        public void AKnownMaximumCountsWhenTheMinimumIsUnknown()
        {
            var result = Evaluate(
                new Part { Slot = "battery", Id = "b", Name = "Pack", Cells = 7 },
                new Part { Slot = "powerBoard", Id = "p", Name = "Board", MaxCells = 6 });
            Assert.AreEqual("error", result.Findings.Single(f => f.RuleId == "battery-cells-vs-powerBoard").Severity);
        }

        [TestCase("4.3", "4.3", 0)]
        [TestCase("3.2.1", "4.3", -1)]
        [TestCase("4.10", "4.9", 1)]
        public void ComparesFirmwareVersions(string a, string b, int expected) =>
            Assert.AreEqual(expected, RulesEngine.CompareVersions(a, b));

        [TestCase(0, "error")]
        [TestCase(150, "warning")]
        [TestCase(200, null)]
        public void ChecksThrustBoundaries(double thrust, string severity)
        {
            var result = Evaluate(new Part { Slot = "motor", Id = "m", MassG = 100, MaxThrustG = thrust });
            Assert.AreEqual(severity, result.Findings.SingleOrDefault(f => f.RuleId == "thrust-to-weight")?.Severity);
            if (thrust == 0) Assert.IsNull(result.Metrics.HoverThrottle);
        }
    }
}
