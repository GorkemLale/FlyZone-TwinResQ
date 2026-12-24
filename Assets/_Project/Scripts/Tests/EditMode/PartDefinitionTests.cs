using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Hangar.Bench;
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

        // The motor's current belongs to the thrust beside it, and the board shows what it carries for a short time.
        [Test]
        public void TheCardsShowTheCurrentsTheRulesCompare()
        {
            string Value(string slot, string id, string label) =>
                InfoCardViewModel.Shown(Card(slot), id, null).specs.Single(s => s.label == label).value;
            Assert.AreEqual("16.1", Value("motor", "tmotor-mn3508-kv700", "Peak current"));
            Assert.AreEqual("45", Value("motor", "tmotor-velox-v2207-v3-kv1950", "Peak current"), "nothing measured: its limit");
            Assert.AreEqual("90", Value("powerBoard", "holybro-pm07", "Continuous current"));
            Assert.AreEqual("140", Value("powerBoard", "holybro-pm07", "Burst current"));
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

        [Test]
        public void UnknownValuesStayUnknownOnTheCard()
        {
            var computer = Card("companionComputer");
            Assert.IsNull(computer.dimensionsMm.length.Value);
            Assert.AreEqual("TODO(human)", computer.specs.Single(s => s.label == "Mass").value);
        }

        // The QA plan's VR-02: the card compared one piece with a fixed reference part, not with the drone on the bench.
        [Test]
        public void AChoiceIsComparedWithTheDroneOnTheBench()
        {
            var build = new DroneBuild(catalog, new Dictionary<string, string> { ["frame"] = "readytosky-zd550" });
            const double g = DroneLoadout.Gravity;
            void Is((double? massKg, double? thrustN) effect, double? massKg, double? thrustN)
            {
                Assert.That(effect.massKg, massKg is double m ? NUnit.Framework.Is.EqualTo(m).Within(1e-6) : NUnit.Framework.Is.Null);
                Assert.That(effect.thrustN, thrustN is double t ? NUnit.Framework.Is.EqualTo(t).Within(1e-6) : NUnit.Framework.Is.Null);
            }

            Is(build.Effect("motor", "tmotor-mn3508-kv380"), 4 * .103, 4 * 1.730 * g); // nothing there yet: the whole set
            Assert.IsTrue(build.Install("motor", "tmotor-mn3508-kv380"));
            Is(build.Effect("motor", "tmotor-mn3508-kv380"), 0, 0);
            Is(build.Effect("motor", "tmotor-mn3508-kv700"), 4 * .001, 4 * (1.360 - 1.730) * g);
            Is(build.Effect("motor", "tmotor-velox-v2207-v3-kv1950"), 4 * (.0371 - .103), null); // no source for its thrust
            Is(build.Effect("propeller", "apc-12x4-5-mr"), 4 * .0221, 0);
            Is(build.Effect("esc", "speedybee-bls-50a-4in1"), .0138, 0); // one board for all four motors
            Is(build.Effect("esc", "tmotor-air-40a"), 4 * .026, 0);
            Is(build.Effect("companionComputer", "raspberry-pi-5"), null, 0);
        }

        [Test]
        public void LearnerTextHasNoDeveloperNotes()
        {
            foreach (var part in cards) StringAssert.DoesNotContain("TODO", part.description, part.slot);
        }
    }
}
