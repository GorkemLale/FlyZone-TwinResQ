using System;
using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlyZone.Hangar.Bench
{
    /// <summary>
    /// The assembly bench: holds the learner's <see cref="DroneBuild"/> and shows the installed parts on the
    /// bench drone. UI and input call <see cref="Install"/> and <see cref="Remove"/>, then listen to Changed.
    /// </summary>
    public sealed class AssemblyBench : MonoBehaviour
    {
        [SerializeField] DroneBuildView view;
        [SerializeField] string startFrameId;
        [SerializeField, Tooltip("Local height of the bench drone when it stands on its skids.")]
        float restHeight;

        // Let the workshop restore any mounts it moved before the view seats the new build.
        internal event Action BeforeApply;
        public event Action Changed;

        /// <summary>Raised with the slot after a part was installed (not when one was removed).</summary>
        public event Action<string> Installed;

        /// <summary>Raised once for an explicit removal. Build.LastRemoved includes all parts that came off.</summary>
        public event Action<string> Removed;

        DroneBuild build;

        public void Configure(DroneBuildView drone, string frameId)
        {
            view = drone;
            startFrameId = frameId;
            restHeight = drone.transform.localPosition.y;
            build = null;
        }

        public Catalog Catalog => view.Catalog;
        public DroneBuild Build { get { Ensure(); return build; } }
        public PartMount[] Mounts => view.Mounts;

        /// <summary>Height of the table top in the bench's own space.</summary>
        public float RestHeight => restHeight;

        /// <summary>How far a part hangs below the skids, in millimetres (0 when the drone stands on its skids).</summary>
        public float LiftMm { get; private set; }
        /// <summary>The slot of the part the drone rests on instead of its skids, or null.</summary>
        public string RestingSlot { get; private set; }

        // Lazy, so presenters can bind in their OnEnable whatever the scene's Awake order.
        void Ensure()
        {
            if (build != null) return;
            // Back from a flight: show the drone the learner flew, not an empty frame.
            var flown = setAside ?? LoadoutSession.Current?.Build;
            setAside = null;
            build = new DroneBuild(view.Catalog, flown);
            if (flown == null && !string.IsNullOrEmpty(startFrameId)) build.Install("frame", startFrameId);
            Apply();
        }

        void Awake() => Ensure();

        public bool Install(string slot, string id)
        {
            if (!Changes(Build.Install(slot, id))) return false;
            Installed?.Invoke(slot);
            return true;
        }
        public bool Remove(string slot)
        {
            if (!Changes(Build.Remove(slot))) return false;
            Removed?.Invoke(slot);
            return true;
        }

        /// <summary>Null when the build can fly; otherwise why not, in words for the learner.</summary>
        public string FlyBlocker => LoadoutFromBuild.Create(Build).reason;

        /// <summary>The unknown values the flight would estimate, and the loadout it would fly (null when it cannot).</summary>
        public (Estimate[] estimates, DroneLoadout loadout) Plan => (LoadoutFromBuild.Estimates(Build), LoadoutFromBuild.Create(Build).loadout);

        /// <summary>Hands the build to the flight (as a loadout in Core) and loads the training field.</summary>
        public bool Fly()
        {
            var (loadout, _) = LoadoutFromBuild.Create(Build);
            if (loadout == null) return false;
            LoadoutSession.Set(loadout);
            SceneManager.LoadScene(CompanionScenes.BootstrapSceneName);
            return true;
        }

        // A build that is not finished, kept while the ready-made drone flies.
        static IReadOnlyDictionary<string, string> setAside;

        /// <summary>An empty bench or just the starting frame. A replacement frame is already the learner's own build.</summary>
        public bool Untouched => Build.Slots.Count == 0 || Build.Slots.Count == 1 && Build["frame"] == startFrameId;

        /// <summary>Flies at once: the learner's drone when it can fly, else the ready-made one (their build waits in the garage).</summary>
        public bool FlyNow()
        {
            if (Fly()) return true;
            var (loadout, _) = LoadoutFromBuild.Create(ReadyDrone.Build(Catalog));
            if (loadout == null) return false;
            if (!Untouched) setAside = Build.Slots.Where(p => !string.IsNullOrEmpty(p.Value)).ToDictionary(p => p.Key, p => p.Value);
            LoadoutSession.Set(loadout);
            SceneManager.LoadScene(CompanionScenes.BootstrapSceneName);
            return true;
        }

        DroneBuild shown;

        /// <summary>Shows the ready-made drone on the bench without touching the learner's build (start screen).</summary>
        public void ShowReadyDrone(bool show)
        {
            if (show == (shown != null)) return;
            shown = show ? ReadyDrone.Build(Catalog) : null;
            Apply();
        }

        bool Changes(bool changed)
        {
            if (!changed) return false;
            BeforeApply?.Invoke();
            Apply();
            Changed?.Invoke();
            return true;
        }

        internal void Apply()
        {
            view.Show((shown ?? build).Part);
            RestOnLowestPart(shown ?? build);
        }

        /// <summary>True when the installed frame is drawn as an FPV frame and its parts take their FPV positions.</summary>
        public bool FpvLayout { get { Ensure(); return view.FpvLayout; } }

        // The drone stands on its lowest point: the skids, or a part that hangs below them (a tall gimbal, a big
        // battery on a small frame), as it would on a real table.
        void RestOnLowestPart(DroneBuild build)
        {
            var drone = view.transform;
            drone.localPosition = new Vector3(drone.localPosition.x, restHeight, drone.localPosition.z);
            var frame = Mounts.FirstOrDefault(m => m.slot == "frame");
            float skids = frame == null ? 0 : view.Bottom(frame);
            if (float.IsPositiveInfinity(skids)) skids = 0;
            float lowest = skids;
            string slot = null;
            foreach (var m in Mounts)
            {
                if (m.slot == "frame" || build.Part(m.slot) == null) continue;
                float y = view.Bottom(m);
                if (y < lowest - .5f) { lowest = y; slot = m.slot; }
            }
            LiftMm = skids - lowest;
            RestingSlot = slot;
            drone.localPosition += Vector3.up * (-lowest * drone.localScale.y);
        }

        /// <summary>The visible models of a slot's installed part (four for motors), for the bench close-up.</summary>
        public Transform[] PartMounts(string slot) => Mounts
            .Where(m => m.slot == slot && m.Shows)
            .Select(m => m.mount).ToArray();

        /// <summary>World bounds of a slot's installed part, or null when nothing of it shows.</summary>
        public Bounds? PartBounds(string slot)
        {
            Bounds? all = null;
            foreach (var mount in PartMounts(slot))
                foreach (var r in mount.GetComponentsInChildren<Renderer>(false))
                {
                    if (all is Bounds b) { b.Encapsulate(r.bounds); all = b; }
                    else all = r.bounds;
                }
            return all;
        }
    }
}
