using System.Globalization;
using FlyZone.Hangar.Parts;

namespace FlyZone.UI.Hangar
{
    public static class InfoCardViewModel
    {
        public static string Spec(PartSpec spec)
        {
            if (string.IsNullOrEmpty(spec.value) || spec.value == "TODO(human)")
                return $"{spec.label}: unknown";
            return $"{spec.label}: {spec.value} {spec.unit}".TrimEnd();
        }

        // An empty string means the choice needs no flight-effect row.
        public static string FlightEffect(PartChoice choice)
        {
            var mass = Delta(choice.massDeltaKg, "Mass", "F2", "kg");
            var thrust = Delta(choice.thrustDeltaN, "Thrust", "F1", "N");
            if (mass.Length == 0) return thrust;
            if (thrust.Length == 0) return mass;
            return $"{mass}   ·   {thrust}";
        }

        static string Delta(Measurement delta, string label, string format, string unit)
        {
            if (!delta.known) return $"{label} unknown";
            // Hide a delta that would print as zero ("+0.00 kg" says nothing).
            if (System.Math.Abs(delta.value) < 0.5 * System.Math.Pow(10, -int.Parse(format.Substring(1)))) return "";
            var sign = delta.value > 0 ? "+" : "−";
            var number = System.Math.Abs(delta.value).ToString(format, CultureInfo.InvariantCulture);
            return $"{label} {sign}{number} {unit}";
        }
    }
}
