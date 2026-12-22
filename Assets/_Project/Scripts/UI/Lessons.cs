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
    /// The numbers in the examples are those of the catalog's parts (the 5200 mAh 35C battery, the KV380 and KV700 motors,
    /// the 40 A ESC, the 14x4.8 propeller, the TFmini-S, the Ratel 2); the rules use the same 20% ESC headroom, 80% usable
    /// capacity and thrust-to-weight limits.
    /// </summary>
    public static class Lessons
    {
        public static readonly Lesson[] All =
        {
            new Lesson
            {
                Id = "battery-c", Slot = "battery", Title = "C rating",
                Text = "The C rating says how much current a battery can give without a break. Most continuous current = capacity in Ah × C: a 5200 mAh (5.2 Ah) pack rated 35C gives up to 5.2 × 35 = 182 A. Many packs also state a higher burst rating, for a few seconds only. Asked for more, a pack heats up and swells.",
            },
            new Lesson
            {
                Id = "battery-cells", Slot = "battery", Title = "Cells and voltage",
                Text = "A LiPo cell is 3.7 V nominal and 4.2 V when full; in flight, land before it falls below about 3.5 V. Cells in series add up: a 6S pack is 6 × 3.7 = 22.2 V, and 6 × 4.2 = 25.2 V when full.",
            },
            new Lesson
            {
                Id = "battery-capacity", Slot = "battery", Title = "Capacity",
                Text = "mAh is how much charge the battery holds. At the same current draw, more capacity flies longer; but the pack is heavier, and the drone has to lift that weight too. Flight time ≈ the charge used ÷ the current: the bench uses 80% of the pack and keeps the rest in reserve.",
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
                Id = "motor-voltage", Slot = "motor", Title = "Voltage range",
                Text = "A motor's datasheet says which batteries it takes, in cells: the KV700 motor on the shelf takes 3S to 4S. On more cells it spins too fast, draws too much current and overheats; on fewer it is weak. The bench marks a battery outside the range as an error.",
            },
            new Lesson
            {
                Id = "motor-thrust", Slot = "motor", Title = "Thrust and weight",
                Text = "Thrust-to-weight = the motors' highest thrust added up ÷ the drone's weight. Aim for at least 2: the drone then hovers at about half throttle and has the rest to climb, turn and fight the wind. Below 1.5 the bench marks an error.",
            },
            new Lesson
            {
                Id = "esc-headroom", Slot = "esc", Title = "Headroom",
                Text = "An ESC must carry the motor's highest current with room to spare. The bench asks for 20% more: a 40 A ESC suits motors that draw up to about 33 A. The burst figure on its label (60 A) holds for a few seconds only; choose by the continuous one.",
            },
            new Lesson
            {
                Id = "esc-distribution", Slot = "esc", Title = "One ESC or four",
                Text = "A 4-in-1 ESC drives all four motors from one battery lead. Four single ESCs each need their own share of the battery: a power distribution board, or a power module with one built in, splits it among them.",
            },
            new Lesson
            {
                Id = "propeller-size", Slot = "propeller", Title = "Size and pitch",
                Text = "14x4.8 means 14 inches across, with a pitch of 4.8 inches: how far one turn would move it forward, like a screw in wood. More pitch flies faster but needs more power. A third number, as in 5x4x3, is how many blades it has.",
            },
            new Lesson
            {
                Id = "propeller-direction", Slot = "propeller", Title = "Spin direction",
                Text = "On a quad, motors diagonally across spin the same way: two clockwise, two counter-clockwise. Their twisting forces cancel, so the drone does not spin round; to turn, it speeds up one pair and slows the other. Each propeller must suit its motor's direction, or it pushes air up instead of down.",
            },
            new Lesson
            {
                Id = "frame-size", Slot = "frame", Title = "Size",
                Text = "A frame's size, such as 550 mm, is its wheelbase: the distance between two opposite motor shafts, measured across the frame. A bigger frame carries bigger propellers and more weight.",
            },
            new Lesson
            {
                Id = "frame-propeller", Slot = "frame", Title = "Largest propeller",
                Text = "Every frame has a largest propeller. Bigger ones would hit each other or the frame: the bench marks them as an error, and the drone does not fly until they are swapped.",
            },
            new Lesson
            {
                Id = "powerBoard-insulation", Slot = "powerBoard", Title = "Insulation",
                Text = "Carbon fibre conducts electricity. If two pads at different voltages both touch the plate, the carbon joins them: a short circuit that can burn the board or the battery. Insulating tape and nylon spacers keep the pads off it.",
            },
            new Lesson
            {
                Id = "flightController-role", Slot = "flightController", Title = "The drone's brain",
                Text = "The flight controller feels every tilt and turn with its gyroscope and accelerometer. Hundreds of times a second it tells each ESC how fast to spin its motor, to keep the drone level and to go where the pilot asks.",
            },
            new Lesson
            {
                Id = "gnss-compass", Slot = "gnss", Title = "GPS and compass",
                Text = "The GNSS module finds the drone's position from satellites, and it also holds a compass. Strong currents in the power wires make magnetic fields that turn a compass wrong, so the module sits up high, away from them, with a clear view of the sky.",
            },
            new Lesson
            {
                Id = "receiver-failsafe", Slot = "receiver", Title = "Failsafe",
                Text = "The receiver takes the pilot's commands from the transmitter. If the link is lost, the failsafe takes over: the flight controller lands or flies home, as it was set before the flight. Test it on the ground, with the propellers off.",
            },
            new Lesson
            {
                Id = "lidar-range", Slot = "lidar", Title = "Measuring with light",
                Text = "A LiDAR sends out laser pulses and times their echoes to measure distance. A single-beam one under the drone tells the flight controller the height above the ground: up to 12 m for the one on the shelf. A scanning one sees all round, to map a place and avoid obstacles.",
            },
            new Lesson
            {
                Id = "companionComputer-role", Slot = "companionComputer", Title = "Companion computer",
                Text = "The companion computer does the heavy work the flight controller has no time for: turning LiDAR points into a map, or finding people in the camera picture. It gives advice to the flight controller, which still flies the drone and keeps the failsafes.",
            },
            new Lesson
            {
                Id = "gimbalCamera-gimbal", Slot = "gimbalCamera", Title = "Gimbal",
                Text = "A gimbal holds the camera on small motors that turn against the drone's movement on 3 axes (tilt, roll and pan), so the picture stays steady while the drone tilts and shakes.",
            },
            new Lesson
            {
                Id = "camera-fpv", Slot = "camera", Title = "FPV camera",
                Text = "The FPV camera is the pilot's eyes: it sends its picture with very little delay and a wide view, such as 165°, so the pilot sees all round the drone. The gimbal camera is for sharp pictures of what the mission is looking for.",
            },
        };

        public static IEnumerable<Lesson> For(string slot) => All.Where(l => l.Slot == slot);

        public static Lesson Get(string id) => All.FirstOrDefault(l => l.Id == id);

        public static string Heading => Loc.T("LEARN");

        /// <summary>Where the garage teaches a lesson: the shelf whose card shows it.</summary>
        public static string Where(Lesson lesson) => Loc.F("In the garage: the {0} shelf, under Learn.", GarageSigns.Text(lesson.Slot));
    }
}
