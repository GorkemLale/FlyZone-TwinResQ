using System;
using System.Collections.Generic;
using System.Linq;
using FlyZone.Core.Rules;
using UnityEngine;

namespace FlyZone.Core
{
    /// <summary>One place on the drone where a slot's part shows (four for motors, ESCs and propellers).</summary>
    [Serializable]
    public sealed class PartMount
    {
        public string slot;
        public Transform mount;   // moves with the frame size
        public GameObject visual; // the reference model, scaled per variant that has no model of its own
        public Vector3 basePosition;
        public MountLevel level;  // which of the frame's heights the position goes with
        public string referenceId;
        public PartVariant[] variants = Array.Empty<PartVariant>(); // the other parts of the slot, each with its own model
        public float topMm;       // top of the reference model's body above the mount, before scaling
        public int restsOn = -1;  // index of the mount this one sits on top of (a propeller on its motor)
        public bool stack;        // shown only for a multi-channel board (a 4-in-1 ESC in the stack)

        // On an FPV frame (flat plates, real size; see PartVariant.fpvLayout) the part is held here instead.
        public bool hasFpvPosition;
        public Vector3 fpvPosition;
        public Quaternion fpvRotation = Quaternion.identity;
        public bool fpvSitsOn;    // lifted so its lowest point rests on fpvPosition (on the sloped top plate)
        public GameObject[] hiddenOnFpv = Array.Empty<GameObject>(); // brackets the FPV frame brings itself

        /// <summary>True when a model shows on this mount.</summary>
        public bool Shows => mount != null && mount.gameObject.activeSelf && mount.GetComponentsInChildren<Renderer>(false).Length > 0;
    }

    /// <summary>A part's own model, built at its real size from the catalog dimensions.</summary>
    [Serializable]
    public sealed class PartVariant
    {
        public string partId;
        public GameObject visual;
        public float topMm;       // top of this model's body above the mount
        public bool fpvLayout;    // a frame variant built at real size whose parts take their FPV positions
        public FrameLevels levels; // a frame variant only: where it holds the parts
        public Vector3 shift;      // mm in its mount, on frames that are not FPV frames (a power module clear of a 4-in-1 ESC)
    }

    /// <summary>What a mount hangs on or stands on.</summary>
    public enum MountLevel { Arm, Top, Inner, Hang }

    /// <summary>Heights of a frame above its own zero (the skids, or the arms' underside), in millimetres.</summary>
    [Serializable]
    public sealed class FrameLevels
    {
        public float arm;      // centre of the arms
        public float top;      // top plate's upper face
        public float inner;    // bottom plate's upper face
        public float hang;     // where the battery, the gimbal and the companion computer hang
        public float deck = 1; // how far the parts on the plates spread, against the reference frame

        public float At(MountLevel level) =>
            level == MountLevel.Arm ? arm : level == MountLevel.Top ? top : level == MountLevel.Inner ? inner : hang;
    }

    /// <summary>
    /// The drone as a learner built it: shows the parts of a build on their mounts. One prefab made by the editor serves
    /// both the assembly bench in the Hangar and the drone in the air (#118), so they always look the same. Laid out in
    /// millimetres under a 0.001 scale, front at -Z, zero at the bottom of the landing gear. Looks only: how the drone
    /// flies comes from <see cref="DroneLoadout"/>.
    /// </summary>
    public sealed class DroneBuildView : MonoBehaviour
    {
        [SerializeField] TextAsset catalogJson;
        [SerializeField] PartMount[] mounts = Array.Empty<PartMount>();
        [SerializeField, Tooltip("Heights of the reference frame, whose mounts hold the base positions.")]
        FrameLevels reference = new FrameLevels();

        // What takes the learner's colours (DroneLook).
        [SerializeField] Renderer[] framePaint = Array.Empty<Renderer>();
        [SerializeField] Renderer[] propellerPaint = Array.Empty<Renderer>();
        [SerializeField] Renderer[] frontLights = Array.Empty<Renderer>();

        Catalog catalog;

        public void ConfigureLook(Renderer[] frame, Renderer[] propellers, Renderer[] lights) =>
            (framePaint, propellerPaint, frontLights) = (frame, propellers, lights);

        /// <summary>The pieces of the drone that take a colour. Some are gone after <see cref="Prune"/>.</summary>
        public IEnumerable<Renderer> Painted(LookPart part) =>
            (part == LookPart.Frame ? framePaint : part == LookPart.Propellers ? propellerPaint : frontLights).Where(r => r != null);

        void OnEnable()
        {
            GameSettings.Changed += ApplyLook;
            ApplyLook();
        }

        void OnDisable() => GameSettings.Changed -= ApplyLook;

        /// <summary>Puts the learner's colours on.</summary>
        public void ApplyLook()
        {
            foreach (var part in DroneLook.Parts)
                foreach (var r in Painted(part)) DroneLook.Paint(r, part);
        }

