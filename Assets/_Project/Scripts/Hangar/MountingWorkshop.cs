using System;
using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Stands;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.Hangar.Cameras
{
    /// <summary>
    /// Puts the parts on by hand. A part chosen at its shelf flies to the bench and is mounted there and then: it comes to its
    /// place, is turned or picked the right way round, and its screws go in while the learner holds the key. Parts that came
    /// on some other way (or whose work was left half done) are mounted one after another, in building order, when the
    /// learner next comes to the bench. Shows what <see cref="MountingJob"/> decides. Looks and lesson only: the build
    /// itself already holds the parts, so leaving early or skipping never loses one.
    /// </summary>
    public sealed class MountingWorkshop : MonoBehaviour
    {
        internal const string Accessories = "Accessories"; // HangarPartModels.AccessoriesName: wires, straps, brackets
        internal const string Fasteners = "Fasteners";     // HangarPartModels.FastenersName: screws and nuts in their holes
        const float ShaftMm = 8, ThreadMm = 4;
        const float CarryToM = .42f; // above the table: over the drone
        const float HoverMm = 26, StartMm = 110, LiftMm = 160, MoveMmPerSecond = 260, TurnDegreesPerSecond = 420;
        // The farthest a screw or nut is turned along its thread; a longer screw has gone in a little by hand.
        const float MaxRunMm = 18;

        [SerializeField] HangarCameraController controller;
        [SerializeField] AssemblyBench bench;
        [SerializeField, Tooltip("The close-up camera, aimed at the place being worked on.")] CinemachineCamera focusCamera;
        [SerializeField, Tooltip("The bench's normal view.")] CinemachineCamera benchView;
        [SerializeField] HangarCameraSettings settings;
        [SerializeField] WorkshopTools tools;
        [SerializeField] WorkshopSound sound;
        [SerializeField, Tooltip("Shines along the close-up: the underside of the drone is dark otherwise.")] Light headlamp;

        internal readonly BenchFocusQueue queue = new BenchFocusQueue();
        readonly List<string> waiting = new List<string>();
        readonly Dictionary<Transform, (Vector3 at, Quaternion turn)> home = new Dictionary<Transform, (Vector3, Quaternion)>();
        readonly Dictionary<Transform, Vector3> strapSize = new Dictionary<Transform, Vector3>();
        readonly List<(Transform blade, Vector3 at, Vector3 size, float middle)> blades = new List<(Transform, Vector3, Vector3, float)>();
        readonly List<GameObject> loose = new List<GameObject>(); // tools and screws of the current place
        readonly List<Renderer> lid = new List<Renderer>(); // the frame's top plate while it is off
        readonly List<Transform> fasteners = new List<Transform>();
        readonly List<GameObject> tightened = new List<GameObject>(); // screws without a place in a model: they stay until the work ends
        readonly List<GameObject> drawn = new List<GameObject>(); // the model's own screws and nuts, hidden for now
        readonly List<GameObject> covered = new List<GameObject>(); // its nuts, hidden while its bolts already show
        readonly List<float> lengths = new List<float>();
        readonly List<float> runs = new List<float>();
        readonly List<(Vector3 at, Vector3 axis)> points = new List<(Vector3, Vector3)>();

        /// <summary>Where the current fasteners go, in drone millimetres, and which way they come from.</summary>
        internal IReadOnlyList<(Vector3 at, Vector3 axis)> Points => points;
        /// <summary>How long the shaft of each screw is, in the same order.</summary>
        internal IReadOnlyList<float> Lengths => lengths;
        /// <summary>
        /// How far each fastener turns along its thread, in the same order: a screw from where its tip enters the hole, a
        /// nut from the end of the bolt or shaft it goes on. Nothing turns in the air.
        /// </summary>
        internal IReadOnlyList<float> Runs => runs;
        /// <summary>The screws or nuts of the current place, in the same order.</summary>
        internal IReadOnlyList<Transform> FastenerModels => fasteners;

        PartMount[] places = Array.Empty<PartMount>();
        Transform drone, tool, arrow;
        GameObject stand;
        Vector3 droneHome, coming;
        float offset, yaw, ticked, startOffset;
        bool setOut; // the screws or nuts of the current place are out
        PropellerSwing swing; // null for all other parts
        int shownPlace = -1;
        MountStage shownStage;
        Vector3 cameraAt;
        /// <summary>Where the mounting camera is going (world), for tests.</summary>
        internal Vector3 CameraTarget => cameraAt;
        // The lowest the mounting camera goes, above the table top (m).
        internal const float CameraAboveTable = .05f;
        Quaternion cameraTurn;
        float cameraView, cameraDistance, lampLevel;
        ShelfPart carrying;
        float showing; // seconds the part is still held up before it is carried
        bool cameraSet;

        /// <summary>The work in hand, or null.</summary>
        public MountingJob Job { get; private set; }
        public bool Active => Job != null;
        /// <summary>Parts still waiting after this one.</summary>
        public int Waiting => waiting.Count;
        /// <summary>Set while the on-screen button is held down; the same as holding Space.</summary>
        public bool HoldButton { get; set; }

        /// <summary>Raised when the work starts, moves on or ends.</summary>
        public event Action Changed;

        public void Configure(HangarCameraController cameras, AssemblyBench target, CinemachineCamera focus, CinemachineCamera view,
            HangarCameraSettings config, WorkshopTools toolbox, WorkshopSound noises, Light lamp = null)
        {
            controller = cameras;
            bench = target;
            focusCamera = focus;
            benchView = view;
            settings = config;
            tools = toolbox;
            sound = noises;
            headlamp = lamp;
        }

        void OnEnable()
        {
            if (bench)
            {
                bench.Installed += queue.Add;
                bench.BeforeApply += OnBuildChanged;
            }
            if (!controller) return;
            controller.ViewChanged += OnView;
            controller.PartPicked += Pick;
            controller.Busy = () => Active || Flying;
        }

        void OnDisable()
        {
            if (bench)
            {
                bench.Installed -= queue.Add;
                bench.BeforeApply -= OnBuildChanged;
            }
            if (controller)
            {
                controller.ViewChanged -= OnView;
                controller.PartPicked -= Pick;
                controller.Busy = null;
            }
            Stop();
        }

        /// <summary>The chosen part is on its way to the bench: until it is there nothing else can be chosen.</summary>
        bool Flying => carrying && carrying.Carried;

        /// <summary>The part that was chosen and has not reached the bench yet, or null.</summary>
        public ShelfPart Chosen => carrying;

        void OnView(Parts.PartDefinition _)
        {
            // Carry clears the shelf choice before ShowBench. A part still chosen here was left behind by the learner.
            if (!controller.AtBench || controller.ChosenPart) GiveUp();
            if (!controller.AtBench) Stop();
            else if (!Active && !carrying) Begin(queue.Take());
        }

        /// <summary>
        /// Takes a part off its shelf: it comes forward if it is not in front of the eye yet, flies to the bench, and there it
        /// is mounted at once. Until it flies another choice replaces it (and choosing it again sends it on its way without
        /// waiting); while it flies, or while a part is being mounted, choices are not taken.
        /// </summary>
        public void Pick(ShelfPart part)
        {
            if (Active || Flying || !part || part.Taken || bench.Build[part.Slot] == part.Id ||
                !bench.Build.CanMount(part.Slot, part.Id)) return;
            if (part == carrying)
            {
                showing = 0;
                Present(0);
                return;
            }
            carrying = part;
            // Looked at already (under the pointer, or its row in the card): it goes as soon as it is in front.
            showing = controller && !part.Held ? settings.showSeconds : 0;
            if (controller) controller.Present(part);
            Present(0);
        }

        /// <summary>Holds the chosen part up until it is right in front and has been seen, then sends it to the bench.</summary>
        internal void Present(float dt)
        {
            if (!carrying || carrying.Carried) return;
            if (controller && carrying.Forward < 1) return;
            showing -= dt;
            if (showing <= 0) Carry();
        }

        void Carry()
        {
            showing = 0;
            if (controller)
            {
                controller.Present(null);
                controller.ShowBench();
            }
            carrying.Carry(bench.transform.TransformPoint(Vector3.up * (bench.RestHeight + CarryToM)), settings.carrySeconds, Arrived);
        }

        void GiveUp()
        {
            if (!carrying) return;
            var part = carrying;
            carrying = null;
            showing = 0;
            if (controller) controller.Present(null);
            if (part.Carried) part.Return(settings.carrySeconds);
        }

        void Arrived()
        {
            var part = carrying;
            carrying = null;
            if (!bench.Install(part.Slot, part.Id)) return;
            if (controller && !controller.AtBench || Active) return; // it waits for the next visit to the bench
            // What was chosen goes on now. Parts still waiting from before are on the drone already; M practises them again.
            queue.Take();
            Begin(new[] { part.Slot });
        }

        // Stop restores the old poses and queues unfinished work. Drop anything that just came off
        // before the bench seats the new parts and queues the replacement.
        void OnBuildChanged()
        {
            GiveUp();
            if (Active) Stop();
            foreach (var part in bench.Build.LastRemoved) queue.Remove(part.Slot);
        }

        /// <summary>Starts mounting these slots' parts, in building order. The frame lies on the bench already.</summary>
        internal void Begin(IEnumerable<string> slots)
        {
            waiting.Clear();
            waiting.AddRange(AssemblyGuide.InOrder(slots.Where(s => s != "frame" && bench.Build.Part(s) != null && bench.PartMounts(s).Length > 0)));
            if (waiting.Count == 0) return;
            // A cased flight controller brings its vibration damper, which goes on first (#194).
            int controller = waiting.IndexOf("flightController");
            if (controller >= 0 && Mounts("flightController").Any(m => DroneBuildView.Damper(m) != null)) waiting.Insert(controller, AssemblyGuide.Damper);
            // The power board's insulating tape goes on the plate first, by hand (#199).
            int board = waiting.IndexOf("powerBoard");
            if (board >= 0 && Mounts("powerBoard").Any(m => DroneBuildView.Insulation(m) != null)) waiting.Insert(board, AssemblyGuide.Insulation);

            drone = bench.Mounts[0].mount.parent;
            droneHome = drone.localPosition;
            if (bench.FpvLayout)
            {
                // A flat frame lies on its arms: it goes on a stand, so its screws can be reached from below.
                drone.localPosition += Vector3.up * (LiftMm / 1000);
                stand = WorkshopTools.Take(tools ? tools.stand : null, drone)?.gameObject;
            }
            foreach (var slot in waiting)
                foreach (var m in Mounts(slot))
                {
                    home[m.mount] = (m.mount.localPosition, m.mount.localRotation);
                    m.mount.gameObject.SetActive(false);
                }
            NextJob();
        }

        IEnumerable<PartMount> Mounts(string slot) => bench.Mounts.Where(m => m.slot == OnMount(slot) && m.Shows);

        // The damper is part of the flight controller's model, the insulating tape part of the power board's: on their mounts.
        static string OnMount(string slot) => slot == AssemblyGuide.Damper ? "flightController" : slot == AssemblyGuide.Insulation ? "powerBoard" : slot;

        bool DamperJob => Job != null && Job.Step.Slot == AssemblyGuide.Damper;
        bool InsulationJob => Job != null && Job.Step.Slot == AssemblyGuide.Insulation;
        // A layer that goes on in a job of its own before the part that sits on it: the damper or the tape.
        bool UnderJob => DamperJob || InsulationJob;

        static bool InDamper(Component c)
        {
            for (var t = c.transform; t; t = t.parent)
                if (t.name == DroneBuildView.DamperName) return true;
            return false;
        }

        void NextJob()
        {
            EndPlace();
            foreach (var m in places) PutHome(m.mount); // also the ones skipped
            Job = null;
            while (waiting.Count > 0 && Job == null)
            {
                string slot = waiting[0];
                waiting.RemoveAt(0);
                // Their models are hidden, not gone: these are the mounts that were seen when the work began.
                places = bench.Mounts.Where(m => m.slot == OnMount(slot) && home.ContainsKey(m.mount)).ToArray();
                var step = AssemblyGuide.Step(slot, OnBolts(slot), slot == "propeller" && places.Any(m => Holes(m.mount).Count() > 1));
                if (places.Length == 0 || step == null) continue;
                var mounts = places;
                Job = new MountingJob(step, mounts.Length, i => TurnsClockwise(mounts[i]), () => UnityEngine.Random.Range(1, 4), freeFirst: true);
                Job.Changed += OnJob;
            }
            if (Job == null)
            {
                Stop();
                return;
            }
            shownPlace = -1;
            OnJob();
        }

        // Small boards stand on the stack's bolts: a 4-in-1 ESC and a flight controller that has the holes for them. A power
        // board with holes is screwed onto spacers; a power module without them is pressed onto its pad of tape.
        bool OnBolts(string slot) => slot == "esc" ? places.Any(m => m.stack)
            : (slot == "flightController" || slot == "powerBoard") && places.Any(m => Holes(m.mount).Any(h => !InDamper(h)));

        // Seen from above, the front-left and rear-right motors turn clockwise (front is -Z, so left is +X).
        internal static bool TurnsClockwise(PartMount m) => m.basePosition.x * m.basePosition.z < 0;

        void OnJob()
        {
            if (Job.Stage == MountStage.Finished)
            {
                NextJob();
                return;
            }
            bool newPlace = shownPlace != Job.Place;
            bool newStage = newPlace || shownStage != Job.Stage;
            if (newPlace)
            {
                if (shownPlace >= 0) sound?.PlayClick();
                EndPlace();
                StartPlace();
            }
            else if (!newStage && Job.Stage == MountStage.Fasten) sound?.PlayClick();
            if (newStage && !newPlace)
            {
                if (Job.Stage == MountStage.Fasten)
                {
                    // A pressed part goes in as it comes down. Screws and nuts wait until the part is down and turned
                    // as it goes: before that, they would turn in the air.
                    setOut = false;
                    if (Job.Step.Fixing == Fixing.Press) SetOut();
                }
                // The first propeller may go either way: its motor shows its turning only once it is picked.
                if (Job.Stage == MountStage.Choose && Job.Flipped.HasValue || Job.Stage == MountStage.Fasten && Job.Step.Handed && !arrow)
                    ShowTurningDirection();
                if (Job.Stage == MountStage.Explain)
                {
                    sound?.PlayClick();
                    if (tool) tool.gameObject.SetActive(false);
                    SwapFasteners();
                }
            }
            if (Job.WrongChoice) sound?.PlayWrong();
            // The first propeller decided which way the motors turn: the others are drawn for that pattern.
            if (Job.Step.Handed && Job.Flipped is bool flipped && bench.PropsOut != flipped) bench.PropsOut = flipped;
            shownPlace = Job.Place;
            shownStage = Job.Stage;
            ticked = 0;
            if (newStage || InsulationJob) Aim(); // the tape moves from beside the drone onto the plate
            Changed?.Invoke();
        }

        // ---- one place ----

        PartMount Here => places[Mathf.Min(Job.Place, places.Length - 1)];

        bool FromBelow => Job.Step.FromBelow && !Here.stack || Here.level == MountLevel.Hang && !(bench.FpvLayout && Here.slot == "battery");

        // The way the part comes from. A motor stands on its arm although its screws come from below. What nearly reaches
        // the table slides in from the front or the rear, as on a real rail.
        Vector3 WayIn()
        {
            if (!FromBelow || Here.slot == "motor") return Vector3.up;
            float table = drone.InverseTransformPoint(drone.parent.TransformPoint(Vector3.up * bench.RestHeight)).y;
            startOffset = Mathf.Min(StartMm, Box(Here, body: false).min.y - table - 4);
            if (startOffset >= 40) return Vector3.down;
            startOffset = StartMm;
            return home[Here.mount].at.z < 0 ? Vector3.back : Vector3.forward;
        }

        void StartPlace()
        {
            setOut = false;
            Here.mount.gameObject.SetActive(true);
            (Here.mount.localPosition, Here.mount.localRotation) = home[Here.mount];
            startOffset = StartMm;
            coming = WayIn();
            // Tape is not brought: it is unrolled where it lies.
            if (Job.Step.Fixing == Fixing.Tape) startOffset = 0;
            if (Job.Step.Arrow)
            {
                // Shows where the front of the drone is.
                var box = Box(Here, body: true);
                Place(tools ? tools.frontArrow : null, new Vector3(box.center.x, box.min.y + 1, box.center.z - Mathf.Max(box.extents.x, box.extents.z) - 24), Quaternion.identity);
            }
            OpenLid(UnderLid(Here));
            StartDamper();
            if (InsulationJob) MeasureTape();
            HideDrawnFasteners();
            offset = startOffset;
            yaw = Job.QuarterTurns * 90;
            foreach (var strap in Here.mount.GetComponentsInChildren<Transform>().Where(t => t.name == "Strap"))
                strapSize[strap] = strap.localScale;
            StartSwing();
            Pose();
        }

        // ---- a propeller, which comes in two turning directions ----

        void StartSwing()
        {
            if (!Job.Step.Handed) return;
            float angle = 0;
            foreach (var mesh in Here.mount.GetComponentsInChildren<MeshFilter>().Where(m => m.name == "Blade"))
            {
                var blade = mesh.transform;
                var middle = mesh.sharedMesh.bounds.center;
                blades.Add((blade, blade.localPosition, blade.localScale, middle.y * blade.localScale.y));
                // In the mount's own axes, as the model for this place is drawn.
                var at = Here.mount.InverseTransformPoint(blade.TransformPoint(middle));
                angle = Mathf.Atan2(at.x, at.z) * Mathf.Rad2Deg;
            }
            swing = new PropellerSwing(TurnsClockwise(Here) ? angle : -angle, blades.Count);
        }

        // What the learner picked, right or wrong; null before that.
        bool? Picked => Job.Stage switch
        {
            MountStage.Bring => null,
            MountStage.Choose => Job.WrongChoice ? !Job.Clockwise : (bool?)null,
            _ => Job.Clockwise,
        };

        // Flat blades keep their height on the hub.
        void PoseBlades(float twist)
        {
            foreach (var (blade, at, size, middle) in blades)
            {
                if (!blade) continue;
                blade.localScale = new Vector3(size.x, size.y * twist, size.z);
                blade.localPosition = at + Vector3.up * (middle * (1 - twist));
            }
        }

        void EndSwing()
        {
            PoseBlades(1);
            blades.Clear();
            swing = null;
        }

        // ---- the vibration damper (#194), and the same way the insulating tape under a power board (#199) ----

        Transform damper, liner;
        (Vector3 at, Quaternion turn) damperLocal, damperWorld;
        Vector3 damperScale;
        readonly List<GameObject> besideDamper = new List<GameObject>();

        // The damper goes on alone, the controller hidden; then it stays on the frame while the controller comes down onto its tape.
        void StartDamper()
        {
            damper = DroneBuildView.Damper(Here) ?? DroneBuildView.Insulation(Here);
            if (!damper) return;
            liner = damper.Find(DroneBuildView.LinerName);
            damperLocal = (damper.localPosition, damper.localRotation);
            damperWorld = (damper.position, damper.rotation);
            damperScale = damper.localScale;
            if (UnderJob)
            {
                for (var t = damper; t && t != Here.mount; t = t.parent)
                    foreach (Transform other in t.parent)
                        if (other != t && other.gameObject.activeSelf)
                        {
                            other.gameObject.SetActive(false);
                            besideDamper.Add(other.gameObject);
                        }
                if (liner) liner.gameObject.SetActive(true);
            }
        }

        // The controller's turn: the damper does not move with it, and its liner is peeled off once the controller is above it.
        void HoldDamper()
        {
            if (!damper || UnderJob) return;
            damper.SetPositionAndRotation(damperWorld.at, damperWorld.turn);
            if (liner && liner.gameObject.activeSelf && Job.Stage != MountStage.Bring) liner.gameObject.SetActive(false);
        }

        void EndDamper()
        {
            foreach (var o in besideDamper)
                if (o) o.SetActive(true);
            besideDamper.Clear();
            if (damper)
            {
                (damper.localPosition, damper.localRotation) = damperLocal;
                damper.localScale = damperScale;
            }
            // Left on only between the damper's work and the controller's.
            if (liner && !(DamperJob && Job.Stage >= MountStage.Explain && waiting.FirstOrDefault() == "flightController")) liner.gameObject.SetActive(false);
            damper = liner = null;
        }

        // ---- the insulating tape (#199) ----

        Transform roll, scissors;
        float tapeHalf, tapeWide, tapeTop; // the strip's mesh: half its length (x), its width (z) and its top
        float tapeThick; // the strip's thickness, in drone millimetres
        // The scissors against the roll's width, and how far the pivot stays off the strip's near edge (scissor mm).
        const float ScissorSize = 1.3f, ScissorClear = 6;
        Vector3 tapeSide;                  // from the strip's place on the plate to where it is pulled and cut, beside the drone (drone mm)
        Bounds tapeSideBox, tapePlateBox;  // for the camera, in drone millimetres: the strip and roll beside the drone; the plate

        const float TapeGap = 30, TapeLift = 20, TapeArc = 25; // mm: clear of the plate, above it, and the arc it is carried on

        void MeasureTape()
        {
            var mesh = damper ? damper.GetComponentInChildren<MeshFilter>(true) : null;
            var size = mesh && mesh.sharedMesh ? mesh.sharedMesh.bounds.size : new Vector3(60, .3f, 50);
            (tapeHalf, tapeWide, tapeTop) = (size.x / 2, size.z, size.y);
            if (!damper)
            {
                tapeSideBox = tapePlateBox = new Bounds(Here.mount.localPosition, Vector3.one * 60);
                return;
            }
            tapeThick = drone.InverseTransformVector(damper.TransformVector(new Vector3(0, size.y, 0))).magnitude;
            // Along the strip's length, out past the frame's plates: the learner pulls and cuts it there, clear of the drone.
            var rest = drone.InverseTransformPoint(damper.parent.TransformPoint(damperLocal.at));
            var turn = Quaternion.Inverse(drone.rotation) * damper.parent.rotation * damperLocal.turn;
            var along = Vector3.ProjectOnPlane(turn * Vector3.right, Vector3.up);
            along = along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.right;
            float half = tapeHalf * damperScale.x * drone.InverseTransformVector(damper.parent.TransformVector(Vector3.right)).magnitude;
            float reach = half;
            foreach (var r in bench.Mounts.Where(m => m.slot == "frame").SelectMany(m => m.mount.GetComponentsInChildren<Renderer>()))
            {
                if (!r.name.Contains("Plate")) continue;
                var b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    reach = Mathf.Max(reach, Vector3.Dot(drone.InverseTransformPoint(corner) - rest, along));
                }
            }
            tapeSide = along * (reach + TapeGap + half) + Vector3.up * TapeLift;
            tapePlateBox = new Bounds(rest, new Vector3(1, 0, 1) * (2 * half + 20) + Vector3.up * 10);
            // The strip, the tail and the roll drawn out past it.
            tapeSideBox = new Bounds(rest + tapeSide + along * WorkshopTools.TapeRollDiameter * .8f, Vector3.zero);
            tapeSideBox.Encapsulate(new Bounds(rest + tapeSide, new Vector3(1, 0, 1) * (2 * half)));
            tapeSideBox.Encapsulate(rest + tapeSide + along * (half + WorkshopTools.TapeRollDiameter * 1.8f) + Vector3.up * WorkshopTools.TapeRollDiameter);
            tapeSideBox.Expand(new Vector3(10, 10, 10));
        }

        /// <summary>What the camera looks at: the strip beside the drone, both places while it is carried, then the plate.</summary>
        Bounds TapeFocus()
        {
            if (Job.Stage > MountStage.Fasten) return tapePlateBox;
            if (Job.Stage < MountStage.Fasten || Job.Fastener < 2) return tapeSideBox;
            var both = tapeSideBox;
            both.Encapsulate(tapePlateBox);
            return both;
        }

        void SetOutTape()
        {
            roll = Place(tools ? tools.tapeRoll : null, Vector3.zero, Quaternion.identity);
            scissors = Place(tools ? tools.scissors : null, Vector3.zero, Quaternion.identity);
            PoseTape();
        }

        /// <summary>How much of the strip is off the roll (0 to 1).</summary>
        internal float TapePulled => !InsulationJob ? 1 : Job.Stage < MountStage.Fasten ? 0
            : Job.Stage > MountStage.Fasten || Job.Fastener > 0 ? 1 : Job.Progress;

        /// <summary>How far the strip still is from its place on the plate: 1 beside the drone, 0 laid on.</summary>
        internal float TapeAway => !InsulationJob || Job.Stage > MountStage.Fasten ? 0
            : Job.Stage < MountStage.Fasten || Job.Fastener < 2 ? 1 : 1 - Mathf.SmoothStep(0, 1, Job.Progress);

        // Beside the drone the strip grows from its inner end as the roll is drawn outwards; the roll is drawn on a little
        // more, with a tail of tape under it, and the scissors close on that tail. Then the strip is carried onto the plate.
        void PoseTape()
        {
            if (!damper) return;
            int fastener = Job.Stage == MountStage.Fasten ? Job.Fastener : Job.Stage < MountStage.Fasten ? 0 : 3;
            bool cutting = fastener == 1;
            var turn = Quaternion.Inverse(drone.rotation) * damper.rotation;
            float unit = drone.InverseTransformVector(damper.parent.TransformVector(Vector3.right)).magnitude; // drone mm per damper-parent unit
            float full = 2 * tapeHalf * damperScale.x * unit, tail = cutting ? WorkshopTools.TapeRollDiameter * 1.2f : 0;
            float length = Mathf.Max(.002f, TapePulled + tail / Mathf.Max(full, 1e-4f));
            float away = TapeAway;
            var lift = tapeSide * away + Vector3.up * (TapeArc * Mathf.Sin(Mathf.PI * away));
            damper.localScale = Vector3.Scale(damperScale, new Vector3(length, 1, 1));
            damper.localPosition = damperLocal.at + damperLocal.turn * new Vector3((length - 1) * tapeHalf * damperScale.x, 0, 0)
                + damper.parent.InverseTransformVector(drone.TransformVector(lift));
            var end = drone.InverseTransformPoint(damper.TransformPoint(new Vector3(tapeHalf, tapeTop, 0)));
            float wide = drone.InverseTransformVector(damper.TransformVector(new Vector3(0, 0, tapeWide))).magnitude;
            if (roll)
            {
                // Put down once the strip is cut.
                roll.gameObject.SetActive(fastener < 2);
                roll.localPosition = end;
                roll.localRotation = turn;
                roll.localScale = new Vector3(1, 1, wide / WorkshopTools.TapeRollWidth);
                float travelled = full * length;
                if (roll.Find("Spin") is Transform spin)
                    spin.localRotation = Quaternion.Euler(0, 0, -travelled / (WorkshopTools.TapeRollDiameter / 2) * Mathf.Rad2Deg);
            }
            if (scissors)
            {
                // Across the strip where it is cut off the tail: the pivot just off its near edge, the blades past its far edge,
                // the tape in the gap between them. They open, then close as the learner holds; the rings spread as they open.
                scissors.gameObject.SetActive(cutting);
                float size = ScissorSize * wide / WorkshopTools.TapeRollWidth;
                scissors.localScale = Vector3.one * size;
                scissors.localPosition = end + turn * new Vector3(-tail, -WorkshopTools.ScissorGap * size - tapeThick / 2, -wide / 2 - ScissorClear * size);
                scissors.localRotation = turn;
                float open = cutting ? Mathf.Lerp(22, 0, Job.Progress) : 22;
                if (scissors.Find("BladeA") is Transform a) a.localRotation = Quaternion.Euler(0, -open, 0);
                if (scissors.Find("BladeB") is Transform b) b.localRotation = Quaternion.Euler(0, open, 0);
            }
        }

        // ---- the top plate ----

        // Boards between the plates go in before the top plate closes the frame.
        bool UnderLid(PartMount m) => bench.FpvLayout ? m.stack || m.slot == "flightController" || m.slot == "receiver" || m.slot == "camera" || m.slot == "powerBoard" : m.level == MountLevel.Inner;
        bool OnLid(PartMount m) => bench.FpvLayout ? m.fpvSitsOn : m.level == MountLevel.Top;

        /// <summary>Takes the frame's top plate off, with everything that stands on it, or puts it back.</summary>
        void OpenLid(bool open)
        {
            foreach (var r in lid)
                if (r) r.enabled = true;
            lid.Clear();
            if (!open) return;
            var frame = bench.Mounts.First(m => m.slot == "frame").mount.GetComponentsInChildren<Renderer>();
            var plate = frame.FirstOrDefault(r => r.name == "TopPlate");
            if (!plate) return;
            var over = plate.bounds;
            foreach (var r in frame)
            {
                var b = r.bounds;
                if (r != plate && (b.min.y < over.min.y - .0005f || b.min.x < over.min.x - .002f || b.max.x > over.max.x + .002f ||
                                   b.min.z < over.min.z - .002f || b.max.z > over.max.z + .002f)) continue;
                Hide(r);
            }
            // A finished drone: the battery and the other parts on the plate are put aside with it.
            foreach (var m in bench.Mounts.Where(m => m.slot != "frame" && m != Here && m.Shows && (OnLid(m) || m.restsOn >= 0 && OnLid(bench.Mounts[m.restsOn]))))
                foreach (var r in m.mount.GetComponentsInChildren<Renderer>()) Hide(r);

            void Hide(Renderer shown)
            {
                if (!shown.enabled) return;
                shown.enabled = false;
                lid.Add(shown);
            }
        }

        internal bool LidOpen => lid.Count > 0;

        // The screws just tightened become those of the model. A motor's have no place in one, because how long they are
        // depends on the frame: they stay where they are until the work ends.
        void SwapFasteners()
        {
            bool has = drawn.Count > 0;
            ShowDrawnFasteners();
            for (int i = 0; i < fasteners.Count; i++)
                if (has) fasteners[i].gameObject.SetActive(false);
                else if (Job.Step.Fixing == Fixing.Screws && loose.Remove(fasteners[i].gameObject))
                {
                    fasteners[i].localPosition = points[i].at;
                    tightened.Add(fasteners[i].gameObject);
                }
        }

        void EndPlace()
        {
            if (Job != null && shownPlace >= 0 && shownPlace < Job.Place) SwapFasteners();
            ShowDrawnFasteners();
            foreach (var o in loose) Remove(o);
            loose.Clear();
            foreach (var one in fasteners)
                if (one && one.name == "Bullet") one.localPosition = Vector3.zero;
            fasteners.Clear();
            points.Clear();
            lengths.Clear();
            runs.Clear();
            tool = arrow = roll = scissors = null;
            EndDamper();
            EndSwing();
            foreach (var pair in strapSize)
                if (pair.Key) pair.Key.localScale = pair.Value;
            strapSize.Clear();
            if (shownPlace < 0 || places.Length == 0) return;
            for (int i = 0; i <= shownPlace && i < places.Length; i++) PutHome(places[i].mount);
        }

        void PutHome(Transform mount)
        {
            if (!mount || !home.TryGetValue(mount, out var pose)) return;
            mount.gameObject.SetActive(true);
            mount.localScale = bench.MountScale(mount);
            (mount.localPosition, mount.localRotation) = pose;
        }

        Transform Place(GameObject template, Vector3 at, Quaternion turn)
        {
            var made = WorkshopTools.Take(template, drone);
            if (!made) return null;
            made.localPosition = at;
            made.localRotation = turn;
            loose.Add(made.gameObject);
            return made;
        }

        static void Remove(GameObject o)
        {
            if (!o) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        void ShowTurningDirection()
        {
            var at = home[Here.mount].at;
            arrow = Place(tools ? tools.turnArrow : null, new Vector3(at.x, at.y + 3, at.z), Quaternion.identity);
            if (!arrow) return;
            // Just around the motor's bell. The template turns clockwise seen from above; its mirror image the other way.
            float size = Here.restsOn >= 0 ? Mathf.Clamp((Box(bench.Mounts[Here.restsOn], body: true).extents.x + 5) / 24, .6f, 1.5f) : 1;
            arrow.localScale = new Vector3(Job.Clockwise ? size : -size, size, size);
        }

        /// <summary>
        /// Where the fasteners of the current place go, in drone millimetres, each with the way it comes from. The models
        /// know: their <see cref="ScrewHole"/>s are where their meshes have the holes. A motor's screws press on the frame's
        /// motor pad, an FPV camera's on the frame's camera plates.
        /// </summary>
        internal void FindPoints()
        {
            points.Clear();
            lengths.Clear();
            runs.Clear();
            // Measured in its place, not where it still hovers.
            (Here.mount.localPosition, Here.mount.localRotation) = home[Here.mount];
            // The damper's screws in its job; none of them in the controller's.
            var own = Holes(Here.mount).Where(h => InDamper(h) == DamperJob).ToArray();
            string through = "Hole_" + Here.slot;
            var onFrame = Holes(bench.Mounts.First(m => m.slot == "frame").mount).Where(h => h.name == through).ToArray();
            // Through the frame into the thread, or else into the part's own holes.
            var threads = own.Where(h => h.name == through).ToArray();
            if (onFrame.Length == 0 || Here.slot != "motor" && threads.Length == 0) onFrame = null;
            foreach (var hole in onFrame != null && threads.Length > 0 ? threads : own.Where(h => h.name != through))
            {
                var at = drone.InverseTransformPoint(hole.transform.position);
                var axis = drone.InverseTransformDirection(hole.transform.up);
                float length = ShaftMm;
                if (onFrame != null)
                {
                    var seat = onFrame.Select(h => h.Nearest(drone, at)).OrderBy(p => (p - at).sqrMagnitude).First();
                    // Through the pad and as deep into the part as the thread goes.
                    length = Mathf.Abs(Vector3.Dot(seat - at, axis)) + ThreadMm;
                    at = seat;
                }
                points.Add((at, axis));
                lengths.Add(length);
                runs.Add(Job.Step.Fixing == Fixing.Nuts ? ThreadOut(at, axis) : Mathf.Min(length, MaxRunMm));
            }
            if (points.Count != 4) return;
            // Four are tightened crosswise: the second is the one opposite the first.
            int across = Enumerable.Range(1, 3).OrderByDescending(i => (points[i].at - points[0].at).sqrMagnitude).First();
            (points[1], points[across]) = (points[across], points[1]);
            (lengths[1], lengths[across]) = (lengths[across], lengths[1]);
            (runs[1], runs[across]) = (runs[across], runs[1]);
        }

        /// <summary>
        /// How far the bolt or shaft a nut goes on stands out of its seat (drone mm): a stack's bolt through the board, the
        /// motor's shaft through the propeller. The nut starts there. Where nothing stands out, it is only tightened.
        /// </summary>
        float ThreadOut(Vector3 at, Vector3 axis)
        {
            float top = 0;
            var near = Here.restsOn >= 0 ? new[] { Here.mount, bench.Mounts[Here.restsOn].mount } : new[] { Here.mount };
            foreach (var mount in near)
                foreach (var mesh in mount.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mesh.name != "Bolt" && mesh.name != "Shaft" || !mesh.sharedMesh || !Shows(mesh.transform, mount)) continue;
                    var box = mesh.sharedMesh.bounds;
                    var centre = drone.InverseTransformPoint(mesh.transform.TransformPoint(box.center));
                    if (Vector3.ProjectOnPlane(centre - at, axis).magnitude > 2.5f) continue; // another hole's
                    for (int c = 0; c < 8; c++)
                    {
                        var corner = box.center + Vector3.Scale(box.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1));
                        top = Mathf.Max(top, Vector3.Dot(drone.InverseTransformPoint(mesh.transform.TransformPoint(corner)) - at, axis));
                    }
                }
            return Mathf.Min(top, MaxRunMm);
        }

        // Part of the model that shows on the mount, counting the screws and nuts that wait to be put in.
        static bool Shows(Transform t, Transform mount)
        {
            for (; t && t != mount; t = t.parent)
                if (!t.gameObject.activeSelf && t.name != Fasteners) return false;
            return true;
        }

        /// <summary>The holes of the model that shows on a mount, also while the mount itself is hidden.</summary>
        internal static IEnumerable<ScrewHole> Holes(Transform mount) => mount.GetComponentsInChildren<ScrewHole>(true).Where(h =>
        {
            for (var t = h.transform; t != mount; t = t.parent)
                if (!t.gameObject.activeSelf) return false;
            return true;
        });

        // The templates are an M3 screw and an M5 propeller nut; a stack's nuts are M3, a small camera's screws M2.
        float Size => Job.Step.Fixing == Fixing.Nuts && Here.slot != "propeller" ? .62f : Here.slot == "camera" ? .6f : 1;

        // The screws and nuts in the part's own model appear when the learner has put them in.
        void HideDrawnFasteners()
        {
            foreach (var group in Here.mount.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject))
                if (group.name == Fasteners && group.activeSelf && (DamperJob || !damper || !InDamper(group.transform)))
                {
                    group.SetActive(false);
                    drawn.Add(group);
                }
        }

        void ShowDrawnFasteners()
        {
            foreach (var group in drawn)
                if (group) group.SetActive(true);
            drawn.Clear();
            foreach (var nut in covered)
                if (nut) nut.SetActive(true);
            covered.Clear();
        }

        // A stack's bolts stand out of the board once it is down, so that its nuts have something to go on.
        void ShowBolts()
        {
            foreach (var group in drawn)
            {
                if (!group || !group.transform.Cast<Transform>().Any(t => t.name == "Bolt")) continue;
                foreach (Transform t in group.transform)
                    if (t.name != "Bolt" && t.gameObject.activeSelf)
                    {
                        t.gameObject.SetActive(false);
                        covered.Add(t.gameObject);
                    }
                group.SetActive(true);
            }
        }

        void SetOutFasteners()
        {
            // A propeller's motor keeps showing which way it turns.
            if (arrow && !Job.Step.Handed) arrow.gameObject.SetActive(false);
            if (Job.Step.Fixing == Fixing.Tape)
            {
                SetOutTape();
                return;
            }
            if (Job.Step.Fixing == Fixing.Nuts) ShowBolts();
            FindPoints();
            Pose();
            var fixing = Job.Step.Fixing;
            if (fixing == Fixing.Plug)
            {
                // Slide the actual bullets along the motor leads. A tool copy would show two plugs per wire.
                foreach (var hole in Holes(Here.mount))
                    if (hole.transform.Find("Bullet") is Transform plug) fasteners.Add(plug);
                return;
            }
            if (!tools || points.Count == 0) return;
            foreach (var (at, axis) in points)
            {
                var one = Place(fixing == Fixing.Screws ? tools.screw : tools.nut, at, Quaternion.identity);
                if (!one) continue;
                one.localScale = Vector3.one * Size;
                var shaft = fixing == Fixing.Screws ? one.Find("Shaft") : null;
                if (shaft)
                {
                    float length = lengths[fasteners.Count] / Size;
                    shaft.localScale = new Vector3(1, length / ShaftMm, 1);
                    shaft.localPosition = Vector3.down * length;
                }
                fasteners.Add(one);
            }
            tool = Place(fixing == Fixing.Screws ? tools.hexDriver : tools.nutDriver, Vector3.zero, Quaternion.identity);
            if (tool) tool.localScale = Vector3.one * Size;
        }

        // ---- every frame ----

        void Update()
        {
            Present(Time.deltaTime);
            if (!Core.Menus.GameHasInput) return;
            var keys = Keyboard.current;
            if (!Active)
            {
                if (keys == null) return;
                // The bench panel offers the next part in every view, so its key works in every view too.
                if (keys.pKey.wasPressedThisFrame) ShowNextPart();
                else if (keys.mKey.wasPressedThisFrame) Rebuild();
                return;
            }
            bool hold = HoldButton;
            if (keys != null)
            {
                hold |= keys.spaceKey.isPressed;
                if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame ||
                    Job.Stage == MountStage.Explain && keys.spaceKey.wasPressedThisFrame) Job.Finish();
                else if (keys.rKey.wasPressedThisFrame) Turn();
                else if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) Choose(true);
                else if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) Choose(false);
            }
            if (Active) Step(Time.deltaTime, hold);
        }

        /// <summary>The slot to fill next, in building order, or null when nothing needed is missing (P goes there).</summary>
        public string NextSlot => AssemblyGuide.Next(s => bench.Build.Part(s) != null, bench.Build.NeedsPowerBoard);

        public void ShowNextPart()
        {
            if (NextSlot is string slot) controller.ShowPart(slot);
        }

        /// <summary>Anything on the frame to practise with?</summary>
        public bool CanRebuild => AssemblyGuide.Order.Any(s => s != "frame" && bench.Build.Part(s) != null);

        /// <summary>Takes the drone apart on the bench and mounts every part again, for practice (M). The build stays.</summary>
        public void Rebuild()
        {
            if (Active || !CanRebuild || !controller.AtBench) return;
            queue.Take();
            Begin(AssemblyGuide.Order);
        }

        /// <summary>Turns the part by a quarter (R).</summary>
        public void Turn()
        {
            if (Active && Job.Turn()) sound?.PlayTick();
        }

        /// <summary>Picks a propeller (1 clockwise, 2 counter-clockwise).</summary>
        public void Choose(bool clockwise)
        {
            if (Active) Job.Choose(clockwise);
        }

        /// <summary>Goes on after the explanation, or puts the whole part on at once (Enter).</summary>
        public void Continue()
        {
            if (Active) Job.Finish();
        }

        internal void Step(float dt, bool hold)
        {
            var job = Job;
            bool fastening = job.Stage == MountStage.Fasten && hold;
            float before = job.Progress;
            job.Tick(dt, hold && (job.Stage != MountStage.Fasten || setOut));
            if (Job == null) return;
            if (fastening && Job.Stage == MountStage.Fasten && Job.Step.Fixing != Fixing.Press)
            {
                // The ratchet clicks as the tool turns.
                ticked += Mathf.Max(0, Job.Progress - before);
                if (ticked > .16f)
                {
                    ticked = 0;
                    sound?.PlayTick();
                }
            }
            swing?.Step(Picked, dt);
            float was = offset;
            offset = Mathf.MoveTowards(offset, TargetOffset(), MoveMmPerSecond * dt);
            if (was > 0 && offset <= 0) sound?.PlayThud();
            yaw = Mathf.MoveTowardsAngle(yaw, Job.QuarterTurns * 90, TurnDegreesPerSecond * dt);
            Pose();
            if (Job.Stage == MountStage.Fasten && !setOut && Settled) SetOut();
            MoveFasteners();
            if (arrow) arrow.localRotation = Quaternion.Euler(0, arrow.localEulerAngles.y + (Job.Clockwise ? 90 : -90) * dt, 0);
            MoveCamera(dt);
        }

        // The part is down on its place and turned the way it goes.
        bool Settled => offset <= 0 && Mathf.Abs(Mathf.DeltaAngle(yaw, Job.QuarterTurns * 90)) < .01f;

        void SetOut()
        {
            SetOutFasteners();
            setOut = true;
        }

        float TargetOffset() => Job.Stage switch
        {
            MountStage.Bring => Mathf.Lerp(startOffset, Mathf.Min(HoverMm, startOffset), Mathf.SmoothStep(0, 1, Job.Brought)),
            MountStage.Turn or MountStage.Choose => Mathf.Min(HoverMm, startOffset),
            // A propeller turns the picked way before it comes down.
            MountStage.Fasten when swing != null && !swing.Arrived => Mathf.Min(HoverMm, startOffset),
            MountStage.Fasten when Job.Step.Fixing == Fixing.Press => 5 * (1 - Job.Progress),
            _ => 0,
        };

        void Pose()
        {
            var (at, turn) = home[Here.mount];
            Here.mount.localPosition = at + coming * offset;
            Here.mount.localRotation = turn * Quaternion.Euler(0, swing?.Yaw ?? yaw, 0);
            // The model at each place is the one for its motor as drawn; the propeller of the other hand is its mirror image.
            Here.mount.localScale = swing == null ? bench.MountScale(Here.mount) : new Vector3(swing.Clockwise == TurnsClockwise(Here) ? 1 : -1, 1, 1);
            if (swing != null) PoseBlades(swing.Twist);
            HoldDamper();
            if (InsulationJob) PoseTape();
            // A strap is wide until it is pulled tight.
            int i = 0;
            foreach (var pair in strapSize)
            {
                float tight = Job.Stage >= MountStage.Explain || i < Job.Fastener ? 1 : i == Job.Fastener && Job.Stage == MountStage.Fasten ? Job.Progress : 0;
                // The band lies in its own x and z; y is its width along the battery.
                float wide = Mathf.Lerp(1.2f, 1, tight);
                pair.Key.localScale = Vector3.Scale(pair.Value, new Vector3(wide, 1, wide));
                i++;
            }
        }

        void MoveFasteners()
        {
            if (Job.Stage != MountStage.Fasten && Job.Stage != MountStage.Explain) return;
            for (int i = 0; i < fasteners.Count && i < points.Count; i++)
            {
                float done = i < Job.Fastener || Job.Stage == MountStage.Explain ? 1 : i == Job.Fastener ? Job.Progress : 0;
                if (Job.Step.Fixing == Fixing.Plug)
                {
                    fasteners[i].localPosition = Vector3.up * (6 * (1 - done));
                    continue;
                }
                var (at, axis) = points[i];
                float spin = done * 1080;
                // It turns only while it is on its thread: from where that begins down to its seat.
                fasteners[i].localPosition = at + axis * (runs[i] * (1 - done));
                fasteners[i].localRotation = Quaternion.FromToRotation(Vector3.up, axis) * Quaternion.Euler(0, spin, 0);
                if (i == Job.Fastener && tool)
                    tool.SetLocalPositionAndRotation(fasteners[i].localPosition, fasteners[i].localRotation);
            }
        }

        // ---- camera ----

        void Aim()
        {
            if (!benchView) return;
            var box = InsulationJob ? TapeFocus() : Box(Here, body: true);
            var (at, _) = home[Here.mount];
            box.center += at - Here.mount.localPosition; // where the part will be, not where it hovers
            // At a propeller the hub and the motor matter; its blades reach out of the picture.
            if (Here.slot == "propeller") box = new Bounds(at, Vector3.one * 62);
            // At a single ESC the wires towards the motor do.
            if (Job.Step.Fixing == Fixing.Plug) box = new Bounds(box.center + Vector3.ProjectOnPlane(at, Vector3.up).normalized * 30, Vector3.one * 58);
            bool below = FromBelow && (Job.Stage == MountStage.Fasten || Here.slot != "motor");
            float pitch = below ? (Job.Step.Fixing == Fixing.Plug ? -24 : -14) : Job.Step.Arrow || Job.Stage == MountStage.Choose ? 48 : 24;
            float turn = benchView.transform.eulerAngles.y;
            if (Job.Places > 1)
            {
                // Out at an arm: look in from outside, so that the frame is behind the part.
                var inwards = drone.TransformDirection(-Vector3.ProjectOnPlane(at, Vector3.up));
                turn = Quaternion.LookRotation(inwards).eulerAngles.y + 24;
            }
            else if (below && Here.slot == "battery") turn -= 50; // past the gimbal, onto the straps
            // Under the rear half (LiDAR, companion computer): from behind, where the gimbal at the front is not in the way.
            else if (below && at.z > 0) turn += 180;
            else if (bench.FpvLayout && Here.slot == "receiver") (turn, pitch) = (turn + 75, 42); // from the side, between the camera and the stack
            cameraTurn = Quaternion.Euler(pitch, turn, 0);
            lampLevel = below ? 2.2f : .2f;
            var world = new Bounds(drone.TransformPoint(box.center), box.size * drone.lossyScale.x);
            var output = Camera.main;
            float aspect = output ? output.aspect : 16f / 9f;
            float half = BenchFocusMath.HalfHeight(world, cameraTurn, aspect, settings.focusPadding, settings.focusMinSize, settings.focusMaxSize);
            // From below: near enough to look in under the frame without the table in the way.
            cameraDistance = below ? Mathf.Max(.3f, world.extents.magnitude + .12f)
                : Mathf.Max(BenchFocusMath.Distance(half, BenchFocusMath.FieldOfView), world.extents.magnitude + .12f);
            cameraView = BenchFocusMath.FieldOfViewAt(half, cameraDistance);
            cameraAt = world.center - cameraTurn * Vector3.forward * cameraDistance
                // The card covers the bottom of the picture.
                - cameraTurn * Vector3.up * (half * .3f);
            // Never under the table (a tall gimbal hangs close to it, #192): rise to just above it and look up at the part.
            float floor = bench.transform.TransformPoint(0, bench.RestHeight, 0).y + CameraAboveTable;
            if (cameraAt.y < floor)
            {
                cameraAt.y = floor;
                cameraTurn = Quaternion.LookRotation(world.center - cameraTurn * Vector3.up * (half * .3f) - cameraAt);
            }
            if (!focusCamera) return;
            if (focusCamera.Priority <= 0) cameraSet = false; // the first time the brain blends in from the bench view
            focusCamera.Priority = 20;
            if (!cameraSet) MoveCamera(float.PositiveInfinity);
            cameraSet = true;
        }

        void MoveCamera(float dt)
        {
            if (!focusCamera) return;
            float k = 1 - Mathf.Exp(-dt * 5);
            var t = focusCamera.transform;
            t.SetPositionAndRotation(Vector3.Lerp(t.position, cameraAt, k), Quaternion.Slerp(t.rotation, cameraTurn, k));
            var lens = benchView.Lens;
            lens.FieldOfView = Mathf.Lerp(dt > 1000 ? cameraView : focusCamera.Lens.FieldOfView, cameraView, k);
            focusCamera.Lens = lens;
            if (!headlamp) return;
            headlamp.enabled = true;
            // A spot light fades with the square of the distance; the level is what reaches the part, not the garage behind it.
            headlamp.intensity = Mathf.Lerp(dt > 1000 ? 0 : headlamp.intensity, lampLevel * cameraDistance * cameraDistance, k);
            headlamp.range = cameraDistance * 2.5f;
            headlamp.transform.SetPositionAndRotation(t.position + t.up * (cameraDistance * .2f), t.rotation * Quaternion.Euler(11, 0, 0));
        }

        // ---- the end ----

        /// <summary>Puts everything where it belongs and gives the bench back. Parts not mounted yet are offered next time.</summary>
        internal void Stop()
        {
            if (!Active && home.Count == 0) return;
            if (Job != null)
            {
                Job.Changed -= OnJob;
                if (Job.Stage < MountStage.Explain) queue.Add(OnMount(Job.Step.Slot));
            }
            foreach (var slot in waiting.Where(s => s != AssemblyGuide.Damper && s != AssemblyGuide.Insulation)) queue.Add(slot);
            waiting.Clear();
            EndPlace();
            Job = null;
            foreach (var mount in home.Keys.ToArray()) PutHome(mount);
            home.Clear();
            OpenLid(false);
            Remove(stand);
            stand = null;
            if (drone) drone.localPosition = droneHome;
            foreach (var o in tightened) Remove(o);
            tightened.Clear();
            places = Array.Empty<PartMount>();
            shownPlace = -1;
            HoldButton = false;
            if (focusCamera) focusCamera.Priority = 0;
            if (headlamp) headlamp.enabled = false;
            Changed?.Invoke();
        }

        // ---- measuring, in drone millimetres ----

        Bounds Box(PartMount m, bool body)
        {
            Bounds? all = null;
            foreach (var r in m.mount.GetComponentsInChildren<Renderer>())
                if (!body || !IsAccessory(r.transform, m.mount)) all = Join(all, r);
            return all ?? new Bounds(m.mount.localPosition, Vector3.one * 10);
        }

        Bounds Join(Bounds? sofar, Renderer r)
        {
            // The drone stands straight on the bench, so boxes keep their axes.
            var b = new Bounds(drone.InverseTransformPoint(r.bounds.center), r.bounds.size / drone.lossyScale.x);
            if (sofar is Bounds all)
            {
                all.Encapsulate(b);
                return all;
            }
            return b;
        }

        static bool IsAccessory(Transform t, Transform root)
        {
            for (; t && t != root; t = t.parent)
                if (t.name == Accessories) return true;
            return false;
        }
    }
}
