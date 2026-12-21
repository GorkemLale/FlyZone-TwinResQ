using System.Collections.Generic;
using System.Linq;
using FlyZone.Core.Text;
using FlyZone.UI.Hangar;

namespace FlyZone.UI.Learning
{
    /// <summary>One short lesson on a part's info card. The quiz asks only about what a lesson teaches (#201).</summary>
    public sealed class Lesson
    {
        public string Id, Slot, Title, Text;
    }

    /// <summary>
    /// What the garage teaches, shelf by shelf, under "Learn" on the part's info card. Plain C#, so it is unit-tested.
    /// The numbers in the examples are those of the catalog's parts (the 5200 mAh 35C battery, the KV380 motor, the 40 A ESC,
    /// the 14x4.8 propeller); the rules use the same 20% ESC headroom.
    /// </summary>
    public static class Lessons
    {
        public static readonly Lesson[] All =
        {
            new Lesson
            {
                Id = "battery-c", Slot = "battery", Title = "C rating",
                Text = "The C rating says how much current a battery can give. Most current = capacity in Ah × C: a 5200 mAh (5.2 Ah) pack rated 35C gives up to 5.2 × 35 = 182 A. Asked for more, it heats up and swells.",
            },
            new Lesson
            {
                Id = "battery-cells", Slot = "battery", Title = "Cells and voltage",
                Text = "A LiPo cell is 3.7 V nominal and 4.2 V when full; in flight, land before it falls below about 3.5 V. Cells in series add up: a 6S pack is 6 × 3.7 = 22.2 V, and 6 × 4.2 = 25.2 V when full.",
            },
            new Lesson
            {
                Id = "battery-capacity", Slot = "battery", Title = "Capacity",
                Text = "mAh is how much charge the battery holds. More capacity flies longer, but the pack is heavier, and the drone has to lift that weight too.",
            },
            new Lesson
            {
                Id = "battery-chemistry", Slot = "battery", Title = "LiPo or Li-ion",
                Text = "LiPo packs give large currents, for quick and agile flying. Li-ion packs store more energy for their weight but give less current: good for long, calm flights.",
            },
            new Lesson
            {
                Id = "motor-kv", Slot = "motor", Title = "KV",
                Text = "KV is how many turns a minute the motor makes for each volt, without a propeller. Speed ≈ KV × voltage: a KV380 motor on 22.2 V turns about 8,400 times a minute. Large propellers need low KV; small ones, high KV.",
            },
            new Lesson
            {
                Id = "esc-headroom", Slot = "esc", Title = "Headroom",
                Text = "An ESC must carry the motor's highest current with room to spare. The bench asks for 20% more: a 40 A ESC suits motors that draw up to about 33 A.",
            },
            new Lesson
            {
                Id = "propeller-size", Slot = "propeller", Title = "Size and pitch",
                Text = "14x4.8 means 14 inches across, with a pitch of 4.8 inches: how far one turn would move it forward, like a screw in wood. More pitch flies faster but needs more power.",
            },
            new Lesson
            {
                Id = "frame-propeller", Slot = "frame", Title = "Largest propeller",
                Text = "Every frame has a largest propeller. Bigger ones would hit each other or the frame, so the bench does not let them on.",
            },
            new Lesson
            {
                Id = "powerBoard-insulation", Slot = "powerBoard", Title = "Insulation",
                Text = "Carbon fibre conducts electricity. Insulating tape and nylon spacers keep the board's pads off the plate: a pad that touches the carbon shorts the battery.",
            },
        };

        public static IEnumerable<Lesson> For(string slot) => All.Where(l => l.Slot == slot);

        public static Lesson Get(string id) => All.FirstOrDefault(l => l.Id == id);

        public static string Heading => Loc.T("LEARN");

        /// <summary>Where the garage teaches a lesson: the shelf whose card shows it.</summary>
        public static string Where(Lesson lesson) => Loc.F("In the garage: the {0} shelf, under Learn.", GarageSigns.Text(lesson.Slot));
    }
}
