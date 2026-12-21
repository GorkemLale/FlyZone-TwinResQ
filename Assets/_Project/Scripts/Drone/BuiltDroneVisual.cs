using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using UnityEngine;

namespace FlyZone.Drone
{
    /// <summary>
    /// Dresses the flying drone as the one built on the assembly bench (#118): the same <see cref="DroneBuildView"/> model
    /// with the same frame and parts, its propellers on the prop spinner, contact boxes around what is there and the lowest
    /// part on the pad. Without a build the drone keeps its own ZD550-class visual. Looks and contacts only: mass, thrust
    /// and arm length come from the loadout (<see cref="LoadoutApplier"/>).
    /// Runs before <see cref="DronePilot"/> stores the spawn pose.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class BuiltDroneVisual : MonoBehaviour
    {
        [SerializeField, Tooltip("The bench drone, shared with the Hangar.")]
        DroneBuildView viewPrefab;
        [SerializeField, Tooltip("Shown when no build was brought from the Hangar.")]
        GameObject standardVisual;
        [SerializeField, Tooltip("Blur disc copied to each propeller, 1 m wide at scale 1.")]
        GameObject disc;
        [SerializeField] BoxCollider rotorBox;
        [SerializeField] BoxCollider bodyBox;
        [SerializeField, Tooltip("Lowest point of the standard visual below the drone's origin (m).")]
        float standardBottomM;

        // Below this a drone has landing gear; above it, the drone lies on its arms.
        const float GearM = .06f;

        // Pieces of a motor model that turn with the propeller.
        static readonly HashSet<string> Spinning = new HashSet<string> { "Bell", "Gap", "Spokes", "Cap", "Stripe", "Label", "Shaft", "Screw" };

        /// <summary>The built drone that shows, or null with the standard visual.</summary>
        public DroneBuildView View { get; private set; }

        void Awake()
        {
            var build = LoadoutSession.Current?.Build;
            if (build != null) Show(build, LoadoutSession.Current.PropsOut);
        }

        /// <summary>Replaces the standard visual by the build. Called once, before the flight starts.</summary>
        /// <param name="propsOut">The propellers went on "props out" (#193): each is mirrored and turns the other way.</param>
        public void Show(IReadOnlyDictionary<string, string> build, bool propsOut = false)
        {
            if (viewPrefab == null || View != null || !build.ContainsKey("frame")) return;
            View = Instantiate(viewPrefab, transform);
            View.name = "Built";
            View.PropsOut = propsOut;
            View.Show(build);
            // The bench drone looks along -Z with its zero at the skids; the flight body along +Z around the arm plane.
            View.transform.localScale = viewPrefab.transform.localScale;
            View.transform.localRotation = Quaternion.Euler(0, 180, 0);
            View.transform.localPosition = Vector3.down * (View.CentreMm * View.transform.localScale.y);
            standardVisual.SetActive(false);
            View.Prune();
            // On the bench the drone has no power; in the air its lights shine.
            foreach (var glow in View.GetComponentsInChildren<LightGlow>(true)) glow.enabled = true;
            BindPropellers(build, propsOut);
            float bottom = FitContacts();
            // Keep the lowest point where it was: the drone keeps standing on the pad.
            transform.position += transform.up * (bottom - standardBottomM);
        }

        void BindPropellers(IReadOnlyDictionary<string, string> build, bool propsOut)
        {
            var (rotors, blades, discs) = (new Transform[4], new GameObject[4], new GameObject[4]);
            float diameterMm = build.TryGetValue("propeller", out string id)
                ? (float)(View.Catalog.Parts.First(p => p.Slot == "propeller" && p.Id == id).DiameterIn ?? 0) * 25.4f : 0;
            foreach (var m in View.Mounts.Where(m => m.slot == "propeller" && m.Shows))
            {
                var at = transform.InverseTransformPoint(m.mount.position);
                int motor = at.z > 0 ? (at.x > 0 ? 0 : 2) : at.x > 0 ? 3 : 1; // QuadForceModel order: FR, RL, FL, RR
                rotors[motor] = m.mount;
                blades[motor] = new GameObject("Blades");
                blades[motor].transform.SetParent(m.mount, false);
                foreach (var blade in m.mount.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Blade").ToArray())
                    blade.transform.SetParent(blades[motor].transform, true);
                discs[motor] = Instantiate(disc, m.mount);
                discs[motor].transform.localPosition = Vector3.up * BladeHeight(blades[motor], m.mount);
                discs[motor].transform.localRotation = Quaternion.identity;
                discs[motor].transform.localScale = new Vector3(diameterMm, .5f, diameterMm);
                foreach (var r in discs[motor].GetComponentsInChildren<Renderer>(true)) DroneLook.Paint(r, LookPart.Propellers);
                discs[motor].SetActive(false);
                // The motor's bell turns with its propeller.
                if (m.restsOn >= 0)
                    foreach (var piece in View.Mounts[m.restsOn].mount.GetComponentsInChildren<MeshFilter>().Where(f => Spinning.Contains(f.name)).ToArray())
                        piece.transform.SetParent(m.mount, true);
            }
            GetComponent<PropSpinner>().Bind(rotors, blades, discs, propsOut);
        }

        static float BladeHeight(GameObject blades, Transform mount)
        {
            var renderers = blades.GetComponentsInChildren<Renderer>();
            return renderers.Length == 0 ? 0 : renderers.Average(r => mount.InverseTransformPoint(r.bounds.center).y);
        }

        // One box around the propeller discs and one around the body, from the lowest part up: the skids, a gimbal that
        // hangs below them, or the arms of a frame without landing gear. Returns how far the lowest point is below the origin.
        float FitContacts()
        {
            Bounds? Box(System.Func<PartMount, bool> which, System.Func<Bounds, bool> keep = null)
            {
                Bounds? all = null;
                foreach (var m in View.Mounts.Where(which))
                    foreach (var r in m.mount.GetComponentsInChildren<Renderer>(false))
                    {
                        var b = Local(r);
                        if (keep != null && !keep(b)) continue;
                        if (all is Bounds sum) { sum.Encapsulate(b); all = sum; }
                        else all = b;
                    }
                return all;
            }
            var discs = View.Mounts.Where(m => m.slot == "propeller" && m.Shows).ToArray();
            var everything = Box(m => true).Value;
            float low = everything.min.y;
            if (discs.Length > 0)
            {
                var props = Box(m => m.slot == "propeller").Value;
                float reach = discs.Max(m => Mathf.Abs(transform.InverseTransformPoint(m.mount.position).x));
                float radius = GetComponent<PropSpinner>().Discs.First(d => d != null).transform.localScale.x * View.transform.localScale.x / 2;
                float floor = Mathf.Max(low, -.015f);
                SetBox(rotorBox, new Bounds(new Vector3(0, (floor + props.max.y) / 2, 0), new Vector3(2 * (reach + radius), props.max.y - floor, 2 * (reach + radius))));
            }
            // What the drone stands on: everything that reaches down to the ground, or the battery's box without gear.
            bool gear = low < -GearM;
            var body = (gear ? Box(m => true, b => b.min.y < low + .025f) : Box(m => m.slot == "battery") ?? Box(m => m.slot == "frame")).Value;
            body.SetMinMax(new Vector3(body.min.x, low, body.min.z), new Vector3(body.max.x, gear ? -.025f : body.max.y, body.max.z));
            SetBox(bodyBox, body);
            return -low;
        }

        static void SetBox(BoxCollider box, Bounds bounds)
        {
            box.center = bounds.center;
            box.size = bounds.size;
        }

        // A renderer's box in the drone's axes, whatever way the drone stands.
        Bounds Local(Renderer r)
        {
            var b = r.localBounds;
            Bounds? all = null;
            for (int c = 0; c < 8; c++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1));
                var at = transform.InverseTransformPoint(r.transform.TransformPoint(corner));
                if (all is Bounds sum) { sum.Encapsulate(at); all = sum; }
                else all = new Bounds(at, Vector3.zero);
            }
            return all.Value;
        }
    }
}
