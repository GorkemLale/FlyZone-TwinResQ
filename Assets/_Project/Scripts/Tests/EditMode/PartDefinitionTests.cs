using System.IO;
using System.Linq;
using FlyZone.Core.Rules;
using FlyZone.Hangar.Parts;
using FlyZone.UI.Hangar;
using NUnit.Framework;

namespace FlyZone.Tests.EditMode
{
    public class PartDefinitionTests
    {
        private Catalog catalog;
        private PartDefinitionData[] cards;

        [SetUp]
        public void SetUp()
        {
            catalog = Catalog.Parse(File.ReadAllText("data/parts/catalog.json"));
            cards = PartDefinitionMapper.Map(catalog);
        }

        private PartDefinitionData Card(string slot) => cards.Single(c => c.slot == slot);

        [Test]
        public void EverySlotHasOneCardWithAllItsChoices()
        {
            Assert.AreEqual(13, cards.Length);
            Assert.AreEqual(13, cards.Select(c => c.id).Distinct().Count());
            Assert.AreEqual(13, cards.Select(c => c.slot).Distinct().Count());
            foreach (var card in cards)
            {
                Assert.That(card.specs.Length, Is.InRange(3, 5), card.slot);
                var parts = catalog.Parts.Where(p => p.Slot == card.slot);
                CollectionAssert.AreEqual(parts.Select(p => p.Id), card.choices.Select(c => c.id));
                var expected = catalog.ReferenceBuilds["zd550-class-reference"][card.slot] ?? parts.First().Id;
                Assert.AreEqual(expected, card.id);
            }
        }

        [Test]
        public void TheCardDescribesThePartThatIsHeldUpElseTheOneOnTheDrone()
        {
            var card = Card("motor");
            string Kv(string held, string installed) =>
                InfoCardViewModel.Shown(card, held, installed).specs.Single(s => s.label == "Speed constant").value;
            Assert.AreEqual("380", Kv(null, null), "the reference part");
            Assert.AreEqual("700", Kv(null, "tmotor-mn3508-kv700"));
            Assert.AreEqual("400", Kv("tmotor-mn4014-kv400", "tmotor-mn3508-kv700"));
            foreach (var each in cards)
                foreach (var choice in each.choices)
                    CollectionAssert.AreEqual(each.specs.Select(s => s.label), choice.specs.Select(s => s.label), choice.id);
        }

        [Test]
        public void UsesReferencePropellerAndFirstCamera()
        {
            var prop = Card("propeller");
            Assert.AreEqual("tmotor-p14x4-8-cf", prop.id);
            var pitch = prop.specs.Single(s => s.label == "Pitch");
            Assert.AreEqual("4.8", pitch.value);
            Assert.AreEqual("in", pitch.unit);
            Assert.IsNull(prop.Socket);
            Assert.AreEqual("FpvCamera", Card("camera").Socket);
            Assert.AreEqual(41.8, Card("motor").dimensionsMm.width.Value);
        }

        [TestCase("battery")]
        [TestCase("propeller")]
        public void AlternativesChangeMass(string slot)
        {
            var card = Card(slot);
            Assert.AreEqual(0d, card.choices.Single(c => c.id == card.id).massDeltaKg.Value);
            Assert.GreaterOrEqual(card.choices.Count(c => c.massDeltaKg.Value.GetValueOrDefault() != 0), 2);
        }

        [Test]
        public void ConvertsPerItemDeltasAndPreservesUnknowns()
        {
            var motors = Card("motor").choices;
            var motor = motors.Single(c => c.id == "tmotor-mn3508-kv700");
            Assert.That(motor.massDeltaKg.Value, Is.EqualTo(.001).Within(1e-9));
            Assert.That(motor.thrustDeltaN.Value, Is.EqualTo((1360 - 1730) * .00980665).Within(1e-9));
            Assert.IsNull(motors.Single(c => c.id == "tmotor-velox-v2207-v3-kv1950").thrustDeltaN.Value);
            Assert.AreEqual(0, Card("propeller").choices.First().thrustDeltaN.Value);
            var computer = Card("companionComputer");
            Assert.IsNull(computer.dimensionsMm.length.Value);
            Assert.IsNull(computer.choices.First().massDeltaKg.Value);
            Assert.AreEqual("TODO(human)", computer.specs.Single(s => s.label == "Mass").value);
        }
    
        [Test]
        public void LearnerTextHasNoDeveloperNotesAndOnlyMotorsHaveThrustEffects()
        {
            foreach (var part in cards)
            {
                StringAssert.DoesNotContain("TODO", part.description, part.slot);
                if (part.slot == "motor") continue;
                foreach (var choice in part.choices)
                    Assert.IsTrue(choice.thrustDeltaN.known && choice.thrustDeltaN.value == 0, part.slot);
            }
        }
}
}
