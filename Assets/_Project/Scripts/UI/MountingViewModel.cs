using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;

namespace FlyZone.UI.Hangar
{
    /// <summary>Text for the mounting card, in the player's language.</summary>
    public static class MountingViewModel
    {
        /// <summary>"Motors 2/4", or just the part's name when there is one place.</summary>
        public static string Title(string slot, int place, int places) =>
            places > 1 ? Loc.F("{0}: {1} of {2}", Name(slot), place + 1, places) : Name(slot);

        // The bench panel's names count the pieces ("Motors ×4"); here the place does that.
        static string Name(string slot) => slot == "motor" ? Loc.T("Motors") : slot == "propeller" ? Loc.T("Propellers")
            : slot == AssemblyGuide.Damper ? Loc.T("Vibration damper")
            : slot == AssemblyGuide.Insulation ? Loc.T("Insulating tape") : BenchPanelViewModel.SlotLabel(slot);

        /// <summary>What to do now.</summary>
        /// <param name="propsOut">For propellers: the pattern the motors turn in, or null while the first one may go either way.</param>
        public static string Action(MountingStep step, MountStage stage, bool motorClockwise, bool wrong, bool? propsOut = false) => stage switch
        {
            MountStage.Turn => Loc.T("Turn it until its arrow points to the front, like the green arrow."),
            MountStage.Choose when propsOut == null => Loc.T("The first propeller can go either way: the motors are set to turn its way. Which one?"),
            MountStage.Choose when wrong => Loc.T("Not this one: turning this way it would push the air up. Try the other one.") + " " + Pattern(propsOut.Value),
            MountStage.Choose => Pattern(propsOut.Value) + " " + Loc.T(motorClockwise
                ? "This motor turns clockwise (see the arrow). Which propeller belongs here?"
                : "This motor turns counter-clockwise (see the arrow). Which propeller belongs here?"),
            MountStage.Explain => Loc.T("Done!"),
            MountStage.Fasten when step.Handed && propsOut is bool pattern => Pattern(pattern) + " " + Loc.T(step.Action),
            _ => Loc.T(step.Action),
        };

        /// <summary>The propeller pattern, and the rule every pattern keeps.</summary>
        public static string Pattern(bool propsOut) => Loc.T(propsOut
            ? "Props out: diagonal motors turn the same way, neighbours the other way."
            : "Props in: diagonal motors turn the same way, neighbours the other way.");

        /// <param name="fastener">For tape: 0 while it is pulled, 1 while it is cut.</param>
        public static string HoldButton(Fixing fixing, int fastener = 0) => Loc.T(fixing switch
        {
            Fixing.Tape => fastener == 0 ? "Hold to pull the tape   (Space)" : fastener == 1 ? "Hold to cut   (Space)" : "Hold to lay it on the plate   (Space)",
            Fixing.Press => "Hold to press   (Space)",
            Fixing.Plug => "Hold to plug in   (Space)",
            Fixing.Strap => "Hold to pull   (Space)",
            _ => "Hold to tighten   (Space)",
        });

        public static string TurnButton => Loc.T("Turn   (R)");
        public static string ClockwiseButton => Loc.T("Clockwise   (1)");
        public static string CounterButton => Loc.T("Counter-clockwise   (2)");
        public static string SkipButton => Loc.T("Skip   (Enter)");

        public static string ContinueButton(int waiting) =>
            waiting > 0 ? Loc.F("Continue: {0} more   (Enter)", waiting) : Loc.T("Finish   (Enter)");

        public static string HowTitle => Loc.T("HOW");
        public static string WhyTitle => Loc.T("WHY");
        public static string MistakeTitle => Loc.T("COMMON MISTAKE");

        /// <summary>On the bench panel: the part to fetch next, or null when nothing needed is missing.</summary>
        public static string NextPart(string slot) => slot == null ? null : Loc.F("Next part: {0}   (P)", Name(slot));
        public static string Rebuild => Loc.T("Practise putting it together   (M)");
    }
}
