using System;
using System.Collections.Generic;
using System.Linq;

namespace FlyZone.Hangar.Bench
{
    /// <summary>How a part is held: what the learner does to fix it.</summary>
    public enum Fixing { Screws, Nuts, Press, Plug, Strap, Tape }

    /// <summary>One part of the assembly lesson. Texts are English keys; the UI translates them.</summary>
    public sealed class MountingStep
    {
        public string Slot;
        public Fixing Fixing;
        public int Fasteners = 1;       // per place: four screws for each motor
        public bool Arrow;              // has a front: the learner turns it the right way round
        public bool Handed;             // comes in two turning directions: the learner picks the right one
        public bool FromBelow;          // the screws go in from underneath
        public string Action, How, Why, Mistake;
    }

    /// <summary>
    /// The order a drone is put together in, and what a learner should know about each part. Sources: PX4 "Mounting the
    /// flight controller" and "Mounting a compass" (docs.px4.io/main/en/assembly), ArduPilot "Connect ESCs and Motors"
    /// (ardupilot.org/copter), Oscar Liang "How to build an FPV drone" (oscarliang.com). How long a screw takes, and how many
    /// there are, is simplified.
    /// </summary>
    public static class AssemblyGuide
    {
        public static readonly string[] Order =
        {
            "frame", "motor", "esc", "powerBoard", "flightController", "receiver", "camera", "gnss", "companionComputer", "lidar",
            "gimbalCamera", "propeller", "battery",
        };

        /// <summary>Frames with the Source One centre stack. The model builder uses the same list for its seats.</summary>
        public static IReadOnlyCollection<string> SourceOneFrames { get; } = new[] { "tbs-source-one-v5" };

        /// <summary>The parts every drone needs; the others depend on its mission.</summary>
        static readonly HashSet<string> Needed = new HashSet<string>
            { "frame", "motor", "esc", "flightController", "receiver", "camera", "propeller", "battery" };

        internal static bool IsNeeded(string slot) => Needed.Contains(slot);

        public static IEnumerable<string> InOrder(IEnumerable<string> slots) => slots.OrderBy(s => Array.IndexOf(Order, s));

        /// <summary>
        /// Not a slot of the catalog: the vibration damper a cased flight controller sits on (#194). It comes with the
        /// controller, goes on just before it and is not chosen on its own.
        /// </summary>
        public const string Damper = "damper";

        /// <summary>
        /// Not a slot either: the insulating tape under the power board (#199). Carbon fibre conducts, so it goes on the
        /// plate just before the board. Three holds: pull a strip off its roll beside the drone, cut it, lay it on the plate.
        /// </summary>
        public const string Insulation = "insulation";

        /// <summary>
        /// The damper's mass in grams. TODO(human): no maker's figure for the generic plate the bench shows; null leaves it
        /// out of the drone's weight, as any other unknown value.
        /// </summary>
        public static readonly double? DamperMassG = null;

        /// <summary>The next part a drone still needs, in building order; null when it has them all.</summary>
        /// <param name="powerBoard">This drone also needs a power board (DroneBuild.NeedsPowerBoard).</param>
        public static string Next(Func<string, bool> has, bool powerBoard = false) =>
            Order.FirstOrDefault(s => (IsNeeded(s) || powerBoard && s == "powerBoard") && !has(s));

