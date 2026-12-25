using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using FlyZone.Core.Assistant;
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
        // The same numbers as the lessons and the rules: a LiPo cell's nominal, full and landing voltage; the ESC headroom,
        // the share of the pack a flight may use and the least thrust-to-weight come from the rules engine itself.
        public const double LiPoNominalV = 3.7, LiPoFullV = 4.2, LiPoLandV = 3.5;
        public const double EscHeadroom = RulesEngine.EscMargin, UsableCapacity = RulesEngine.UsableCapacity;
        /// <summary>The drone's weight in the thrust question: a round number near the 550-class reference.</summary>
        public const double ThrustExampleG = 5000;
        /// <summary>How many questions one go at the quiz asks, drawn from the whole bank.</summary>
        public const int RoundSize = 10;

        /// <summary>
        /// The bank as the helper's server reads it (data/quiz/bank.json, #203): every question with its answers, the right
        /// one and its lesson, and every lesson of the part cards, in the game's three languages. The game asks about a
        /// question or a part by its id only, so no text of its own is sent; the helper answers in the game's own words.
        /// </summary>
        public static string Export(Catalog catalog)
        {
            var before = Loc.Current;
            try
            {
                var questions = Build(catalog).Select(q => Row(("id", AssistantRequest.Quote(q.Id)), ("lesson", AssistantRequest.Quote(q.Lesson)),
                    ("answer", q.Answer.ToString(CultureInfo.InvariantCulture)), InEachLanguage(() => Row(("question", Words(q.Shown)),
                        ("choices", "[" + string.Join(", ", q.Options.Select(o => Words(o.Shown))) + "]")))));
                var lessons = Lessons.All.Select(l => Row(("id", AssistantRequest.Quote(l.Id)), ("slot", AssistantRequest.Quote(l.Slot)),
                    InEachLanguage(() => Row(("title", Words(Loc.T(l.Title))), ("text", Words(Loc.T(l.Text)))))));
                string List(IEnumerable<string> rows) => "[\n    " + string.Join(",\n    ", rows) + "\n  ]";
                return "{\n  \"note\": \"Written by the game's EditMode test AssistantTests with UPDATE_ASSISTANT=1, from QuizBank.Build and Lessons.All: do not edit by hand.\",\n" +
                    "  \"questions\": " + List(questions.ToArray()) + ",\n  \"lessons\": " + List(lessons.ToArray()) + "\n}\n";
            }
            finally
            {
                Loc.Set(before);
            }
        }

        // The marks that keep a number in place inside Arabic are for the screen, not for the helper.
        internal static string Words(string text) => AssistantRequest.Quote(Regex.Replace(text, "[\u2066-\u2069]", ""));

        internal static string Row(params (string key, string value)[] fields) =>
            "{" + string.Join(", ", fields.Where(f => f.value != null).Select(f => AssistantRequest.Quote(f.key) + ": " + f.value)) + "}";

        internal static (string key, string value) InEachLanguage(Func<string> words)
        {
            var languages = ((Language[])Enum.GetValues(typeof(Language))).Select(language =>
            {
                Loc.Set(language);
                return (AssistantRequest.Code(language), words());
            });
            return ("text", Row(languages.ToArray()));
        }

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

            // Batteries: voltage in flight, nominal voltage, flight time.
            var small = Find("tattu-1300mah-3s-45c");
            Add(new QuizQuestion
            {
                Id = "battery-land", Lesson = "battery-cells", Slot = "battery", PartId = small?.Id,
                Prompt = "As a LiPo empties in flight, its voltage falls. Land before each cell falls below about…",
                Options = new[] { Volts(LiPoFullV), Volts(LiPoLandV), Volts(2.5), Volts(1.5) },
                Answer = 1,
            }, small?.Chemistry == "LiPo");

            if (pack?.Cells is double packCells && pack.Chemistry == "LiPo")
                Add(new QuizQuestion
                {
                    Id = "battery-nominal", Lesson = "battery-cells", Slot = "battery", PartId = pack.Id,
                    Prompt = "This LiPo battery has {0} cells in series. What is its nominal voltage?",
                    Args = new object[] { packCells },
                    Options = new[] { Volts(packCells * LiPoNominalV), Volts(packCells * LiPoFullV), Volts(LiPoNominalV), Volts(packCells * 1.5) },
                    Answer = 0,
                }, true);

            if (big?.CapacityMah is double timeMah && motor?.HoverCurrentA is double hover)
            {
                double ah = timeMah / 1000, draw = hover * 4, minutes = ah * UsableCapacity / draw * 60;
                Add(new QuizQuestion
                {
                    Id = "battery-flight-time", Lesson = "battery-capacity", Slot = "battery", PartId = big.Id,
                    Prompt = "In a hover, each of the four motors draws {0:0.0} A. Using 80% of this {1} mAh pack, about how long can the drone hover?",
                    Args = new object[] { hover, timeMah },
                    Options = new[] { Minutes(ah / draw * 60), Minutes(ah * UsableCapacity / hover * 60), Minutes(minutes), Minutes(minutes / 4) },
                    Answer = 2,
                }, true);
            }

            // Motors: the cells they take, thrust against weight, KV against propeller size.
            var hot = Find("tmotor-mn3508-kv700");
            if (hot?.MinCells is double least && hot.MaxCells is double mostCells && least > 1)
                Add(new QuizQuestion
                {
                    Id = "motor-cells", Lesson = "motor-voltage", Slot = "motor", PartId = hot.Id,
                    Prompt = "This motor takes {0} to {1} batteries. Which battery may it use?",
                    Args = new object[] { new Joined("{0}S", least), new Joined("{0}S", mostCells) },
                    Options = new[] { Pack(mostCells + 2), Pack(least - 1), Pack(mostCells), Pack(mostCells + 4) },
                    Answer = 2,
                }, true);

            var strong = Find("tmotor-mn4014-kv400");
            if (strong?.MaxThrustG is double thrust)
            {
                double ratio = thrust * 4 / ThrustExampleG;
                Add(new QuizQuestion
                {
                    Id = "motor-thrust", Lesson = "motor-thrust", Slot = "motor", PartId = strong.Id,
                    Prompt = "Each of the four motors gives at most {0:#,0} g of thrust, and the drone weighs {1:#,0} g. What is its thrust-to-weight ratio?",
                    Args = new object[] { thrust, ThrustExampleG },
                    Options = new[] { Times(thrust / ThrustExampleG), Times(ThrustExampleG / thrust), Times(ratio), Times(1 / ratio) },
                    Answer = 2,
                }, true);
            }

            var fast = catalog.Parts.Where(p => p.Slot == "motor" && Spec(p, "kv") != null).OrderByDescending(p => Spec(p, "kv")).FirstOrDefault();
            var props = catalog.Parts.Where(p => p.Slot == "propeller" && p.DiameterIn != null).OrderBy(p => p.DiameterIn).ToArray();
            if (Spec(fast, "kv") is double fastKv && props.Length > 1 && props[0].DiameterIn < props[props.Length - 1].DiameterIn)
                Add(new QuizQuestion
                {
                    Id = "motor-propeller", Lesson = "motor-kv", Slot = "motor", PartId = fast.Id,
                    Prompt = "This motor is a {0}, a high KV. Which propeller suits it?",
                    Args = new object[] { new Joined("KV{0}", fastKv) },
                    Options = new[]
                    {
                        new QuizOption("A large one, such as {0} inches", props[props.Length - 1].DiameterIn),
                        new QuizOption("A small one, such as {0} inches", props[0].DiameterIn),
                        new QuizOption("Any size: KV does not matter"), new QuizOption("The largest one the frame takes"),
                    },
                    Answer = 1,
                }, true);

            // ESCs: the burst figure, and how four single ESCs get their power.
            if (esc?.ContinuousCurrentA is double steady && Spec(esc, "burstCurrentA") is double burst)
                Add(new QuizQuestion
                {
                    Id = "esc-burst", Lesson = "esc-headroom", Slot = "esc", PartId = esc.Id,
                    Prompt = "This ESC's label says {0} A continuous and {1} A burst. What is the burst figure?",
                    Args = new object[] { steady, burst },
                    Options = new[]
                    {
                        new QuizOption("What it carries all through the flight"), new QuizOption("What the battery gives"),
                        new QuizOption("What it draws when the motor stands still"), new QuizOption("What it carries for a few seconds only"),
                    },
                    Answer = 3,
                }, true);

            bool distributes = catalog.Parts.Any(p => p.Slot == "powerBoard" && p.EscOutputs >= 4);
            Add(new QuizQuestion
            {
                Id = "esc-distribution", Lesson = "esc-distribution", Slot = "esc", PartId = esc?.Id,
                Prompt = "This ESC drives one motor. With four of them on the drone, what shares out the battery's current?",
                Options = new[]
                {
                    new QuizOption("The flight controller"), new QuizOption("A power distribution board"),
                    new QuizOption("The receiver"), new QuizOption("Nothing: each ESC needs a battery of its own"),
                },
                Answer = 1,
            }, esc?.Channels == 1 && distributes);

            // Propellers: spin direction, and a third number.
            var ten = Find("apc-10x4-5-mr");
            Add(new QuizQuestion
            {
                Id = "propeller-direction", Lesson = "propeller-direction", Slot = "propeller", PartId = ten?.Id,
                Prompt = "Why do two of a quad's propellers spin clockwise and two the other way?",
                Options = new[]
                {
                    new QuizOption("So their twisting forces cancel and the drone does not spin round"), new QuizOption("So the drone flies faster"),
                    new QuizOption("So the motors stay cooler"), new QuizOption("So any propeller fits any motor"),
                },
                Answer = 0,
            }, ten != null);

            var three = Find("hqprop-ethix-s5-5x4x3");
            if (three?.DiameterIn is double d3 && Spec(three, "pitchIn") is double p3 && Spec(three, "blades") is double blades)
                Add(new QuizQuestion
                {
                    Id = "propeller-blades", Lesson = "propeller-size", Slot = "propeller", PartId = three.Id,
                    Prompt = "This propeller is a {0}. What does the {1} at the end mean?",
                    Args = new object[] { new Joined("{0}x{1}x{2}", d3, p3, blades), blades },
                    Options = new[]
                    {
                        new QuizOption("Its diameter, in inches"), new QuizOption("Its pitch, in inches"),
                        new QuizOption("How many blades it has"), new QuizOption("Its mass, in grams"),
                    },
                    Answer = 2,
                }, true);

            // The frame's size.
            var zd = Find("readytosky-zd550");
            if (Spec(zd, "wheelbaseMm") is double wheelbase)
                Add(new QuizQuestion
                {
                    Id = "frame-wheelbase", Lesson = "frame-size", Slot = "frame", PartId = zd.Id,
                    Prompt = "This is a {0} mm frame. What do the {0} mm measure?",
                    Args = new object[] { wheelbase },
                    Options = new[]
                    {
                        new QuizOption("The length of one arm"), new QuizOption("The width of the centre plate"),
                        new QuizOption("The largest propeller it takes"), new QuizOption("The distance between two opposite motor shafts, across the frame"),
                    },
                    Answer = 3,
                }, true);

            // The mission and control parts: one question each.
            var fc = Find("holybro-pixhawk-6c");
            Add(new QuizQuestion
            {
                Id = "flightController-role", Lesson = "flightController-role", Slot = "flightController", PartId = fc?.Id,
                Prompt = "What does the flight controller do?",
                Options = new[]
                {
                    new QuizOption("It carries the battery's power to the motors"), new QuizOption("It records the video"),
                    new QuizOption("Hundreds of times a second, it sets each motor's speed to keep the drone level"),
                    new QuizOption("It finds the position from satellites"),
                },
                Answer = 2,
            }, fc != null);

            var gps = Find("holybro-m10-gps-v2");
            Add(new QuizQuestion
            {
                Id = "gnss-compass", Lesson = "gnss-compass", Slot = "gnss", PartId = gps?.Id,
                Prompt = "Why does this GPS module sit up high, away from the power wires?",
                Options = new[]
                {
                    new QuizOption("To keep it cool"), new QuizOption("So the propellers do not hit it"), new QuizOption("To balance the drone"),
                    new QuizOption("Its compass: strong currents make magnetic fields that turn it wrong"),
                },
                Answer = 3,
            }, gps != null);

            var rx = Find("radiomaster-rp1-v2");
            Add(new QuizQuestion
            {
                Id = "receiver-failsafe", Lesson = "receiver-failsafe", Slot = "receiver", PartId = rx?.Id,
                Prompt = "The drone loses its radio link to the pilot. What happens?",
                Options = new[]
                {
                    new QuizOption("It keeps flying the last command for as long as it can"), new QuizOption("The receiver steers it on its own"),
                    new QuizOption("What its failsafe was set to before the flight, such as landing or flying home"),
                    new QuizOption("Nothing: a drone cannot lose its link"),
                },
                Answer = 2,
            }, rx != null);

            var beam = Find("benewake-tfmini-s");
            if (Spec(beam, "rangeM") is double range)
                Add(new QuizQuestion
                {
                    Id = "lidar-height", Lesson = "lidar-range", Slot = "lidar", PartId = beam.Id,
                    Prompt = "This LiDAR sits under the drone and points down. What does it tell the flight controller?",
                    Options = new[]
                    {
                        new QuizOption("The battery's temperature"), new QuizOption("The height above the ground, up to {0} m", range),
                        new QuizOption("The position, from satellites"), new QuizOption("The wind speed"),
                    },
                    Answer = 1,
                }, true);

            var jetson = Find("nvidia-jetson-orin-nano-super");
            Add(new QuizQuestion
            {
                Id = "companionComputer-role", Lesson = "companionComputer-role", Slot = "companionComputer", PartId = jetson?.Id,
                Prompt = "This companion computer rides beside the flight controller. What is it for?",
                Options = new[]
                {
                    new QuizOption("Heavy work such as maps and finding people; it gives advice to the flight controller"),
                    new QuizOption("It flies the drone in place of the flight controller"), new QuizOption("It charges the battery"),
                    new QuizOption("It sends the pilot's commands"),
                },
                Answer = 0,
            }, jetson != null);

            var gimbal = Find("siyi-a8-mini");
            if (Spec(gimbal, "gimbalAxes") is double axes)
                Add(new QuizQuestion
                {
                    Id = "gimbalCamera-gimbal", Lesson = "gimbalCamera-gimbal", Slot = "gimbalCamera", PartId = gimbal.Id,
                    Prompt = "This camera hangs on a {0}-axis gimbal. What does the gimbal do?",
                    Args = new object[] { axes },
                    Options = new[]
                    {
                        new QuizOption("It zooms in"), new QuizOption("It keeps the picture steady while the drone tilts and shakes"),
                        new QuizOption("It cools the camera"), new QuizOption("It sends the video to the pilot"),
                    },
                    Answer = 1,
                }, true);

            var fpv = Find("caddx-ratel-2");
            if (Spec(fpv, "fovDeg") is double fov)
                Add(new QuizQuestion
                {
                    Id = "camera-fpv", Lesson = "camera-fpv", Slot = "camera", PartId = fpv.Id,
                    Prompt = "This is the pilot's FPV camera. Why does it see {0}° wide?",
                    Args = new object[] { fov },
                    Options = new[]
                    {
                        new QuizOption("So the pilot sees all round the drone while flying"), new QuizOption("For sharper pictures"),
                        new QuizOption("To zoom in on people"), new QuizOption("To use less power"),
                    },
                    Answer = 0,
                }, true);

            return list.ToArray();
        }

        /// <summary>
        /// One go at the quiz: <paramref name="count"/> questions from the whole bank, spread over the shelves (one from
        /// each shelf before a second from any). The same seed draws the same questions, so it is unit-tested.
        /// </summary>
        public static QuizQuestion[] Draw(IReadOnlyList<QuizQuestion> all, int count, int seed)
        {
            var random = new Random(seed);
            var shelves = all.GroupBy(q => q.Slot)
                .Select(g => new Queue<QuizQuestion>(g.OrderBy(_ => random.Next())))
                .OrderBy(_ => random.Next()).ToList();
            var drawn = new List<QuizQuestion>();
            while (drawn.Count < count && shelves.Any(s => s.Count > 0))
                foreach (var shelf in shelves.Where(s => s.Count > 0).ToArray())
                {
                    if (drawn.Count == count) break;
                    drawn.Add(shelf.Dequeue());
                }
            return drawn.ToArray();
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
        static QuizOption Minutes(double value) => new QuizOption("About {0:0} minutes", Math.Round(value));
        static QuizOption Times(double value) => new QuizOption("{0:0.0} times its weight", value);
        static QuizOption Pack(double cells) => new QuizOption("A {0} pack", new Joined("{0}S", cells));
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
