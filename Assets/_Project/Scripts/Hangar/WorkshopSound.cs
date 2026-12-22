using FlyZone.Core;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Stands;
using UnityEngine;

namespace FlyZone.Hangar.Cameras
{
    /// <summary>
    /// Workshop assembly sounds routed through <see cref="SoundFxPlayer"/>: shelf pick, bench placement,
    /// part removal, ratchet/driver ticks, seated torque clicks, connector snaps, strap tightening and prop presses.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class WorkshopSound : MonoBehaviour
    {
        [SerializeField] MountingWorkshop workshop;
        [SerializeField] AssemblyBench bench;
        [SerializeField] HangarCameraController controller;
        [SerializeField] SoundFxPlayer player;

        public void Configure(MountingWorkshop mounting, AssemblyBench target, HangarCameraController cameras, SoundFxPlayer fx)
        {
            workshop = mounting;
            bench = target;
            controller = cameras;
            player = fx;
        }

        void OnEnable()
        {
            if (controller != null) controller.PartPicked += OnPartPicked;
            if (bench != null)
            {
                bench.Installed += OnInstalled;
                bench.Removed += OnRemoved;
            }
        }

        void OnDisable()
        {
            if (controller != null) controller.PartPicked -= OnPartPicked;
            if (bench != null)
            {
                bench.Installed -= OnInstalled;
                bench.Removed -= OnRemoved;
            }
        }

        public void PlayTick()
        {
            SoundFx? fx = TickSound(workshop != null ? workshop.Job : null);
            if (fx.HasValue) Play(fx.Value);
        }

        public void PlayClick() => Play(SeatSound(workshop != null ? workshop.Job : null));
        public void PlayThud() => Play(PlaceSound(workshop != null ? workshop.Job : null));
        public void PlayWrong() => Play(SoundFx.UiError);

        void OnPartPicked(ShelfPart part)
        {
            if (!part || part.Taken || (workshop && workshop.Active)) return;
            // A part that cannot go on now (propellers before motors, a 4-in-1 ESC beside a distribution board) says so.
            if (bench && !bench.Build.CanMount(part.Slot, part.Id))
            {
                PlayWrong();
                return;
            }
            Play(SoundFx.PartPick);
        }

        void OnInstalled(string _) => Play(SoundFx.PartPlace);
        void OnRemoved(string _) => Play(SoundFx.PartRemove);

        void Play(SoundFx fx)
        {
            SoundFxPlayer target = player != null ? player : GetComponent<SoundFxPlayer>();
            if (target == null) target = SoundFxPlayer.Current;
            if (target != null) target.Play(fx);
        }

        internal static SoundFx? TickSound(MountingJob job)
        {
            if (job == null) return SoundFx.FastenerTurn;
            // The tape crackles off its roll; the scissors make one snip, when they close. Never a screw sound.
            if (job.Step.Fixing == Fixing.Tape) return job.Stage == MountStage.Fasten && job.Fastener == 0 ? SoundFx.TapePull : (SoundFx?)null;
            if (job.Stage == MountStage.Fasten && job.Progress > 0f)
            {
                return job.Step.Fixing switch
                {
                    Fixing.Strap => SoundFx.StrapTighten,
                    Fixing.Plug => (SoundFx?)null,
                    _ => SoundFx.FastenerTurn,
                };
            }
            return SoundFx.FastenerTurn;
        }

        internal static SoundFx SeatSound(MountingJob job)
        {
            if (job == null) return SoundFx.FastenerSeat;
            return job.Step.Fixing switch
            {
                Fixing.Plug => SoundFx.ConnectorSnap,
                Fixing.Strap => SoundFx.StrapTighten,
                Fixing.Press => SoundFx.PropPress,
                // The strip is off the roll (one last pull), then cut with a snip, then pressed onto the plate.
                Fixing.Tape => job.Stage >= MountStage.Explain ? SoundFx.PropPress : job.Fastener >= 2 ? SoundFx.ScissorSnip : SoundFx.TapePull,
                _ => SoundFx.FastenerSeat,
            };
        }

        internal static SoundFx PlaceSound(MountingJob job)
        {
            if (job != null && (job.Step.Slot == "propeller" || job.Step.Fixing == Fixing.Press))
                return SoundFx.PropPress;
            if (job != null && job.Step.Fixing == Fixing.Tape) return SoundFx.TapePull;
            return SoundFx.PartPlace;
        }

        // Kept for MountingTests.TheSoundsAreShortAndDoNotClip.
        internal static float[] Tick() => SoundFxSynth.Synthesize(SoundFx.FastenerTurn);
        internal static float[] Click() => SoundFxSynth.Synthesize(SoundFx.FastenerSeat);
        internal static float[] Thud() => SoundFxSynth.Synthesize(SoundFx.PartPlace);
        internal static float[] Wrong() => SoundFxSynth.Synthesize(SoundFx.UiError);
    }
}