        /// <summary>What to do for a slot, or null for the frame, which everything else goes onto.</summary>
        /// <param name="stack">The part is a board on the stack's bolts (a 4-in-1 ESC, a small flight controller).</param>
        /// <param name="bellScrews">A propeller goes on a motor whose bell takes screws (MN), not a nut.</param>
        public static MountingStep Step(string slot, bool stack, bool bellScrews = false)
        {
            switch (slot)
            {
                case "propeller" when bellScrews:
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Screws, Fasteners = 4, Handed = true,
                        Action = "Tighten the four screws into the motor's bell.",
                        How = "Motors next to each other turn opposite ways, and each propeller must match its motor.",
                        Why = "That way the turning forces cancel out and the drone does not spin around itself.",
                        Mistake = "Testing motors with the propellers on. They go on after the motors were tested.",
                    };
                case "motor":
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Screws, Fasteners = 4, FromBelow = true,
                        Action = "Tighten the four screws from below, through the arm.",
                        How = "Put all the screws in loosely first, then tighten them. A small drop of threadlocker keeps them from coming loose.",
                        Why = "A loose motor shakes the whole drone.",
                        Mistake = "Screws that are too long touch the motor's windings.",
                    };
                case "esc" when stack:
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Nuts, Fasteners = 4,
                        Action = "Fix the board on its four bolts.",
                        How = "This board drives all four motors. It goes in before the top plate closes the frame.",
                        Why = "It sits in the middle, so the wires to the four motors are equally short.",
                        Mistake = "Mixing up plus and minus. Red is plus, black is minus.",
                    };
                case "esc":
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Plug, Fasteners = 3, FromBelow = true,
                        Action = "Plug in the motor's three wires.",
                        How = "Each motor has its own ESC under the arm. Three wires lead to the motor, two to the battery.",
                        Why = "If a motor turns the wrong way, swap any two of its three wires.",
                        Mistake = "Mixing up plus and minus. Red is plus, black is minus.",
                    };
                case "powerBoard" when !stack:
                    // A power module without holes or ESC pads, such as the PM02: it goes with a 4-in-1 ESC (the bench never fits a
                    // distribution board beside one), on a pad of insulating tape, between the battery and the ESC.
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Press,
                        Action = "Press the power module down on its pad of insulating tape.",
                        How = "It has no holes: tape holds it. The battery plugs into it, and its own lead goes on to the 4-in-1 ESC, which shares the current out to the motors.",
                        Why = "The flight controller needs steady power and the battery readings: the module measures the voltage and the current on the way through.",
                        Mistake = "The module straight on the carbon: solder joints that touch it can be joined through it, a short circuit. Red is plus, black is minus.",
                    };
                case "powerBoard":
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Screws, Fasteners = 4,
                        Action = "Tape the plate, then screw the power board onto four nylon spacers.",
                        How = "Carbon fibre conducts electricity, so insulating tape covers the plate and nylon spacers hold the board off it. The battery lead plugs in here; each single ESC's power wires are soldered to a pair of its pads.",
                        Why = "The battery's current has to be shared out to four ESCs, and the flight controller needs steady power and the battery readings.",
                        Mistake = "The board straight on the carbon: pads and solder joints that touch it can be joined through it, a short circuit. Red is plus, black is minus.",
                    };
                case Damper:
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Screws, Fasteners = 4,
                        Action = "Screw the vibration damper to the frame: four screws, crosswise.",
                        How = "Its rubber balls hold the upper plate. The flight controller will stick to the foam tape on it.",
                        Why = "The motors shake the frame. Through the rubber, little of it reaches the flight controller's sensors.",
                        Mistake = "Tight cables between the frame and the flight controller: the shaking goes round the rubber through them.",
                    };
                case Insulation:
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Tape, Fasteners = 3,
                        Action = "Beside the drone, pull off a strip as long as the board, cut it with the scissors, then lay it on the plate.",
                        How = "The strip goes where the power board will sit, a little wider than the board. Smooth it down, so no air stays under it.",
                        Why = "Carbon fibre conducts electricity. The tape keeps the board's pads and solder off the bare plate.",
                        Mistake = "A strip narrower than the board: one edge of it can still touch the carbon.",
                    };
                case "flightController":
                    return new MountingStep
                    {
                        Slot = slot, Fixing = stack ? Fixing.Nuts : Fixing.Press, Fasteners = stack ? 4 : 1, Arrow = true,
                        Action = stack ? "Fix the board on its four bolts." : "Peel the liner off the double-sided tape and press it onto the damper.",
                        How = "Its arrow points to the front, and it sits close to the middle of the drone.",
                        Why = "It feels how the drone tilts. Turned the wrong way round, it would push the wrong motors.",
                        Mistake = "Fixing it without foam or rubber: then it feels every vibration of the motors.",
                    };
                case "receiver":
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Press,
                        Action = "Press it onto its sticky pad.",
                        How = "The receiver and its antenna are held firmly inside the frame.",
                        Why = "It picks up what your hands do on the sticks.",
                        Mistake = "Leaving the antenna loose: a propeller can catch it.",
                    };
                case "camera":
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Screws, Fasteners = 2,
                        Action = "Tighten the screws on both sides.",
                        How = "One screw on each side holds the camera and lets you tilt it.",
                        Why = "A fast drone leans forward, so its camera looks up a little.",
                        Mistake = "Tilting it too much for slow flight: then you only see the sky.",
                    };
                case "gnss":
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Press, Arrow = true,
                        Action = "Press it into its holder.",
                        How = "Its arrow points to the front, like the flight controller's.",
                        Why = "There is a compass inside. Motors and power wires disturb it, so it stands away from them.",
                        Mistake = "Putting it next to the battery's thick wires.",
                    };
                case "companionComputer":
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Screws, Fasteners = 4, FromBelow = true,
                        Action = "Tighten the four screws.",
                        How = "It hangs close to the middle and has its own power supply.",
                        Why = "It looks at the camera's pictures. The flight controller alone keeps the drone in the air.",
                        Mistake = "Covering it up: a computer that works hard gets hot and needs air.",
                    };
                case "lidar":
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Press,
                        Action = "Press it into its holder.",
                        How = "It needs a free view, so it stands above the other parts.",
                        Why = "It measures distances with laser light.",
                        Mistake = "Putting something in front of it: then it measures that instead.",
                    };
                case "gimbalCamera":
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Press, FromBelow = true,
                        Action = "Push it into its holder until it clicks.",
                        How = "It hangs at the front, under the frame, where nothing blocks its view.",
                        Why = "Its small motors turn against the drone's movement, so the picture stays level.",
                        Mistake = "Choosing one so big that it touches the ground on landing.",
                    };
                case "propeller":
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Nuts, Handed = true,
                        Action = "Tighten the nut.",
                        How = "Motors next to each other turn opposite ways, and each propeller must match its motor.",
                        Why = "That way the turning forces cancel out and the drone does not spin around itself.",
                        Mistake = "Testing motors with the propellers on. They go on after the motors were tested.",
                    };
                case "battery":
                    return new MountingStep
                    {
                        Slot = slot, Fixing = Fixing.Strap, Fasteners = 2,
                        Action = "Pull the straps tight.",
                        How = "The battery is heavy, so its weight belongs in the middle of the drone.",
                        Why = "If one side is heavier, its motors must work harder all the time.",
                        Mistake = "Plugging it in too early. That comes last, in the pre-flight check.",
                    };
                default: return null;
            }
        }
    }
}
