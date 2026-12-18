using System;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlyZone.Hangar.Bench
{
    /// <summary>One place on the bench drone where a slot's part shows (four for motors, ESCs and propellers).</summary>
    [Serializable]
    public sealed class BenchMount
    {
        public string slot;
        public Transform mount;   // moves with the frame size
        public GameObject visual; // the reference model, scaled per variant that has no model of its own
        public Vector3 basePosition;
        public string referenceId;
        public BenchVariant[] variants = Array.Empty<BenchVariant>(); // parts with known sizes, built to size
    }

    /// <summary>A part's own bench model, built at its real size from the catalog dimensions.</summary>
    [Serializable]
    public sealed class BenchVariant
    {
        public string partId;
        public GameObject visual;
    }

    /// <summary>
    /// The assembly bench: holds the learner's <see cref="DroneBuild"/> and shows the installed parts on the
    /// bench drone. UI and input call <see cref="Install"/> and <see cref="Remove"/>, then listen to Changed.
    /// </summary>
    public sealed class AssemblyBench : MonoBehaviour
    {
        [SerializeField] TextAsset catalogJson;
        [SerializeField] BenchMount[] mounts = Array.Empty<BenchMount>();
        [SerializeField] string startFrameId;
        [SerializeField, Tooltip("Local height of the bench drone when it stands on its skids.")]
        float restHeight;

        public event Action Changed;

        Catalog catalog;
        DroneBuild build;

        public void Configure(TextAsset catalogSource, BenchMount[] benchMounts, string frameId)
        {
            catalogJson = catalogSource;
            mounts = benchMounts;
            startFrameId = frameId;
            restHeight = Drone != null ? Drone.localPosition.y : 0;
            catalog = null;
            build = null;
        }

        public Catalog Catalog { get { Ensure(); return catalog; } }
        public DroneBuild Build { get { Ensure(); return build; } }
        public BenchMount[] Mounts => mounts;

        /// <summary>How far a part hangs below the skids, in millimetres (0 when the drone stands on its skids).</summary>
        public float LiftMm { get; private set; }
        /// <summary>The slot of the part the drone rests on instead of its skids, or null.</summary>
        public string RestingSlot { get; private set; }

        Transform Drone => mounts.Length > 0 && mounts[0].mount != null ? mounts[0].mount.parent : null;

        // Lazy, so presenters can bind in their OnEnable whatever the scene's Awake order.
        void Ensure()
        {
            if (build != null) return;
            // The game shows playful part names; the rules and data stay the real catalog.
            catalog = Catalog.Parse(catalogJson.text, gameNames: true);
            build = new DroneBuild(catalog);
            // Back from a flight: show the drone the learner flew, not an empty frame.
            var flown = LoadoutSession.Current?.Build;
            if (flown != null)
                foreach (var pair in flown) build.Install(pair.Key, pair.Value);
            else if (!string.IsNullOrEmpty(startFrameId)) build.Install("frame", startFrameId);
            Apply();
        }

        void Awake() => Ensure();

        public bool Install(string slot, string id) => Changes(Build.Install(slot, id));
        public bool Remove(string slot) => Changes(Build.Remove(slot));

        /// <summary>Installs the part, or removes it when it is already installed.</summary>
        public bool Toggle(string slot, string id) => Build[slot] == id ? Remove(slot) : Install(slot, id);

        /// <summary>Null when the build can fly; otherwise why not, in words for the learner.</summary>
        public string FlyBlocker => LoadoutFromBuild.Create(Build).reason;

        /// <summary>Hands the build to the flight (as a loadout in Core) and loads the training field.</summary>
        public bool Fly()
        {
            var (loadout, _) = LoadoutFromBuild.Create(Build);
            if (loadout == null) return false;
            LoadoutSession.Set(loadout);
            SceneManager.LoadScene(CompanionScenes.BootstrapSceneName);
            return true;
        }

        bool Changes(bool changed)
        {
            if (!changed) return false;
            Apply();
            Changed?.Invoke();
            return true;
        }

        internal void Apply()
        {
            var frame = build.Part("frame");
            var referenceFrame = Reference("frame");
            float size = frame == null ? 1 : BenchScale.Frame(frame, referenceFrame);
            foreach (var m in mounts)
            {
                var part = build.Part(m.slot);
                GameObject own = null;
                foreach (var v in m.variants ?? Array.Empty<BenchVariant>())
                    if (part != null && v.partId == part.Id) own = v.visual;
                foreach (var v in m.variants ?? Array.Empty<BenchVariant>())
                    v.visual.SetActive(v.visual == own);
                m.visual.SetActive(part != null && own == null);
                if (m.slot != "frame") m.mount.localPosition = m.basePosition * size;
                if (part != null && own == null) m.visual.transform.localScale = BenchScale.Of(part, Find(m.slot, m.referenceId));
            }
            RestOnLowestPart();
        }

        // A part that hangs below the skids (a tall gimbal, a big battery on a small frame) carries the drone,
        // as it would on a real table.
        void RestOnLowestPart()
        {
            var drone = Drone;
            if (drone == null) return;
            drone.localPosition = new Vector3(drone.localPosition.x, restHeight, drone.localPosition.z);
            float lowest = 0;
            string slot = null;
            foreach (var m in mounts)
            {
                if (m.slot == "frame" || build.Part(m.slot) == null) continue;
                foreach (var r in m.mount.GetComponentsInChildren<Renderer>())
                {
                    float y = drone.InverseTransformPoint(new Vector3(drone.position.x, r.bounds.min.y, drone.position.z)).y;
                    if (y < lowest - .5f) { lowest = y; slot = m.slot; }
                }
            }
            LiftMm = -lowest;
            RestingSlot = slot;
            drone.localPosition += Vector3.up * (LiftMm * drone.localScale.y);
        }

        Part Reference(string slot) => Find(slot, mounts.FirstOrDefault(m => m.slot == slot)?.referenceId);

        Part Find(string slot, string id) => catalog.Parts.FirstOrDefault(p => p.Slot == slot && p.Id == id);
    }
}
