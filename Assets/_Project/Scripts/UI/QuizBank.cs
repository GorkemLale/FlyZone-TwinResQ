using System;
using System.Collections.Generic;
using System.Linq;
using FlyZone.Core.Rules;
using FlyZone.Core.Text;

namespace FlyZone.UI.Learning
{
    /// <summary>One answer to pick: an English format and its numbers, translated when shown.</summary>
    public sealed class QuizOption
    {
        public string Text;
        public object[] Args = Array.Empty<object>();

        public QuizOption(string text, params object[] args) => (Text, Args) = (text, args);

        public string Shown => Loc.F(Text, Args);
    }

    /// <summary>One question of the quiz, about one lesson; with a part from the catalog to show beside it, or none.</summary>
    public sealed class QuizQuestion
    {
        public string Id, Lesson;
        /// <summary>The part that turns beside the question (its slot and catalog id), or null.</summary>
        public string Slot, PartId;
        public string Prompt;
        public object[] Args = Array.Empty<object>();
        public QuizOption[] Options;
        public int Answer;

        public bool Visual => PartId != null;
        public string Shown => Loc.F(Prompt, Args);
    }

    /// <summary>
    /// The quiz's questions (#201). Every number is worked out from the catalog, so the quiz and the garage agree; a
    /// question whose part or value is missing from the catalog is left out instead of guessed.
    /// </summary>
    public static class QuizBank
    {
        // The same numbers as the lessons and the rules: a LiPo cell's nominal and full voltage, and the ESC headroom.
        public const double LiPoNominalV = 3.7, LiPoFullV = 4.2, EscHeadroom = .2;

        public static QuizQuestion[] Build(Catalog catalog)
        {
            var list = new List<QuizQuestion>();
            Part Find(string id) => catalog.Parts.FirstOrDefault(p => p.Id == id);
            double? Spec(Part part, string key) => part != null && part.Specs.TryGetValue(key, out var v) && v is double d ? d : (double?)null;
            void Add(QuizQuestion q, bool known)
            {
                if (known) list.Add(q);
            }

            var pack = Find("tattu-5200mah-4s-35c");
            if (pack?.CapacityMah is double mah && Spec(pack, "cRating") is double c)
            {
                double ah = mah / 1000;
                Add(new QuizQuestion
                {
                    Id = "battery-c", Lesson = "battery-c", Slot = "battery", PartId = pack.Id,
                    Prompt = "This battery holds {0} mAh and is rated {1}. At most, how much current can it give without a break?",
                    Args = new object[] { mah, new Joined("{0}C", c) },
                    Options = new[] { Amps(c), Amps(ah), Amps(ah * c), Amps(mah / c) },
                    Answer = 2,
                }, true);
            }

            var big = Find("tattu-10000mah-6s-25c");
            if (big?.Cells is double cells && big.Chemistry == "LiPo")
                Add(new QuizQuestion
                {
                    Id = "battery-full", Lesson = "battery-cells", Slot = "battery", PartId = big.Id,
                    Prompt = "This LiPo battery has {0} cells in series. What is its voltage when it is fully charged?",
                    Args = new object[] { cells },
                    Options = new[] { Volts(cells * LiPoNominalV), Volts(cells * LiPoFullV), Volts(LiPoFullV), Volts(cells) },
                    Answer = 1,
                }, true);

            Add(new QuizQuestion
            {
                Id = "battery-cell", Lesson = "battery-cells", Slot = "battery",
                Prompt = "What is the nominal voltage of one LiPo cell?",
                Options = new[] { Volts(1.5), Volts(LiPoNominalV), Volts(LiPoFullV), Volts(12) },
                Answer = 1,
            }, true);

            if (big?.CapacityMah is double bigMah)
                Add(new QuizQuestion
                {
                    Id = "battery-capacity", Lesson = "battery-capacity", Slot = "battery", PartId = big.Id,
                    Prompt = "This battery's label says {0} mAh. What does that number tell you?",
                    Args = new object[] { bigMah },
                    Options = new[]
                    {
                        new QuizOption("Its voltage"), new QuizOption("How fast it can give current"), new QuizOption("How much it weighs"),
                        new QuizOption("How much charge it holds: at the same draw, more charge flies longer"),
                    },
                    Answer = 3,
                }, true);

            var liIon = Find("flywoo-explorer-4500mah-6s-liion");
            Add(new QuizQuestion
            {
                Id = "battery-chemistry", Lesson = "battery-chemistry", Slot = "battery", PartId = liIon?.Id,
                Prompt = "This pack is Li-ion. Compared with a LiPo of the same weight, it usually…",
                Options = new[]
                {
                    new QuizOption("gives more current, but stores less energy"), new QuizOption("stores more energy, but gives less current"),
                    new QuizOption("has a higher voltage per cell"), new QuizOption("needs no care when it is charged"),
                },
                Answer = 1,
            }, liIon?.Chemistry == "Li-ion");

            var motor = Find("tmotor-mn3508-kv380");
            if (Spec(motor, "kv") is double kv && motor.MaxCells >= 6)
            {
                double volts = 6 * LiPoNominalV, rpm = Math.Round(kv * volts / 100) * 100;
                Add(new QuizQuestion
                {
                    Id = "motor-kv", Lesson = "motor-kv", Slot = "motor", PartId = motor.Id,
                    Prompt = "This motor is a {0}. On a 6S LiPo ({1:0.0} V), about how fast does it turn without a propeller?",
                    Args = new object[] { new Joined("KV{0}", kv), volts },
                    Options = new[] { Rpm(kv), Rpm(kv * 6), Rpm(rpm), Rpm(rpm * 10) },
                    Answer = 2,
                }, true);
            }

            var esc = Find("tmotor-air-40a");
            if (esc?.ContinuousCurrentA is double rated)
                Add(new QuizQuestion
                {
                    Id = "esc-headroom", Lesson = "esc-headroom", Slot = "esc", PartId = esc.Id,
                    Prompt = "This ESC carries {0} A without a break. Keeping 20% to spare, at most how much current may its motor draw?",
                    Args = new object[] { rated },
                    Options = new[] { Amps(rated), Amps(Math.Floor(rated / (1 + EscHeadroom))), Amps(rated * (1 + EscHeadroom)), Amps(rated / 2) },
                    Answer = 1,
                }, true);

            var prop = Find("tmotor-p14x4-8-cf");
            if (prop?.DiameterIn is double inches && Spec(prop, "pitchIn") is double pitch)
                Add(new QuizQuestion
                {
                    Id = "propeller-pitch", Lesson = "propeller-size", Slot = "propeller", PartId = prop.Id,
                    Prompt = "This propeller is a {0}. What does the {1} mean?",
                    Args = new object[] { new Joined("{0}x{1}", inches, pitch), pitch },
                    Options = new[]
                    {
                        new QuizOption("Its diameter, in inches"), new QuizOption("How many blades it has"),
                        new QuizOption("How far one turn would move it forward, in inches"), new QuizOption("Its mass, in grams"),
                    },
                    Answer = 2,
                }, true);

            var frame = Find("holybro-x500-v2");
            var bigger = catalog.Parts.Where(p => p.Slot == "propeller" && p.DiameterIn > frame?.MaxPropIn).OrderBy(p => p.DiameterIn).FirstOrDefault();
            if (frame?.MaxPropIn is double most && bigger?.DiameterIn is double tooBig)
                Add(new QuizQuestion
                {
                    Id = "frame-propeller", Lesson = "frame-propeller", Slot = "frame", PartId = frame.Id,
                    Prompt = "This frame takes propellers up to {0} inches. Can it carry {1}-inch propellers?",
                    Args = new object[] { most, tooBig },
                    Options = new[]
                    {
                        new QuizOption("No: they would hit each other or the frame"), new QuizOption("Yes: bigger propellers always lift more"),
                        new QuizOption("Yes, with three-blade propellers"), new QuizOption("Only with a bigger battery"),
                    },
                    Answer = 0,
                }, true);

            var board = Find("holybro-pm07");
            Add(new QuizQuestion
            {
                Id = "powerBoard-insulation", Lesson = "powerBoard-insulation", Slot = "powerBoard", PartId = board?.Id,
                Prompt = "On a carbon frame, why does this board sit on insulating tape and nylon spacers?",
                Options = new[]
                {
                    new QuizOption("To keep it cool"), new QuizOption("To soak up vibration"), new QuizOption("To make the drone lighter"),
                    new QuizOption("Carbon conducts: pads that touch it can be joined, a short circuit"),
                },
                Answer = 3,
            }, board != null);

            return list.ToArray();
        }

