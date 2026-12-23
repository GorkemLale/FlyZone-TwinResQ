using System;

namespace FlyZone.Hangar.Bench
{
    public enum MountStage { Bring, Turn, Choose, Fasten, Explain, Finished }

    /// <summary>
    /// Putting one slot's part on, place by place (four for motors): bring it, turn it the right way round or pick the
    /// right one, then fix every fastener while the learner holds the key. Plain C#; <see cref="Cameras.MountingWorkshop"/> shows it.
    /// </summary>
    public sealed class MountingJob
    {
        public const float BringSeconds = .7f, FastenSeconds = .55f, PressSeconds = .9f;
        /// <summary>Insulating tape: pulling the strip across the plate, then one cut with the scissors.</summary>
        public const float TapePullSeconds = 1.4f, CutSeconds = .5f, LaySeconds = 1.2f;

        readonly Func<int, bool> clockwise;
        readonly Func<int> misturn;
        float bring;

        public MountingStep Step { get; }
        public int Places { get; }
        public int Place { get; private set; }
        public MountStage Stage { get; private set; }
        /// <summary>The fastener being worked on, and how far in it is (0 to 1).</summary>
        public int Fastener { get; private set; }
        public float Progress { get; private set; }
        /// <summary>How far the part has come down to its place (0 to 1).</summary>
        public float Brought => Math.Min(1, bring / BringSeconds);
        /// <summary>Quarter turns away from pointing forward.</summary>
        public int QuarterTurns { get; private set; }
        /// <summary>True after the learner picked the wrong propeller, until the right one is picked.</summary>
        public bool WrongChoice { get; private set; }

        /// <summary>
        /// Whether every motor turns the other way from <c>clockwise</c> ("props out", #193). Null while the learner may
        /// still pick the first propeller either way: the motors are then set to turn its way, and the rest follow.
        /// </summary>
        public bool? Flipped { get; private set; }

        /// <summary>Raised when the stage, the place or the fastener changes.</summary>
        public event Action Changed;

        /// <param name="clockwise">Whether the motor at a place turns clockwise, seen from above.</param>
        /// <param name="misturn">How many quarter turns (1 to 3) a part with an arrow starts off.</param>
        /// <param name="freeFirst">The first propeller may go either way and sets the pattern for the others.</param>
        public MountingJob(MountingStep step, int places, Func<int, bool> clockwise = null, Func<int> misturn = null, bool freeFirst = false)
        {
            Flipped = freeFirst && step != null && step.Handed ? null : false;
            Step = step ?? throw new ArgumentNullException(nameof(step));
            Places = Math.Max(1, places);
            this.clockwise = clockwise ?? (_ => false);
            this.misturn = misturn ?? (() => 1);
            Enter(0);
        }

        /// <summary>How much of the whole job is done, for a progress bar.</summary>
        public float Done
        {
            get
            {
                if (Stage >= MountStage.Explain) return 1;
                float here = Stage == MountStage.Fasten ? (Fastener + Progress) / Step.Fasteners : 0;
                return (Place + here) / Places;
            }
        }

        void Enter(int place)
        {
            Place = place;
            Stage = MountStage.Bring;
            bring = Progress = Fastener = 0;
            WrongChoice = false;
            QuarterTurns = Step.Arrow ? Math.Max(1, Math.Min(3, misturn())) : 0;
        }

        void Go(MountStage stage)
        {
            Stage = stage;
            Changed?.Invoke();
        }

        /// <summary>Moves on by a time step. The fasteners only turn while the learner holds the key.</summary>
        public void Tick(float dt, bool hold)
        {
            if (Stage == MountStage.Bring)
            {
                bring += dt;
                if (bring >= BringSeconds) Go(Step.Arrow ? MountStage.Turn : Step.Handed ? MountStage.Choose : MountStage.Fasten);
            }
            else if (Stage == MountStage.Fasten && hold)
            {
                Progress += dt / (Step.Fixing == Fixing.Press ? PressSeconds
                    : Step.Fixing == Fixing.Tape ? (Fastener == 0 ? TapePullSeconds : Fastener == 1 ? CutSeconds : LaySeconds) : FastenSeconds);
                if (Progress < 1) return;
                Progress = 0;
                if (++Fastener < Step.Fasteners) Changed?.Invoke();
                else if (Place + 1 < Places)
                {
                    Enter(Place + 1);
                    Changed?.Invoke();
                }
                else
                {
                    Fastener = Step.Fasteners - 1;
                    Progress = 1;
                    Go(MountStage.Explain);
                }
            }
        }

        /// <summary>Turns a part with an arrow by a quarter. Pointing forward, it can be fixed.</summary>
        public bool Turn()
        {
            if (Stage != MountStage.Turn) return false;
            QuarterTurns = (QuarterTurns + 1) % 4;
            Go(QuarterTurns == 0 ? MountStage.Fasten : MountStage.Turn);
            return true;
        }

        /// <summary>
        /// Picks a propeller by its turning direction. False when it does not match the motor. The first pick of a free
        /// job is always right: it decides which way the motors turn.
        /// </summary>
        public bool Choose(bool turnsClockwise)
        {
            if (Stage != MountStage.Choose) return false;
            Flipped ??= turnsClockwise != clockwise(Place);
            WrongChoice = turnsClockwise != Clockwise;
            Go(WrongChoice ? MountStage.Choose : MountStage.Fasten);
            return !WrongChoice;
        }

        /// <summary>Which way the motor at the current place turns (as drawn until the first free pick decides).</summary>
        public bool Clockwise => clockwise(Place) ^ (Flipped ?? false);

        /// <summary>Leaves the explanation, or skips the rest of the work.</summary>
        public void Finish()
        {
            if (Stage != MountStage.Finished) Go(MountStage.Finished);
        }
    }
}
