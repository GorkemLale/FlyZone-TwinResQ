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
    /// Puts the parts on by hand. Parts are chosen at the stands; when the learner comes to the bench, the new ones are
    /// mounted one after another, in building order: the part comes to its place, is turned or picked the right way round,
    /// and its screws go in while the learner holds the key. Shows what <see cref="MountingJob"/> decides. Looks and lesson
    /// only: the build itself already holds the parts, so leaving early or skipping never loses one.
    /// </summary>
    public sealed class MountingWorkshop : MonoBehaviour
    {
        internal const string Accessories = "Accessories"; // HangarPartModels.AccessoriesName: wires, straps, brackets
        const float CarryToM = .42f; // above the table: over the drone
        const float HoverMm = 26, StartMm = 110, LiftMm = 160, ScrewOutMm = 12, MoveMmPerSecond = 260, TurnDegreesPerSecond = 420;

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
        readonly List<GameObject> loose = new List<GameObject>(); // tools and screws of the current place
        readonly List<Renderer> lid = new List<Renderer>(); // the frame's top plate while it is off
        readonly List<Transform> fasteners = new List<Transform>();
        readonly List<(Vector3 at, Vector3 axis)> points = new List<(Vector3, Vector3)>();

        /// <summary>Where the current fasteners go, in drone millimetres, and which way they come from.</summary>
        internal IReadOnlyList<(Vector3 at, Vector3 axis)> Points => points;

        PartMount[] places = Array.Empty<PartMount>();
        Transform drone, tool, arrow;
        GameObject stand;
        Vector3 droneHome, coming;
        float offset, yaw, ticked, startOffset;
        int shownPlace = -1;
        MountStage shownStage;
        Vector3 cameraAt;
        Quaternion cameraTurn;
        float cameraView, cameraDistance, lampLevel;
        ShelfPart carrying;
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
                bench.Changed += OnBuildChanged;
            }
            if (!controller) return;
            controller.ViewChanged += OnView;
            controller.PartPicked += Pick;
            controller.Busy = () => Active || carrying;
        }

        void OnDisable()
        {
            if (bench)
            {
                bench.Installed -= queue.Add;
                bench.Changed -= OnBuildChanged;
            }
            if (controller)
            {
                controller.ViewChanged -= OnView;
                controller.PartPicked -= Pick;
                controller.Busy = null;
            }
            Stop();
        }

        void OnView(Parts.PartDefinition _)
        {
            if (!controller.AtBench) Stop();
            else if (!Active && !carrying) Begin(queue.Take());
        }

        /// <summary>Takes a part off its shelf: it is carried to the bench, and there the work on it starts.</summary>
        public void Pick(ShelfPart part)
        {
            if (carrying || Active || !part || part.Taken) return;
            carrying = part;
            if (controller) controller.ShowBench();
            part.Carry(bench.transform.TransformPoint(Vector3.up * (bench.RestHeight + CarryToM)), settings.carrySeconds, Arrived);
        }

        void Arrived()
        {
            var part = carrying;
            carrying = null;
            bench.Install(part.Slot, part.Id);
            if ((!controller || controller.AtBench) && !Active) Begin(queue.Take());
        }

        // A part changed while its old one was being mounted: the build decides, so start over.
        void OnBuildChanged()
        {
            if (Active) Stop();
        }

        /// <summary>Starts mounting these slots' parts, in building order. The frame lies on the bench already.</summary>
        internal void Begin(IEnumerable<string> slots)
        {
            waiting.Clear();
            waiting.AddRange(AssemblyGuide.InOrder(slots.Where(s => s != "frame" && bench.Build.Part(s) != null && bench.PartMounts(s).Length > 0)));
            if (waiting.Count == 0) return;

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

        IEnumerable<PartMount> Mounts(string slot) => bench.Mounts.Where(m => m.slot == slot && m.Shows);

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
                places = bench.Mounts.Where(m => m.slot == slot && home.ContainsKey(m.mount)).ToArray();
                var step = AssemblyGuide.Step(slot, OnBolts(slot));
                if (places.Length == 0 || step == null) continue;
                var mounts = places;
                Job = new MountingJob(step, mounts.Length, i => TurnsClockwise(mounts[i]), () => UnityEngine.Random.Range(1, 4));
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

        // Small boards stand on the stack's bolts: a 4-in-1 ESC anywhere, the flight controller on an FPV frame.
        bool OnBolts(string slot) => slot == "esc" ? places.Any(m => m.stack) : slot == "flightController" && bench.FpvLayout;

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
                if (Job.Stage == MountStage.Fasten) SetOutFasteners();
                if (Job.Stage == MountStage.Choose) ShowTurningDirection();
                if (Job.Stage == MountStage.Explain)
                {
                    sound?.PlayClick();
                    if (tool) tool.gameObject.SetActive(false);
                }
            }
            if (Job.WrongChoice) sound?.PlayWrong();
            shownPlace = Job.Place;
            shownStage = Job.Stage;
            ticked = 0;
            if (newStage) Aim();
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
            Here.mount.gameObject.SetActive(true);
            (Here.mount.localPosition, Here.mount.localRotation) = home[Here.mount];
            startOffset = StartMm;
            coming = WayIn();
            if (Job.Step.Arrow)
            {
                // Shows where the front of the drone is.
                var box = Box(Here, body: true);
                Place(tools ? tools.frontArrow : null, new Vector3(box.center.x, box.min.y + 1, box.center.z - Mathf.Max(box.extents.x, box.extents.z) - 24), Quaternion.identity);
            }
            OpenLid(UnderLid(Here));
            offset = startOffset;
            yaw = Job.QuarterTurns * 90;
            foreach (var strap in Here.mount.GetComponentsInChildren<Transform>().Where(t => t.name == "Strap"))
                strapSize[strap] = strap.localScale;
            Pose();
        }

        // ---- the top plate ----

        // Boards between the plates go in before the top plate closes the frame.
        bool UnderLid(PartMount m) => bench.FpvLayout ? m.stack || m.slot == "flightController" || m.slot == "receiver" || m.slot == "camera" : m.level == MountLevel.Inner;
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

        void EndPlace()
        {
            foreach (var o in loose) Remove(o);
            loose.Clear();
            fasteners.Clear();
            points.Clear();
            tool = arrow = null;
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
            mount.localScale = Vector3.one;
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

        /// <summary>Where the fasteners of the current place go, in drone millimetres, each with the way it comes from.</summary>
        internal void FindPoints()
        {
            points.Clear();
            var (at, turn) = home[Here.mount];
            // Measured in its place, not where it still hovers.
            (Here.mount.localPosition, Here.mount.localRotation) = (at, turn);
            var body = Box(Here, body: true);
            int count = Job.Step.Fasteners;
            switch (Job.Step.Fixing)
            {
                case Fixing.Screws when Here.slot == "motor":
                {
                    // Through the arm into the motor's base: on a tube frame the motor stands 11 mm above the arm's centre.
                    float under = bench.FpvLayout ? 0 : at.y - 22, radius = Mathf.Clamp(body.extents.x * .55f, 6, 10);
                    foreach (int i in new[] { 0, 2, 1, 3 }) // crosswise
                    {
                        float a = (45 + 90 * i) * Mathf.Deg2Rad;
                        points.Add((new Vector3(at.x + Mathf.Cos(a) * radius, under, at.z + Mathf.Sin(a) * radius), Vector3.down));
                    }
                    break;
                }
                case Fixing.Screws when Here.slot == "camera":
                    foreach (int side in new[] { 1, -1 })
                        points.Add((new Vector3(body.center.x + side * body.extents.x, body.center.y, body.center.z), Vector3.right * side));
                    break;
                case Fixing.Screws:
                case Fixing.Nuts when count == 4:
                {
                    var axis = FromBelow ? Vector3.down : Vector3.up;
                    float y = axis.y < 0 ? body.min.y : body.max.y, inset = 5.2f;
                    if (Here.slot == "esc" || Here.slot == "flightController")
                        // The 30.5 mm hole pattern of the stack.
                        body = new Bounds(new Vector3(at.x, body.center.y, at.z), new Vector3(30.5f + 2 * inset, body.size.y, 30.5f + 2 * inset));
                    if (axis.y > 0) y = Mathf.Min(y, body.center.y + 3);
                    foreach (var (x, z) in new[] { (1, 1), (-1, -1), (1, -1), (-1, 1) })
                        points.Add((new Vector3(body.center.x + x * (body.extents.x - inset), y, body.center.z + z * (body.extents.z - inset)), axis));
                    break;
                }
                case Fixing.Nuts:
                {
                    var hub = Named(Here, "Hub") ?? body;
                    points.Add((new Vector3(hub.center.x, hub.max.y, hub.center.z), Vector3.up));
                    break;
                }
                case Fixing.Plug:
                {
                    // The ends of the three motor wires, side by side, pointing outwards along the arm.
                    var wires = Named(Here, "MotorWire") ?? body;
                    var outwards = Vector3.ProjectOnPlane(at, Vector3.up).normalized;
                    var across = Vector3.Cross(Vector3.up, outwards);
                    float reach = Mathf.Abs(Vector3.Dot(wires.extents, new Vector3(Mathf.Abs(outwards.x), 0, Mathf.Abs(outwards.z)))) * .7f;
                    for (int i = 0; i < count; i++)
                        points.Add((wires.center + outwards * reach + across * (i - (count - 1) / 2f) * 7, outwards));
                    break;
                }
            }
        }

        // The templates are an M3 screw and an M5 propeller nut; a stack's nuts are M3, a small camera's screws M2.
        float Size => Job.Step.Fixing == Fixing.Nuts && Here.slot != "propeller" ? .62f : Here.slot == "camera" ? .7f : 1;

        void SetOutFasteners()
        {
            if (arrow) arrow.gameObject.SetActive(false);
            FindPoints();
            Pose();
            if (!tools || points.Count == 0) return;
            var fixing = Job.Step.Fixing;
            foreach (var (at, axis) in points)
            {
                var one = Place(fixing == Fixing.Screws ? tools.screw : fixing == Fixing.Plug ? tools.connector : tools.nut, at, Quaternion.identity);
                if (!one) continue;
                one.localScale = Vector3.one * Size;
                fasteners.Add(one);
            }
            if (fixing != Fixing.Plug) tool = Place(fixing == Fixing.Screws ? tools.hexDriver : tools.nutDriver, Vector3.zero, Quaternion.identity);
            if (tool) tool.localScale = Vector3.one * Size;
        }

        // ---- every frame ----

        void Update()
        {
            if (!Core.Menus.GameHasInput) return;
            var keys = Keyboard.current;
            if (!Active)
            {
                if (keys == null || !controller.AtBench) return;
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
        public string NextSlot => AssemblyGuide.Next(s => bench.Build.Part(s) != null);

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
            job.Tick(dt, hold);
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
            float was = offset;
            offset = Mathf.MoveTowards(offset, TargetOffset(), MoveMmPerSecond * dt);
            if (was > 0 && offset <= 0) sound?.PlayThud();
            yaw = Mathf.MoveTowardsAngle(yaw, Job.QuarterTurns * 90, TurnDegreesPerSecond * dt);
            Pose();
            MoveFasteners();
            if (arrow) arrow.localRotation = Quaternion.Euler(0, arrow.localEulerAngles.y + (Job.Clockwise ? 90 : -90) * dt, 0);
            MoveCamera(dt);
        }

        float TargetOffset() => Job.Stage switch
        {
            MountStage.Bring => Mathf.Lerp(startOffset, Mathf.Min(HoverMm, startOffset), Mathf.SmoothStep(0, 1, Job.Brought)),
            MountStage.Turn or MountStage.Choose => Mathf.Min(HoverMm, startOffset),
            MountStage.Fasten when Job.Step.Fixing == Fixing.Press => 5 * (1 - Job.Progress),
            _ => 0,
        };

        void Pose()
        {
            var (at, turn) = home[Here.mount];
            Here.mount.localPosition = at + coming * offset;
            Here.mount.localRotation = turn * Quaternion.Euler(0, yaw, 0);
            // The wrong propeller is the right one's mirror image.
            Here.mount.localScale = new Vector3(Job.WrongChoice ? -1 : 1, 1, 1);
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
                var (at, axis) = points[i];
                float spin = Job.Step.Fixing == Fixing.Plug ? 0 : done * 1080;
                fasteners[i].localPosition = at + axis * (ScrewOutMm * (1 - done));
                fasteners[i].localRotation = Quaternion.FromToRotation(Vector3.up, axis) * Quaternion.Euler(0, spin, 0);
                if (i == Job.Fastener && tool)
                    tool.SetLocalPositionAndRotation(fasteners[i].localPosition, fasteners[i].localRotation);
            }
        }

        // ---- camera ----

        void Aim()
        {
            if (!benchView) return;
            var box = Box(Here, body: true);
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
                if (Job.Stage < MountStage.Explain) queue.Add(Job.Step.Slot);
            }
            foreach (var slot in waiting) queue.Add(slot);
            waiting.Clear();
            EndPlace();
            Job = null;
            foreach (var mount in home.Keys.ToArray()) PutHome(mount);
            home.Clear();
            OpenLid(false);
            Remove(stand);
            stand = null;
            if (drone) drone.localPosition = droneHome;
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

        Bounds? Named(PartMount m, string name)
        {
            Bounds? all = null;
            foreach (var r in m.mount.GetComponentsInChildren<Renderer>())
                if (r.name == name) all = Join(all, r);
            return all;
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
