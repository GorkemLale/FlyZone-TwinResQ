using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Parts;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Builds the assembly bench (#67): a table in the middle of the Hangar with the drone at real size. Every slot
    /// gets a mount; its visual is the stand's reference model, shown only when that slot holds a part.
    /// Layout is in millimetres on the frame model (front -Z, frame centre 279 mm above the skids).
    /// </summary>
    internal static class HangarBenchBuilder
    {
        internal const string CatalogAssetPath = "Assets/_Project/Data/Parts/catalog.json";
        internal const string CatalogSourcePath = "data/parts/catalog.json";
        internal const string StartFrameId = "readytosky-zd550";
        internal const float TableHeight = .75f;

        // Sit: the part's bottom on the mount. Hang: its top under the mount. Origin: the model as built (the frame,
        // whose layout constants above are in its own coordinates).
        enum Anchor { Sit, Hang, Origin }

        // The reference frame, the ZD550 (HangarPartModels.Frames). Other frames hold the same parts at their own heights.
        static readonly FrameLevels Zd550 = HangarPartModels.SpecOf(StartFrameId).Levels;
        static readonly float Reach = HangarPartModels.SpecOf(StartFrameId).Reach, MountTop = Zd550.arm + 11;
        internal const float LidarDrop = 36;
        const float LidarZ = 82;
        const float StackZ = 46;
        internal const float PowerBoardZ = -8;
        // How far forward of the power board's place a power module without ESC outputs sits (mm): its battery lead then ends
        // in front of the 4-in-1 ESC at StackZ, and the module behind the FPV camera.
        const float PowerModuleForward = 28;

        // Placed so that the largest catalog parts neither overlap nor enter a propeller disc (a test checks it):
        // the top deck carries the flight controller, receiver and GNSS mast; on the rails under the frame hang
        // the battery (along X, between the legs), the gimbal at the front, the companion at the rear and the
        // LiDAR below the rear bay on a rail bracket.
        static IEnumerable<(string slot, MountLevel level, Vector3 at, Quaternion turn, Anchor anchor)> Layout()
        {
            yield return ("frame", MountLevel.Arm, Vector3.zero, Quaternion.identity, Anchor.Origin);
            for (int i = 0; i < 4; i++)
            {
                float a = (45 + 90 * i) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                // The motor model's leads leave along +X: turn them to run along the arm towards the frame.
                yield return ("motor", MountLevel.Arm, dir * Reach + Vector3.up * MountTop, Quaternion.FromToRotation(Vector3.right, -dir), Anchor.Sit);
                // The bench seats the propeller on its motor's bell (AssemblyBench, restsOn), whatever the motor.
                yield return ("propeller", MountLevel.Arm, dir * Reach + Vector3.up * (MountTop + 26.5f), Quaternion.Euler(0, 45 + 90 * i, 0), Anchor.Sit);
                // Under the arm; the ESC model's motor wires (+X) face the motor, its power leads the frame.
                yield return ("esc", MountLevel.Arm, dir * 162 + Vector3.up * (Zd550.arm - 8), Quaternion.LookRotation(dir) * Quaternion.Euler(0, -90, 0), Anchor.Hang);
            }
            yield return ("battery", MountLevel.Hang, Vector3.up * Zd550.hang, Quaternion.identity, Anchor.Hang);
            // The arrow on the flight controller points forward (-Z).
            yield return ("flightController", MountLevel.Top, new Vector3(0, Zd550.top, HangarPartModels.ControllerZ), Quaternion.Euler(0, 180, 0), Anchor.Sit);
            // On the bottom plate between the plates, battery lead to the rear: the single ESCs' power wires reach it from
            // the arms, and the flight controller's power plug from above (#199).
            yield return ("powerBoard", MountLevel.Inner, new Vector3(0, Zd550.inner, PowerBoardZ), Quaternion.identity, Anchor.Sit);
            // Between the plates, lens out at the front.
            yield return ("camera", MountLevel.Inner, new Vector3(0, Zd550.inner, -62), Quaternion.identity, Anchor.Sit);
            yield return ("receiver", MountLevel.Top, new Vector3(56, Zd550.top, -42), Quaternion.Euler(0, -90, 0), Anchor.Sit);
            yield return ("companionComputer", MountLevel.Hang, new Vector3(0, Zd550.hang, 80), Quaternion.identity, Anchor.Hang);
            // Turned so the arrow on the puck points forward (-Z), like the flight controller's.
            yield return ("gnss", MountLevel.Top, new Vector3(0, Zd550.top, 58), Quaternion.Euler(0, 180, 0), Anchor.Sit);
            yield return ("gimbalCamera", MountLevel.Hang, new Vector3(0, Zd550.hang, -88), Quaternion.identity, Anchor.Hang);
            // Hung below the rear bay on a rail bracket: 360° domes upside down below the battery, rangefinder looking down.
            yield return ("lidar", MountLevel.Hang, new Vector3(0, Zd550.hang, LidarZ), Quaternion.identity, Anchor.Hang);
        }

        // Where each part goes on an FPV frame (SourceOneSpec, real size, no landing gear): motors on the arm tips,
        // a 4-in-1 and the flight controller stacked in the middle, camera in the front cage, receiver behind
        // the stack, battery strapped on the sloped top plate. Payloads a 5-inch rarely carries get a plausible
        // place (GNSS at the rear of the top plate; gimbal, companion and LiDAR hung under the arms).
        // Keyed by the slot and its arm (0-3 for motors, ESCs and propellers).
        // A 4-in-1 ESC is 6 mm high; the flight controller's standoffs stand on the nuts that hold it.
        internal const float FpvStackZ = 5, FpvEscHeight = 6 + HangarPartModels.StackNut;
        internal static readonly Vector3 FpvBattery = new Vector3(0, 0, -10);

        static (Vector3 at, Quaternion turn, bool sitsOn)? Fpv(string slot, int arm)
        {
            var dir = SourceOneSpec.ArmDirection(arm);
            var tilt = Quaternion.Euler(SourceOneSpec.TopPlateSlope, 0, 0);
            Vector3 OnTop(float x, float z) => new Vector3(x, SourceOneSpec.TopPlateTop(z), z);
            switch (slot)
            {
                case "motor": return (dir * SourceOneSpec.Reach + Vector3.up * SourceOneSpec.ArmTop, Quaternion.identity, false);
                case "propeller": return (dir * SourceOneSpec.Reach + Vector3.up * SourceOneSpec.ArmTop, Quaternion.identity, false);
                case "esc": return (dir * 62, Quaternion.identity, false);
                // Strapped along the frame, leads to the rear, as on any 5-inch (the bench model lies along X).
                case "battery": return (OnTop(FpvBattery.x, FpvBattery.z), tilt * Quaternion.Euler(0, -90, 0), true);
                case "flightController":
                    return (new Vector3(0, SourceOneSpec.DeckTop + FpvEscHeight, FpvStackZ), Quaternion.identity, false);
                case "camera": return (new Vector3(0, SourceOneSpec.DeckTop, SourceOneSpec.CameraScrewZ), Quaternion.identity, false);
                // Between the camera and the stack; behind the stack the battery plug would lie on it. Its antenna points to the side.
                case "receiver": return (new Vector3(0, SourceOneSpec.DeckTop, -33), Quaternion.Euler(0, 90, 0), false);
                // A 5-inch rarely needs one (its 4-in-1 shares the battery): behind the stack, under the battery's plate.
                case "powerBoard": return (new Vector3(0, SourceOneSpec.DeckTop, 40), Quaternion.identity, false);
                case "gnss": return (OnTop(0, 70), tilt, true);
                case "lidar": return (new Vector3(0, 0, 48), Quaternion.identity, false);
                case "gimbalCamera": return (new Vector3(0, 0, -45), Quaternion.identity, false);
                case "companionComputer": return (new Vector3(0, 0, 40), Quaternion.identity, false);
                default: return null;
            }
        }

        // From in front, eye height: the drone with the shelves behind and above it, right of the bench panel.
        internal static readonly Vector3 ViewAt = new Vector3(-.33f, 1.7f, -2.1f);
        internal static readonly Quaternion ViewTurn = Quaternion.Euler(12, 0, 0);
        internal const float ViewAngle = 42;

        internal static (AssemblyBench bench, CinemachineCamera view, CinemachineCamera focus) Build(PartDefinition[] parts,
            System.Func<string, Vector3, Quaternion, float, CinemachineCamera> view)
        {
            var root = new GameObject("AssemblyBench");
            var bench = root.AddComponent<AssemblyBench>();
            // One collider over the drone, so a click anywhere on the bench opens the bench view.
            var hit = root.AddComponent<BoxCollider>();
            hit.center = new Vector3(0, TableHeight + .15f, 0);
            hit.size = new Vector3(2.4f, .34f, .95f);

            var drone = Drone(parts);
            drone.transform.SetParent(root.transform, false);
            // The drone's origin on the table top; the bench lifts it onto its lowest point (AssemblyBench).
            drone.transform.localPosition = Vector3.up * TableHeight;

            bench.Configure(drone, StartFrameId);
            _ = bench.Build; // parse once so the saved scene shows the start state
            var camera = view("Bench View", ViewAt, ViewTurn, ViewAngle);
            camera.gameObject.AddComponent<FlyZone.Hangar.Cameras.BenchOrbitCamera>().Configure(camera, bench, ViewAt, ViewTurn);
            // The close-up that MountingWorkshop aims at the part being mounted.
            var focus = view("Bench Focus View", ViewAt, ViewTurn, ViewAngle);
            return (bench, camera, focus);
        }

        internal const string DronePrefabPath = "Assets/_Project/Prefabs/Drone/BuiltDrone.prefab";

        /// <summary>
        /// Saves the bench drone as the prefab the flying drone wears (#118) and leaves the bench with an instance of
        /// it, so both always show the same models.
        /// </summary>
        internal static void SaveDronePrefab(AssemblyBench bench)
        {
            var drone = bench.Mounts[0].mount.parent.gameObject;
            PrefabUtility.SaveAsPrefabAssetAndConnect(drone, DronePrefabPath, InteractionMode.AutomatedAction, out bool saved);
            if (!saved) throw new System.IO.IOException($"Could not save {DronePrefabPath}");
        }

        /// <summary>The saved bench drone; the Hangar builder makes it.</summary>
        internal static DroneBuildView DronePrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<DroneBuildView>(DronePrefabPath);
            return prefab ? prefab : throw new System.IO.FileNotFoundException("Run FlyZone/Build/Hangar Scene first.", DronePrefabPath);
        }

        // The drone with every part of the catalog on its mounts, hidden until a build shows them.
        static DroneBuildView Drone(PartDefinition[] parts)
        {
            var drone = new GameObject("Drone").transform;
            drone.localScale = Vector3.one * .001f;

            var bySlot = parts.ToDictionary(p => p.data.slot);
            var catalog = Catalog.Parse(CatalogAsset().text, gameNames: true);
            var mounts = new List<PartMount>();
            int n = 0;
            var arms = new Dictionary<string, int>();
            foreach (var (slot, level, at, turn, anchor) in Layout())
            {
                arms.TryGetValue(slot, out int arm);
                arms[slot] = arm + 1;
                var fpv = Fpv(slot, arm);
                var part = bySlot[slot].data;
                var mount = new GameObject($"Mount_{slot}_{n++}").transform;
                mount.SetParent(drone, false);
                mount.localPosition = at;
                // Seen from above, the front-left and rear-right rotors (arms 1 and 3) turn clockwise, as PX4 numbers them.
                bool clockwise = slot == "propeller" && arm % 2 == 1;
                var (visual, top) = Visual(mount, "Visual", part, turn, anchor, clockwise);
                // Every other part of the slot is built by the same model code, with its own look.
                var variants = catalog.Parts
                    .Where(p => p.Slot == slot && p.Id != part.id && slot != "frame" && !PartScale.IsStackBoard(p))
                    .Select(p =>
                    {
                        // No published size, and the model does not know it either: scaled as the mass suggests.
                        float scale = HasSize(p) || HangarPartModels.HasOwnModels(slot) || HangarPartModels.StatorSize(p).HasValue ? 1 : PartScale.Of(p, catalog.Parts.First(q => q.Id == part.id)).x;
                        var (own, ownTop) = Visual(mount, "Visual_" + p.Id, Data(p), turn, anchor, clockwise, scale);
                        // A power module without ESC outputs goes with a 4-in-1 ESC: forward, so its battery lead stays clear of it.
                        var shift = slot == "powerBoard" && p.EscOutputs == 0 ? new Vector3(0, 0, -PowerModuleForward) : Vector3.zero;
                        return new PartVariant { partId = p.Id, visual = own, topMm = ownTop, shift = shift };
                    })
                    // Every frame has its own model, at real size; an FPV frame also has its own places for the parts.
                    .Concat(catalog.Parts
                        .Where(p => slot == "frame" && p.Slot == "frame" && p.Id != part.id)
                        .Select(p =>
                        {
                            bool flat = HangarPartModels.IsFpvFrame(p.Id);
                            var levels = flat ? new FrameLevels { arm = SourceOneSpec.DeckTop } : HangarPartModels.SpecOf(p.Id)?.Levels;
                            if (levels == null) return null; // no model yet: the reference frame at its wheelbase
                            var (own, ownTop) = Visual(mount, "Visual_" + p.Id, Data(p), turn, anchor);
                            return new PartVariant { partId = p.Id, visual = own, topMm = ownTop, fpvLayout = flat, levels = levels };
                        }).Where(v => v != null))
                    .ToArray();
                foreach (var v in variants) v.visual.SetActive(false);
                mounts.Add(new PartMount
                {
                    slot = slot, mount = mount, visual = visual, basePosition = at, level = level, referenceId = part.id, variants = variants,
                    topMm = top, hasFpvPosition = fpv.HasValue, fpvPosition = fpv?.at ?? Vector3.zero,
                    fpvRotation = fpv?.turn ?? Quaternion.identity, fpvSitsOn = fpv?.sitsOn ?? false,
                    hiddenOnFpv = mount.GetComponentsInChildren<Transform>(true)
                        .Where(t => t.name == HangarPartModels.CameraBracketName).Select(t => t.gameObject).ToArray(),
                });
            }
            // Each propeller sits on the motor at the end of its arm.
            foreach (var prop in mounts.Where(m => m.slot == "propeller"))
                prop.restsOn = mounts.FindIndex(m => m.slot == "motor" &&
                    Vector2.Distance(new Vector2(m.basePosition.x, m.basePosition.z), new Vector2(prop.basePosition.x, prop.basePosition.z)) < 1);
            // A 4-in-1 ESC is one board on the bottom plate, between the plates, behind the FPV camera, its
            // leads to the rear (on a small frame the camera reaches back towards the middle).
            var board = catalog.Parts.FirstOrDefault(PartScale.IsStackBoard);
            if (board != null)
            {
                var mount = new GameObject($"Mount_esc_{n++}_stack").transform;
                mount.SetParent(drone, false);
                var at = new Vector3(0, Zd550.inner, StackZ);
                mount.localPosition = at;
                var data = Data(board);
                data.slot = HangarPartModels.EscStackModel;
                var (visual, top) = Visual(mount, "Visual", data, Quaternion.Euler(0, 180, 0), Anchor.Sit);
                mounts.Add(new PartMount
                {
                    slot = "esc", mount = mount, visual = visual, basePosition = at, level = MountLevel.Inner, referenceId = board.Id, topMm = top, stack = true,
                    hasFpvPosition = true, fpvPosition = new Vector3(0, SourceOneSpec.DeckTop, FpvStackZ),
                });
            }

            var motors = mounts.Where(m => m.slot == "motor").ToArray();
            var singles = mounts.Where(m => m.slot == "esc" && !m.stack).ToArray();
            var stack = mounts.FirstOrDefault(m => m.stack);
            // Each motor to the ESC on its own arm.
            foreach (var motor in motors)
                HangarPartModels.WireArm(motor, singles.OrderBy(e => Vector3.Angle(Flat(e.basePosition), Flat(motor.basePosition))).First(), stack);
            static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

            foreach (var glow in drone.GetComponentsInChildren<LightGlow>(true)) glow.enabled = false; // the flying drone switches them on
            var built = drone.gameObject.AddComponent<DroneBuildView>();
            built.Configure(CatalogAsset(), mounts.ToArray(), Zd550);
            Renderer[] Of(string slot, System.Func<Renderer, bool> which) => mounts.Where(m => m.slot == slot)
                .SelectMany(m => m.mount.GetComponentsInChildren<Renderer>(true)).Where(which).ToArray();
            built.ConfigureLook(Of("frame", HangarPartModels.TakesFrameColour),
                Of("propeller", r => r.name == "Blade" || r.name == "Hub"), Of("frame", r => r.name == HangarPartModels.FrontLightName));
            return built;
        }

        // Builds a part's model on a mount: centred on its body (wires and other accessories left out, so a
        // motor stands on its pad however its leads run), resting on (Sit) or hanging from (Hang) the mount.
        // Returns the model and the top of its body above the mount, in millimetres.
        static (GameObject visual, float topMm) Visual(Transform mount, string name, PartDefinitionData part, Quaternion turn, Anchor anchor, bool clockwise = false, float scale = 1)
        {
            var visual = new GameObject(name).transform;
            visual.SetParent(mount, false);
            visual.localRotation = part.slot == "lidar" ? HangarPartModels.LidarTurn(part.dimensionsMm) : turn;
            var model = part.slot == "motor" || part.slot == "esc"
                ? HangarPartModels.Unwired(visual, part) : HangarPartModels.BuildRaw(visual, part, clockwise);
            model.localScale *= scale;
            var body = HangarPartModels.WorldBounds(model, envelopeOnly: true);
            // A propeller rests on its hub, not on the tip of a pitched blade.
            var hub = model.Find("Hub");
            var whole = hub != null ? hub.GetComponent<Renderer>().bounds : HangarPartModels.WorldBounds(model);
            if (hub != null) body = whole; // three blades do not balance around the axis as a box does
            // A camera hangs in its two side screws, however long its lens is.
            if (part.slot == "camera") body.center = new Vector3(body.center.x, body.center.y, model.GetComponentInChildren<ScrewHole>().transform.position.z);
            // A stack board stands on its bolts, whatever sticks out at its edge.
            var bolts = part.slot == "flightController" || part.slot == HangarPartModels.EscStackModel ? model.GetComponentsInChildren<ScrewHole>() : new ScrewHole[0];
            if (bolts.Length == 4) body.center = bolts.Aggregate(Vector3.zero, (sum, b) => sum + b.transform.position / 4);
            var target = mount.position;
            if (anchor != Anchor.Origin)
                model.position += new Vector3(target.x - body.center.x,
                    target.y - (anchor == Anchor.Sit ? whole.min.y : whole.max.y), target.z - body.center.z);
            float top = mount.InverseTransformPoint(HangarPartModels.WorldBounds(model, envelopeOnly: true).max).y;
            if (part.slot == "lidar") HangarPartModels.LidarBracket(visual, model, part.dimensionsMm, LidarDrop);
            if (part.slot == "companionComputer") HangarPartModels.Hanger(visual, model);
            if (part.slot == "gimbalCamera") HangarPartModels.GimbalHanger(visual, model, -HangarPartModels.RailHalfLength - mount.localPosition.z);
            return (visual.gameObject, top);
        }

        static bool HasSize(Part p) => p.LengthMm.HasValue || p.WidthMm.HasValue || p.HeightMm.HasValue;

        internal static PartDefinitionData Data(Part p) => new PartDefinitionData
        {
            slot = p.Slot, id = p.Id, displayName = p.Name,
            dimensionsMm = new Dimensions
            {
                length = new Measurement(p.LengthMm), width = new Measurement(p.WidthMm), height = new Measurement(p.HeightMm),
            },
        };

        /// <summary>Copies the parts catalog into Assets so the player can read it; a test keeps the copy in step.</summary>
        internal static TextAsset CatalogAsset()
        {
            var source = File.ReadAllText(CatalogSourcePath);
            if (!File.Exists(CatalogAssetPath) || File.ReadAllText(CatalogAssetPath) != source)
            {
                File.WriteAllText(CatalogAssetPath, source);
                AssetDatabase.ImportAsset(CatalogAssetPath);
            }
            return AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogAssetPath);
        }
    }
}
