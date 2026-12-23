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
        [TestCase(0.12, -4, "Mass +120 g   ·   Thrust −4.0 N")]
        [TestCase(1.517, 0, "Mass +1.52 kg")]
        [TestCase(0.0015, 0, "Mass +2 g")]
        [TestCase(-0.1, 0, "Mass −100 g")]
        [TestCase(0, 4, "Thrust +4.0 N")]
        [SetCulture("tr-TR")]
        public void EffectOmitsZerosAndUsesInvariantUnits(double kg, double newtons, string expected)
        {
            Assert.That(InfoCardViewModel.FlightEffect((kg, newtons)), Is.EqualTo(expected));
        }

        [Test]
        public void UnknownMeasurementsRemainVisible()
        {
            Assert.That(InfoCardViewModel.FlightEffect((0, null)), Is.EqualTo("Thrust unknown"));
            Assert.That(InfoCardViewModel.FlightEffect((null, null)), Is.EqualTo("Mass unknown   ·   Thrust unknown"));
        }

        [Test]
        public void HidesADeltaThatRoundsToZero()
        {
            Assert.AreEqual("", InfoCardViewModel.FlightEffect((0.0004, 0)));
        }
    }
}