        public void Configure(TextAsset catalogSource, PartMount[] partMounts, FrameLevels referenceLevels)
        {
            catalogJson = catalogSource;
            mounts = partMounts;
            reference = referenceLevels;
            catalog = null;
        }

        // The game shows playful part names; the rules and data stay the real catalog.
        public Catalog Catalog => catalog ??= Catalog.Parse(catalogJson.text, gameNames: true);
        public PartMount[] Mounts => mounts;

        /// <summary>True when the shown frame is drawn as an FPV frame and its parts take their FPV positions.</summary>
        public bool FpvLayout { get; private set; }

        /// <summary>A motor's threaded holes for a propeller screwed to its bell: one child per hole.</summary>
        public const string BellScrewsName = "BellScrews";
        /// <summary>A propeller's two ways on: with a nut on the shaft, or with screws (one "Seat" child each) into the bell.</summary>
        public const string PropNutName = "PropNut", PropScrewsName = "PropScrews";
        /// <summary>
        /// A cased flight controller's vibration damper (#194), part of its model: plates, balls, the foam pad, the screws
        /// into the frame and the pad's peel-off liner (shown only while the controller goes on).
        /// </summary>
        public const string DamperName = "Damper", LinerName = "Liner";

        /// <summary>
        /// The insulating tape under a power board (#199), part of its model: carbon fibre conducts, so the board's pads and
        /// solder must not touch the plate. The learner lays it before the board goes on.
        /// </summary>
        public const string InsulationName = "Insulation";

        /// <summary>The insulating tape under the power board a mount shows, or null.</summary>
        public static Transform Insulation(PartMount m) => m == null || m.slot != "powerBoard" ? null : Named(ShownModel(m), InsulationName);

        /// <summary>The damper under the flight controller a mount shows, or null.</summary>
        public static Transform Damper(PartMount m) => m == null || m.slot != "flightController" ? null : Named(ShownModel(m), DamperName);

        /// <summary>
        /// True when the propellers went on "props out": every motor turns the other way from PX4's quad X, so each
        /// propeller is the mirror image of the one drawn for its place.
        /// </summary>
        public bool PropsOut
        {
            get => propsOut;
            set
            {
                propsOut = value;
                if (mounts == null) return;
                foreach (var m in mounts)
                    if (m.slot == "propeller") m.mount.localScale = MountScale(m);
            }
        }
        bool propsOut;

        /// <summary>A mount's scale at rest: a propeller of the other hand is its mirror image.</summary>
        public Vector3 MountScale(PartMount m) => m.slot == "propeller" && propsOut ? new Vector3(-1, 1, 1) : Vector3.one;

        /// <summary>The arm plane (the drone's centre in flight) above the view's zero, in millimetres.</summary>
        public float CentreMm { get; private set; }

        public void Show(IReadOnlyDictionary<string, string> build) =>
            Show(slot => build.TryGetValue(slot, out string id) ? Find(slot, id) : null);

        /// <summary>Shows the part each slot holds (null for an empty slot) and seats them on one another.</summary>
        public void Show(Func<string, Part> partOf)
        {
            var frame = partOf("frame");
            var frameMount = mounts.FirstOrDefault(m => m.slot == "frame");
            float size = frame == null ? 1 : PartScale.Frame(frame, Find("frame", frameMount?.referenceId));
            var ownFrame = frame == null ? null : frameMount?.variants?.FirstOrDefault(v => v.partId == frame.Id);
            bool fpv = FpvLayout = ownFrame != null && ownFrame.fpvLayout;
            CentreMm = ownFrame != null ? ownFrame.levels.arm : reference.arm * size;
            var tops = new float[mounts.Length];
            // The FPV place of the flight controller is on top of a 4-in-1 ESC; without one it stands on the deck itself.
            var stack = mounts.FirstOrDefault(m => m.stack && m.hasFpvPosition);
            bool onDeck = stack != null && !(partOf("esc") is Part esc && PartScale.IsStackBoard(esc));
            for (int i = 0; i < mounts.Length; i++)
            {
                var m = mounts[i];
                var part = partOf(m.slot);
                // A flight preset can reach the view without passing through the bench.
                if (part != null && m.slot == "propeller" && partOf("motor") == null) part = null;
                // A 4-in-1 ESC is one board in the stack; single ESCs sit on the arms.
                if (part != null && m.slot == "esc" && m.stack != PartScale.IsStackBoard(part)) part = null;
                PartVariant own = null;
                foreach (var v in m.variants ?? Array.Empty<PartVariant>())
                    if (part != null && v.partId == part.Id) own = v;
                foreach (var v in m.variants ?? Array.Empty<PartVariant>())
                    v.visual.SetActive(v == own);
                m.visual.SetActive(part != null && own == null);
                bool atFpv = fpv && m.hasFpvPosition;
                foreach (var v in m.variants ?? Array.Empty<PartVariant>())
                    v.visual.transform.localPosition = atFpv ? Vector3.zero : v.shift;
                if (m.slot != "frame") m.mount.localPosition = atFpv ? m.fpvPosition : Held(m, ownFrame?.levels, size);
                if (atFpv && onDeck && m.slot == "flightController")
                    m.mount.localPosition = new Vector3(m.fpvPosition.x, stack.fpvPosition.y, m.fpvPosition.z);
                m.mount.localRotation = atFpv ? m.fpvRotation : Quaternion.identity;
                m.mount.localScale = MountScale(m);
                foreach (var extra in m.hiddenOnFpv ?? Array.Empty<GameObject>()) extra.SetActive(!atFpv);
                var scale = Vector3.one;
                if (part != null && own == null)
                    m.visual.transform.localScale = scale = PartScale.Of(part, Find(m.slot, m.referenceId));
                tops[i] = own != null ? own.topMm : m.topMm * scale.y;
                if (atFpv && m.fpvSitsOn) m.mount.localPosition -= m.mount.localRotation * (Vector3.up * LocalBottom(m.mount));
            }
            // Seat a part on the one below it (a propeller on its motor's bell), whatever their sizes.
            foreach (var m in mounts)
                if (m.restsOn >= 0 && m.restsOn < mounts.Length)
                {
                    var below = mounts[m.restsOn].mount.localPosition;
                    m.mount.localPosition = new Vector3(m.mount.localPosition.x, below.y + tops[m.restsOn], m.mount.localPosition.z);
                    FixOn(m, mounts[m.restsOn]);
                }
        }

