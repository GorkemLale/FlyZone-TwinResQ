using System.IO;
using System.Linq;
using FlyZone.Core.Rules;
using FlyZone.Hangar.Parts;
using NUnit.Framework;

namespace FlyZone.Tests.EditMode
{
    // Issue #74: the game shows playful, original part names; the catalog keeps the real ones.
    public sealed class GameNameTests
    {
        static string Json => File.ReadAllText("data/parts/catalog.json");

        [Test]
        public void ParsingKeepsRealNamesUnlessGameNamesAreAsked()
        {
            var real = Catalog.Parse(Json).Parts.Single(p => p.Id == "unitree-l2");
            var game = Catalog.Parse(Json, gameNames: true).Parts.Single(p => p.Id == "unitree-l2");

            Assert.That(real.Name, Is.EqualTo("4D LiDAR L2"));
            Assert.That(game.Name, Is.EqualTo("OmniLidar 4D"));
            Assert.That(game.RealName, Is.EqualTo("4D LiDAR L2"));
            Assert.That(game.GameBrand, Is.EqualTo("Omni"));
            Assert.That(game.Manufacturer, Is.EqualTo("Unitree"));
        }

        [Test]
        public void EveryPartHasAUniqueGameNameThatHidesTheRealBrandAndModel()
        {
            var parts = Catalog.Parse(Json).Parts;
            foreach (var p in parts)
            {
                Assert.That(p.GameName, Is.Not.Empty, p.Id);
                Assert.That(p.GameBrand, Is.Not.Empty, p.Id);
                Assert.That(p.GameName.ToLowerInvariant(), Does.Not.Contain(p.Manufacturer.ToLowerInvariant()), p.Id);
                Assert.That(p.GameName.ToLowerInvariant(), Does.Not.Contain(p.RealName.ToLowerInvariant()), p.Id);
            }
            Assert.That(parts.Select(p => p.GameName).Distinct().Count(), Is.EqualTo(parts.Count));
        }

        [Test]
        public void HangarCardsAndChoicesUseGameNames()
        {
            var cards = PartDefinitionMapper.Map(Catalog.Parse(Json, gameNames: true));
            var lidar = cards.Single(c => c.slot == "lidar");
            Assert.That(lidar.choices.Select(c => c.displayName),
                Is.EquivalentTo(new[] { "OmniLidar 4D", "LiVista Dome 360", "BeamWake PinPoint 12" }));
            var motor = cards.Single(c => c.slot == "motor");
            Assert.That(motor.displayName, Is.EqualTo("Torqon Cruiser 3508 KV380"));
        }

        [Test]
        public void RulesMessagesNameTheGamePartButFindTheSameProblems()
        {
            var real = Catalog.Parse(Json);
            var game = Catalog.Parse(Json, gameNames: true);
            var build = real.ReferenceBuilds["zd550-class-reference"]
                .Where(pair => !string.IsNullOrEmpty(pair.Value))
                .ToDictionary(pair => pair.Key, pair => pair.Value);
            // Heavy mission parts, so the motors get a thrust warning that names them.
            build["gimbalCamera"] = "siyi-zr30";
            build["lidar"] = "livox-mid-360";
            build["companionComputer"] = "modalai-voxl-2"; // its mass is known, so the thrust rule can run

            var realFindings = RulesEngine.Evaluate(build, real).Findings;
            var gameFindings = RulesEngine.Evaluate(build, game).Findings;

            Assert.That(gameFindings.Select(f => f.RuleId), Is.EqualTo(realFindings.Select(f => f.RuleId)));
            var thrust = gameFindings.Single(f => f.RuleId == "thrust-to-weight");
            Assert.That(thrust.Message, Does.Contain("Torqon Cruiser 3508 KV380").And.Not.Contain("MN3508"));
        }
    }
}
