using System.Globalization;
using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Parts;

namespace FlyZone.UI.Hangar
{
    /// <summary>Text for a part card, in the player's language (Loc).</summary>
    public static class InfoCardViewModel
    {
        public static string Spec(PartSpec spec)
        {
            var label = Loc.T(spec.label);
            if (string.IsNullOrEmpty(spec.value) || spec.value == "TODO(human)")
                return Loc.F("{0}: unknown", label);
            return $"{label}: " + Loc.Isolate($"{Value(spec.value)} {Unit(spec.unit)}".TrimEnd());
        }

        // Catalog values are product data (PX4, DShot600, u-blox M10): only plain numbers change form.
        static string Value(string value) =>
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                ? number.ToString("G", Loc.Culture)
                : value;

        static string Unit(string unit) => string.IsNullOrEmpty(unit) ? unit : Loc.T(unit);

        /// <summary>The part the card is about: the one held up, else the one on the drone, else the reference part.</summary>
        public static PartChoice Shown(PartDefinitionData data, string held, string installed)
        {
            PartChoice? shown = null;
            foreach (var choice in data.choices ?? System.Array.Empty<PartChoice>())
            {
                if (choice.id == held) return choice;
                if (choice.id == installed || (choice.id == data.id && shown == null)) shown = choice;
            }
            return shown ?? new PartChoice { id = data.id, displayName = data.displayName, specs = data.specs };
        }

        public static string Description(PartDefinitionData data) => Loc.T(data.description);

        public static string Title => Loc.T("PART DETAILS");

        public static string ChoicesTitle(bool bench) => Loc.T(bench ? "CHOOSE FOR YOUR DRONE" : "CHOICES");

        public static string Controls => Loc.T("Click a part or press its number: it flies to the bench and goes on at once.") + "\n" + Loc.Keys("1–9  Choose     Del  Remove\n← →  Browse     B  Bench     Esc  Back") + "     " + Loc.SwitchHint;

        public static string MountBlocker(DroneBuild build, string slot, string id = null) =>
            Loc.T(build.Blocker(slot, id));

        public static string RemoveLabel(string name) => Loc.F("Remove {0}", name);

        /// <summary>Button text: the digit key that picks it, the name, and whether it is on the bench.</summary>
        public static string ChoiceLabel(int index, string name, bool installed) =>
            (index < 9 ? $"{index + 1}   " : "") + name + (installed ? "   " + Loc.T("✓ on your drone") : "");

        /// <summary>Over the choices: what the numbers under them compare with.</summary>
        public static string EffectHint(string slot)
        {
            string text = Loc.T("Below each: how it changes your drone, all its pieces together.");
            // The catalog has one thrust per motor, so another propeller changes only the weight in the game.
            return slot == "propeller" ? text + "\n" + Loc.T("The thrust stays the same: its maker measured the motor with a propeller of their choice.") : text;
        }

        /// <summary>What a choice does to the drone (DroneBuild.Effect). Empty when it needs no row.</summary>
        public static string FlightEffect((double? massKg, double? thrustN) effect)
        {
            var mass = effect.massKg is double kg && System.Math.Abs(kg) < 1
                ? Delta(kg * 1000, "Mass", "F0", "g") : Delta(effect.massKg, "Mass", "F2", "kg");
            var thrust = Delta(effect.thrustN, "Thrust", "F1", "N");
            if (mass.Length == 0) return thrust;
            if (thrust.Length == 0) return mass;
            return $"{mass}   ·   {thrust}";
        }

        static string Delta(double? change, string label, string format, string unit)
        {
            if (!(change is double delta)) return Loc.F("{0} unknown", Loc.T(label));
            // Hide a delta that would print as zero ("+0 g" says nothing).
            if (System.Math.Abs(delta) < 0.5 * System.Math.Pow(10, -int.Parse(format.Substring(1)))) return "";
            var sign = delta > 0 ? "+" : "−";
            var number = Loc.Number(System.Math.Abs(delta), format);
            return $"{Loc.T(label)} " + Loc.Isolate($"{sign}{number} {Loc.T(unit)}");
        }
    }
}
