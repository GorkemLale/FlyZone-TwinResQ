using System;

namespace FlyZone.Missions
{
    public enum PreflightStep
    {
        Propellers,
        Battery,
        Arm,
        Done,
    }

    /// <summary>
    /// The pre-flight check before a mission (brief §2 step 3): look at the propeller directions, then the battery,
    /// then arm. Steps go strictly in order, and arming is allowed only once the checks before it are confirmed.
    /// Plain C#; the UI presenter drives it and holds the drone's arm switch while <see cref="ArmingAllowed"/> is false.
    /// </summary>
    public sealed class PreflightChecklist
    {
        public PreflightStep Step { get; private set; } = PreflightStep.Propellers;

        public bool Finished => Step == PreflightStep.Done;

        /// <summary>True from the Arm step on: the drone may arm.</summary>
        public bool ArmingAllowed => Step >= PreflightStep.Arm;

        /// <summary>The number of steps the learner sees (Done is not one of them).</summary>
        public const int StepCount = (int)PreflightStep.Done;

        public event Action<PreflightStep> StepChanged;

        /// <summary>Ticks off the current check (propellers or battery). False on the Arm step: arming finishes it.</summary>
        public bool Confirm()
        {
            if (Step >= PreflightStep.Arm) return false;
            Move(Step + 1);
            return true;
        }

        /// <summary>The drone armed. It finishes the checklist on the Arm step and is ignored before it.</summary>
        public bool Armed()
        {
            if (Step != PreflightStep.Arm) return false;
            Move(PreflightStep.Done);
            return true;
        }

        /// <summary>Back on the pad after a reset: the checks stay done, only arming is asked for again.</summary>
        public bool AskToArm()
        {
            if (!Finished) return false;
            Move(PreflightStep.Arm);
            return true;
        }

        /// <summary>Skips the checklist (the scripted mock drone flies the mission).</summary>
        public void Skip()
        {
            if (!Finished) Move(PreflightStep.Done);
        }

        void Move(PreflightStep step)
        {
            Step = step;
            StepChanged?.Invoke(step);
        }
    }
}
