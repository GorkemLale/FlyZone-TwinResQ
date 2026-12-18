using FlyZone.Hangar.Parts;
using FlyZone.UI.Hangar;
using NUnit.Framework;

namespace FlyZone.Tests.EditMode
{
    public class InfoCardViewModelTests
    {
        [TestCase("120", "g", "Mass: 120 g")]
        [TestCase("120", null, "Mass: 120")]
        [TestCase("TODO(human)", "g", "Mass: unknown")]
        public void SpecFormatsValueAndOptionalUnit(string value, string unit, string expected)
        {
            var spec = new PartSpec { label = "Mass", value = value, unit = unit };
            Assert.That(InfoCardViewModel.Spec(spec), Is.EqualTo(expected));
        }

        [TestCase(0, 0, "")]
        [TestCase(0.12, -4, "Mass +0.12 kg   ·   Thrust −4.0 N")]
        [TestCase(-0.1, 0, "Mass −0.10 kg")]
        [TestCase(0, 4, "Thrust +4.0 N")]
        [SetCulture("tr-TR")]
        public void EffectOmitsZerosAndUsesInvariantUnits(double kg, double newtons, string expected)
        {
            var choice = new PartChoice
            {
                massDeltaKg = new Measurement(kg),
                thrustDeltaN = new Measurement(newtons)
            };
            Assert.That(InfoCardViewModel.FlightEffect(choice), Is.EqualTo(expected));
        }

        [Test]
        public void UnknownMeasurementsRemainVisible()
        {
            var choice = new PartChoice { massDeltaKg = new Measurement(0) };
            Assert.That(InfoCardViewModel.FlightEffect(choice), Is.EqualTo("Thrust unknown"));
            choice.massDeltaKg = new Measurement(null);
            Assert.That(InfoCardViewModel.FlightEffect(choice), Is.EqualTo("Mass unknown   ·   Thrust unknown"));
        }
    
        [Test]
        public void HidesADeltaThatRoundsToZero()
        {
            var choice = new PartChoice { massDeltaKg = new Measurement(0.001), thrustDeltaN = new Measurement(0) };
            Assert.AreEqual("", InfoCardViewModel.FlightEffect(choice));
        }
}
}
