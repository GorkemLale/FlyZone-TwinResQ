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
        public float topMm;       // top of the reference model's body above the mount, before scaling
        public int restsOn = -1;  // index of the mount this one sits on top of (a propeller on its motor)
        public bool stack;        // shown only for a multi-channel board (a 4-in-1 ESC in the stack)

        // On an FPV frame (flat plates, real size; see BenchVariant.fpvLayout) the part is held here instead.
        public bool hasFpvPosition;
        public Vector3 fpvPosition;
        public Quaternion fpvRotation = Quaternion.identity;
        public bool fpvSitsOn;    // lifted so its lowest point rests on fpvPosition (on the sloped top plate)
        public GameObject[] hiddenOnFpv = Array.Empty<GameObject>(); // brackets the FPV frame brings itself
    }

    /// <summary>A part's own bench model, built at its real size from the catalog dimensions.</summary>
    [Serializable]
    public sealed class BenchVariant
    {
        public string partId;
        public GameObject visual;
        public float topMm;       // top of this model's body above the mount
        public bool fpvLayout;    // a frame variant built at real size whose parts take their FPV positions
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

        /// <summary>Raised with the slot after a part was installed (not when one was removed).</summary>
        public event Action<string> Installed;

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

        public bool Install(string slot, string id)
        {
            if (!Changes(Build.Install(slot, id))) return false;
            Installed?.Invoke(slot);
            return true;
        }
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
            bool fpv = IsFpvLayout(frame);
            var tops = new float[mounts.Length];
            for (int i = 0; i < mounts.Length; i++)
            {
                var m = mounts[i];
                var part = build.Part(m.slot);
                // A 4-in-1 ESC is one board in the stack; single ESCs sit on the arms.
                if (part != null && m.slot == "esc" && m.stack != BenchScale.IsStackBoard(part)) part = null;
                BenchVariant own = null;
                foreach (var v in m.variants ?? Array.Empty<BenchVariant>())
                    if (part != null && v.partId == part.Id) own = v;
                foreach (var v in m.variants ?? Array.Empty<BenchVariant>())
                    v.visual.SetActive(v == own);
                m.visual.SetActive(part != null && own == null);
                bool atFpv = fpv && m.hasFpvPosition;
                if (m.slot != "frame") m.mount.localPosition = atFpv ? m.fpvPosition : m.basePosition * size;
                m.mount.localRotation = atFpv ? m.fpvRotation : Quaternion.identity;
                foreach (var extra in m.hiddenOnFpv ?? Array.Empty<GameObject>()) extra.SetActive(!atFpv);
                var scale = Vector3.one;
                if (part != null && own == null)
                    m.visual.transform.localScale = scale = BenchScale.Of(part, Find(m.slot, m.referenceId));
                tops[i] = own != null ? own.topMm : m.topMm * scale.y;
                if (atFpv && m.fpvSitsOn) m.mount.localPosition -= m.mount.localRotation * (Vector3.up * LocalBottom(m.mount));
            }
            // Seat a part on the one below it (a propeller on its motor's bell), whatever their sizes.
            foreach (var m in mounts)
                if (m.restsOn >= 0 && m.restsOn < mounts.Length)
                {
                    var below = mounts[m.restsOn].mount.localPosition;
                    m.mount.localPosition = new Vector3(m.mount.localPosition.x, below.y + tops[m.restsOn], m.mount.localPosition.z);
                }
            RestOnLowestPart();
        }

        bool IsFpvLayout(Part frame)
        {
            var mount = mounts.FirstOrDefault(m => m.slot == "frame");
            return frame != null && mount != null &&
                   (mount.variants ?? Array.Empty<BenchVariant>()).Any(v => v.fpvLayout && v.partId == frame.Id);
        }

        /// <summary>True when the installed frame is drawn as an FPV frame and its parts take their FPV positions.</summary>
        public bool FpvLayout => IsFpvLayout(Build.Part("frame"));

        // Lowest point of a mount's shown models in its own frame (millimetres), from their meshes' local boxes.
        static float LocalBottom(Transform mount)
        {
            float lowest = float.PositiveInfinity;
            foreach (var r in mount.GetComponentsInChildren<Renderer>())
            {
                var b = r.localBounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1));
                    lowest = Mathf.Min(lowest, mount.InverseTransformPoint(r.transform.TransformPoint(corner)).y);
                }
            }
            return float.IsPositiveInfinity(lowest) ? 0 : lowest;
        }

        // The drone stands on its lowest point: the skids, or a part that hangs below them (a tall gimbal, a big
        // battery on a small frame), as it would on a real table.
        void RestOnLowestPart()
        {
            var drone = Drone;
            if (drone == null) return;
            drone.localPosition = new Vector3(drone.localPosition.x, restHeight, drone.localPosition.z);
            float Bottom(BenchMount m) => m.mount.GetComponentsInChildren<Renderer>()
                .Select(r => drone.InverseTransformPoint(new Vector3(drone.position.x, r.bounds.min.y, drone.position.z)).y)
                .DefaultIfEmpty(float.PositiveInfinity).Min();
            var frame = mounts.FirstOrDefault(m => m.slot == "frame");
            float skids = frame == null ? 0 : Bottom(frame);
            if (float.IsPositiveInfinity(skids)) skids = 0;
            float lowest = skids;
            string slot = null;
            foreach (var m in mounts)
            {
                if (m.slot == "frame" || build.Part(m.slot) == null) continue;
                float y = Bottom(m);
                if (y < lowest - .5f) { lowest = y; slot = m.slot; }
            }
            LiftMm = skids - lowest;
            RestingSlot = slot;
            drone.localPosition += Vector3.up * (-lowest * drone.localScale.y);
        }

        /// <summary>The visible models of a slot's installed part (four for motors), for the bench close-up.</summary>
        public Transform[] PartMounts(string slot) => mounts
            .Where(m => m.slot == slot && m.mount != null && m.mount.GetComponentsInChildren<Renderer>(false).Length > 0)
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

        Part Reference(string slot) => Find(slot, mounts.FirstOrDefault(m => m.slot == slot)?.referenceId);

        Part Find(string slot, string id) => catalog.Parts.FirstOrDefault(p => p.Slot == slot && p.Id == id);
    }
}
