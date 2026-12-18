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