        /// <summary>
        /// A name with numbers in it, such as 35C, KV380 or 14x4.8, formatted as one piece: in Arabic it stays together,
        /// left to right, instead of the letters moving round the number.
        /// </summary>
        sealed class Joined : IFormattable
        {
            readonly string format;
            readonly object[] parts;

            public Joined(string pattern, params object[] values) => (format, parts) = (pattern, values);

            public string ToString(string _, IFormatProvider provider) =>
                string.Format(provider ?? System.Globalization.CultureInfo.InvariantCulture, format, parts);

            public override string ToString() => ToString(null, System.Globalization.CultureInfo.InvariantCulture);
        }

        static QuizOption Amps(double value) => new QuizOption("{0:0.#} A", value);
        static QuizOption Volts(double value) => new QuizOption("{0:0.0} V", value);
        static QuizOption Rpm(double value) => new QuizOption("{0:#,0} rpm", value);
    }

    /// <summary>One go at the quiz: which question, what was picked, and the score.</summary>
    public sealed class QuizSession
    {
        readonly IReadOnlyList<QuizQuestion> questions;

        public QuizSession(IReadOnlyList<QuizQuestion> all) => questions = all;

        public int Count => questions.Count;
        public int Index { get; private set; }
        public int Score { get; private set; }
        /// <summary>The option picked for the current question, or null while it is open.</summary>
        public int? Picked { get; private set; }
        public bool Finished => Index >= Count;
        public QuizQuestion Current => Finished ? null : questions[Index];
        public bool Right => Picked.HasValue && Picked == Current?.Answer;

        /// <summary>Picks an answer; once per question. False if it cannot be picked.</summary>
        public bool Pick(int option)
        {
            if (Finished || Picked != null || option < 0 || option >= Current.Options.Length) return false;
            Picked = option;
            if (option == Current.Answer) Score++;
            return true;
        }

        /// <summary>On to the next question, once this one is answered.</summary>
        public bool Next()
        {
            if (Finished || Picked == null) return false;
            Index++;
            Picked = null;
            return true;
        }

        public void Restart() => (Index, Score, Picked) = (0, 0, null);
    }
}