        /// <summary>The model a mount shows: its own variant's or the reference model, or null when the slot is empty.</summary>
        public static GameObject ShownModel(PartMount m)
        {
            foreach (var v in m.variants ?? Array.Empty<PartVariant>())
                if (v.visual != null && v.visual.activeSelf) return v.visual;
            return m.visual != null && m.visual.activeSelf ? m.visual : null;
        }

        static Transform Named(GameObject model, string name) =>
            model == null ? null : model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>
        /// A propeller on a motor whose bell takes screws (#189) is screwed into those holes; on any other motor a nut on
        /// the shaft holds it. The propeller's screws move onto the bell's holes, whatever the motor.
        /// </summary>
        static void FixOn(PartMount prop, PartMount motor)
        {
            var model = ShownModel(prop);
            var nut = Named(model, PropNutName);
            var screws = Named(model, PropScrewsName);
            var bell = Named(ShownModel(motor), BellScrewsName);
            bool screwed = screws != null && bell != null && bell.childCount > 0;
            if (nut != null) nut.gameObject.SetActive(!screwed);
            if (screws != null) screws.gameObject.SetActive(screwed);
            if (!screwed) return;
            int seat = 0;
            foreach (Transform s in screws)
            {
                if (seat >= bell.childCount) { s.gameObject.SetActive(false); continue; }
                // In each mount's own axes: the propeller sits on the bell's axis, however the mounts stand right now.
                var hole = motor.mount.InverseTransformPoint(bell.GetChild(seat++).position);
                var at = screws.InverseTransformPoint(prop.mount.TransformPoint(new Vector3(hole.x, 0, hole.z)));
                s.localPosition = new Vector3(at.x, s.localPosition.y, at.z);
                s.gameObject.SetActive(true);
            }
        }

        // Where a frame holds a part: arms as long as its wheelbase says, heights and plates as the frame has them. A frame
        // without a model of its own is the reference frame at another size.
        Vector3 Held(PartMount m, FrameLevels own, float size)
        {
            var at = m.basePosition;
            if (own == null || own.arm <= 0) return at * size;
            float spread = m.level == MountLevel.Arm ? size : m.level == MountLevel.Hang ? 1 : own.deck;
            return new Vector3(at.x * spread, own.At(m.level) + at.y - reference.At(m.level), at.z * spread);
        }

        /// <summary>Lowest point of a slot's shown model in the view's millimetres; infinity when nothing shows.</summary>
        public float Bottom(PartMount m) => m.mount.GetComponentsInChildren<Renderer>()
            .Select(r => transform.InverseTransformPoint(new Vector3(transform.position.x, r.bounds.min.y, transform.position.z)).y)
            .DefaultIfEmpty(float.PositiveInfinity).Min();

        /// <summary>Destroys every model that does not show, for a drone whose build no longer changes.</summary>
        public void Prune()
        {
            foreach (var m in mounts)
            {
                foreach (var model in m.variants.Select(v => v.visual).Append(m.visual).Where(v => v != null && !v.activeSelf))
                    if (Application.isPlaying) Destroy(model);
                    else DestroyImmediate(model);
                m.variants = m.variants.Where(v => v.visual != null && v.visual.activeSelf).ToArray();
            }
        }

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

        Part Find(string slot, string id) => Catalog.Parts.FirstOrDefault(p => p.Slot == slot && p.Id == id);
    }
}
