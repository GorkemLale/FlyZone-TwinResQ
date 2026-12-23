using FlyZone.Core.Text;
using FlyZone.Missions;

namespace FlyZone.UI.Missions
{
    public enum RotorCorner
    {
        FrontRight,
        RearLeft,
        FrontLeft,
        RearRight,
    }

    /// <summary>One rotor in the pre-flight diagram: where it sits and which way it spins, seen from above.</summary>
    public readonly struct RotorSpin
    {
        public readonly RotorCorner Corner;
        public readonly bool Clockwise;

        public RotorSpin(RotorCorner corner, bool clockwise)
        {
            Corner = corner;
            Clockwise = clockwise;
        }
    }

    public enum PreflightStepState
    {
        Todo,
        Current,
        Done,
    }

    /// <summary>Pure text and data for the pre-flight check, so the wording and the diagram are covered by EditMode tests.</summary>
    public static class PreflightViewModel
    {
        /// <summary>A full lithium cell (LiPo or Li-ion) is charged to 4.2 V.</summary>
        public const float FullCellVolts = 4.2f;

        /// <summary>Quad X seen from above, front up. The flight model spins its rotors the same way (a test checks it).</summary>
        public static readonly RotorSpin[] Rotors =
        {
            new RotorSpin(RotorCorner.FrontRight, false),
            new RotorSpin(RotorCorner.RearLeft, false),
            new RotorSpin(RotorCorner.FrontLeft, true),
            new RotorSpin(RotorCorner.RearRight, true),
        };

        /// <summary>The rotors of a drone whose propellers went on "props out" (#193): every one turns the other way.</summary>
        public static RotorSpin[] RotorsFor(bool propsOut) =>
            propsOut ? System.Array.ConvertAll(Rotors, r => new RotorSpin(r.Corner, !r.Clockwise)) : Rotors;

        public static string Title => Loc.T("PRE-FLIGHT CHECK");
        public static string Front => Loc.T("FRONT");
        public static string Clockwise => Loc.T("clockwise");
        public static string Anticlockwise => Loc.T("anticlockwise");

        /// <summary>Shown on the Arm step when the arm switch refused (the throttle is not at zero).</summary>
        public static string ArmBlocked => Loc.T("Lower the throttle to 0 to arm (S, or left stick down).");

        public static string StepName(PreflightStep step)
        {
            switch (step)
            {
                case PreflightStep.Propellers: return Loc.T("Propellers");
                case PreflightStep.Battery: return Loc.T("Battery");
                case PreflightStep.Arm: return Loc.T("Arm");
                default: return "";
            }
        }

        public static PreflightStepState StepState(PreflightStep row, PreflightStep current) =>
            row < current ? PreflightStepState.Done : row == current ? PreflightStepState.Current : PreflightStepState.Todo;

        /// <summary>"✓ 1  Propellers" style label for the step strip at the top of the panel.</summary>
        public static string StepLabel(PreflightStep row, PreflightStep current)
        {
            string mark = StepState(row, current) == PreflightStepState.Done ? "✓" : ((int)row + 1).ToString();
            return $"{mark}  {StepName(row)}";
        }

        public static string Heading(PreflightStep step)
        {
            switch (step)
            {
                case PreflightStep.Propellers: return Loc.T("Which way does each propeller spin?");
                case PreflightStep.Battery: return Loc.T("Is the battery in and charged?");
                case PreflightStep.Arm: return Loc.T("Ready to arm");
                default: return "";
            }
        }

        /// <param name="cells">Battery cells in series from the bench build, or null when unknown.</param>
        /// <param name="capacityMah">Battery capacity from the bench build, or null when unknown.</param>
        /// <param name="propsOut">The propellers went on "props out": every motor turns the other way.</param>
        public static string Body(PreflightStep step, int? cells = null, float? capacityMah = null, bool propsOut = false)
        {
            switch (step)
            {
                case PreflightStep.Propellers when propsOut:
                    return Loc.T("Opposite corners spin the same way: front right and rear left clockwise, front left and rear right anticlockwise (props out). The two pairs cancel each other's twist, so the drone does not spin on the spot.");
                case PreflightStep.Propellers:
                    return Loc.T("Opposite corners spin the same way: front right and rear left anticlockwise, front left and rear right clockwise. The two pairs cancel each other's twist, so the drone does not spin on the spot.");
                case PreflightStep.Battery:
                    return Battery(cells, capacityMah);
                case PreflightStep.Arm:
                    return Loc.T("Everyone stands back and the throttle is at zero. Arming starts the motors, so keep your hands away from the propellers.");
                default:
                    return "";
            }
        }

        static string Battery(int? cells, float? capacityMah)
        {
            if (!(cells > 0)) return Loc.T("Plug the battery in, check that it is charged and strap it down tight.");
            string pack = capacityMah > 0
                ? Loc.F("Your drone has a {0}S battery of {1:0} mAh.", cells.Value, capacityMah.Value)
                : Loc.F("Your drone has a {0}S battery.", cells.Value);
            return pack + " " + Loc.F("A full cell holds {0:0.0} V, so the full pack shows {1:0.0} V. Plug it in and strap it down tight.",
                FullCellVolts, FullPackVolts(cells.Value));
        }

        public static float FullPackVolts(int cells) => cells * FullCellVolts;

        /// <summary>The label under the battery drawing, such as "6S · 25.2 V", or "" when the cells are unknown.</summary>
        public static string BatteryTag(int? cells) =>
            cells > 0 ? $"{cells.Value}S · {Loc.Number(FullPackVolts(cells.Value), "0.0")} V" : "";

        public static string Button(PreflightStep step)
        {
            switch (step)
            {
                case PreflightStep.Propellers: return Loc.T("The directions are right   (Enter)");
                case PreflightStep.Battery: return Loc.T("The battery is ready   (Enter)");
                case PreflightStep.Arm: return Loc.T("ARM   (Space or Enter)");
                default: return "";
            }
        }
    }
}
