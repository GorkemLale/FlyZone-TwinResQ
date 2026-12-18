using System;
using System.Linq;
using FlyZone.Core.Rules;
using UnityEngine;

namespace FlyZone.Hangar.Bench
{
    /// <summary>One place on the bench drone where a slot's part shows (four for motors, ESCs and propellers).</summary>
    [Serializable]
    public sealed class BenchMount
    {
        public string slot;
        public Transform mount;   // moves with the frame size
        public GameObject visual; // the reference model, scaled per variant
        public Vector3 basePosition;
        public string referenceId;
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

        public event Action Changed;

        Catalog catalog;
        DroneBuild build;

        public void Configure(TextAsset catalogSource, BenchMount[] benchMounts, string frameId)
        {
            catalogJson = catalogSource;
            mounts = benchMounts;
            startFrameId = frameId;
            catalog = null;
            build = null;
        }

        public Catalog Catalog { get { Ensure(); return catalog; } }
        public DroneBuild Build { get { Ensure(); return build; } }
        public BenchMount[] Mounts => mounts;

        // Lazy, so presenters can bind in their OnEnable whatever the scene's Awake order.
        void Ensure()
        {
            if (build != null) return;
            catalog = Catalog.Parse(catalogJson.text);
            build = new DroneBuild(catalog);
            if (!string.IsNullOrEmpty(startFrameId)) build.Install("frame", startFrameId);
            Apply();
        }

        void Awake() => Ensure();

        public bool Install(string slot, string id) => Changes(Build.Install(slot, id));
        public bool Remove(string slot) => Changes(Build.Remove(slot));

        /// <summary>Installs the part, or removes it when it is already installed.</summary>
        public bool Toggle(string slot, string id) => Build[slot] == id ? Remove(slot) : Install(slot, id);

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
                m.visual.SetActive(part != null);
                if (m.slot != "frame") m.mount.localPosition = m.basePosition * size;
                if (part != null) m.visual.transform.localScale = BenchScale.Of(part, Find(m.slot, m.referenceId));
            }
        }

        Part Reference(string slot) => Find(slot, mounts.FirstOrDefault(m => m.slot == slot)?.referenceId);

        Part Find(string slot, string id) => catalog.Parts.FirstOrDefault(p => p.Slot == slot && p.Id == id);
    }
}
