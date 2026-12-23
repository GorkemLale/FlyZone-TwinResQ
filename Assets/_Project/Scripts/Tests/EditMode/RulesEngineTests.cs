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
