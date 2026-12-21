using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Drone;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    // Issue #171: every catalog LiDAR mounts below the body on a bracket, upside down for the 360° ones,
    // clear of the landing gear, battery, gimbal camera, companion computer and propellers, and off the ground.
    public sealed class LidarMountTests
    {
        readonly List<Object> created = new List<Object>();
        readonly List<string> problems = new List<string>();
        AssemblyBench bench;

        static readonly (string id, string motor, string prop)[] GearFrames =
        {
            ("readytosky-zd550", "tmotor-mn3508-kv380", "tmotor-p14x4-8-cf"),
            ("holybro-x500-v2", "tmotor-air2216-ii-kv920", "apc-10x4-5-mr"),
            ("holybro-s500-v2", "tmotor-air2216-ii-kv920", "apc-10x4-5-mr"),
            ("tarot-iron-man-650-tl65b01", "tmotor-mn4014-kv400", "tmotor-p14x4-8-cf"),
        };

        static readonly string[] Lidars = { "unitree-l2", "livox-mid-360", "benewake-tfmini-s" };
        static readonly string[] Gimbals = { "siyi-a8-mini", "siyi-zr10", "siyi-zr30" };
        static readonly string[] Companions = { "raspberry-pi-5", "nvidia-jetson-orin-nano-super", "modalai-voxl-2" };

        [SetUp]
        public void SetUp()
        {
            problems.Clear();
            bench = BenchFixture.Create(created);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        bool Put(string slot, string id) => bench.Build[slot] == id || bench.Install(slot, id);
        void Expect(bool ok, string what) { if (!ok) problems.Add(what); }
        void Report() => Assert.IsEmpty(problems, $"{problems.Count} problems:\n" + string.Join("\n", problems.Take(30)));

        Transform Drone => bench.Mounts[0].mount.parent;

        PartMount Shown(string slot) =>
            bench.Mounts.Single(m => m.slot == slot && m.mount.GetComponentsInChildren<Renderer>().Length > 0);

        IEnumerable<Bounds> AllBoxes(PartMount m) => m.mount.GetComponentsInChildren<Renderer>()
            .Select(r => new Bounds(Drone.InverseTransformPoint(r.bounds.center), r.bounds.size * 1000));

        Bounds[] FramePieces(params string[] names) => bench.Mounts.Single(m => m.slot == "frame").mount
            .GetComponentsInChildren<Renderer>()
            .Where(r => names.Contains(r.name))
            .Select(r => new Bounds(Drone.InverseTransformPoint(r.bounds.center), r.bounds.size * 1000))
            .ToArray();

        static bool Overlap(Bounds a, Bounds b, float tolerance = 1.5f) =>
            Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x) > tolerance &&
            Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y) > tolerance &&
            Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z) > tolerance;

        static bool Is360(string id) => id != "benewake-tfmini-s";

        [Test]
        public void EveryLidarHangsBelowTheBodyOnARailBracketAndClearsTheGroundOnEveryGearFrame()
        {
            foreach (var (frame, _, _) in GearFrames)
            foreach (var lidar in Lidars)
            {
                string label = $"{lidar} on {frame}";
                Expect(Put("frame", frame) && Put("lidar", lidar), $"{label}: install");
                var m = Shown("lidar");
                Expect(m.level == MountLevel.Hang, $"{label}: MountLevel.Hang");

                var bottomPlate = FramePieces("BottomPlate").Single();
                var skids = FramePieces("Skid");
                var rails = FramePieces("Rail");
                float ground = skids.Min(s => s.min.y);

                // Bracket sits on the payload rails.
                var bracket = m.mount.GetComponentsInChildren<Transform>(false)
                    .FirstOrDefault(t => t.name == HangarPartModels.RiserName);
                Expect(bracket != null, $"{label}: has bracket ({HangarPartModels.RiserName})");
                var clamps = m.mount.GetComponentsInChildren<Renderer>().Where(r => r.name == "RailClamp")
                    .Select(r => new Bounds(Drone.InverseTransformPoint(r.bounds.center), r.bounds.size * 1000)).ToArray();
                Expect(clamps.Length == 2, $"{label}: two rail clamps");
                foreach (var clamp in clamps)
                {
                    var rail = rails.OrderBy(r => Mathf.Abs(r.center.x - clamp.center.x)).First();
                    Expect(Mathf.Abs(clamp.center.x - rail.center.x) < 1f, $"{label}: clamp aligned with rail X");
                    Expect(Mathf.Abs(clamp.center.y - rail.center.y) < 1f, $"{label}: clamp aligned with rail Y");
                    Expect(clamp.min.z < rail.max.z && clamp.max.z > rail.min.z, $"{label}: clamp grips rail");
                }

                // Sensor hangs strictly below the body and in the right orientation.
                if (Is360(lidar))
                {
                    var housing = BenchFixture.Box(m, named: "Housing").Value;
                    var dome = BenchFixture.Box(m, named: "Window").Value;
                    Expect(housing.max.y < bottomPlate.min.y, $"{label}: housing below bottom plate");
                    Expect(dome.center.y < housing.center.y && dome.min.y < housing.min.y,
                        $"{label}: 360° dome is upside down below housing");
                }
                else
                {
                    var body = BenchFixture.Box(m, named: "Body").Value;
                    var lens = BenchFixture.Box(m, named: "Lens").Value;
                    Expect(body.max.y < bottomPlate.min.y, $"{label}: rangefinder below bottom plate");
                    Expect(lens.center.y < body.center.y && lens.min.y < body.min.y,
                        $"{label}: single-point rangefinder looks downward");
                    Expect(BenchFixture.Box(m, named: "RangefinderTab").HasValue,
                        $"{label}: rangefinder has mounting tab to bracket");
                }

                // Clears the ground when the drone stands on its skids.
                float lowest = AllBoxes(m).Min(b => b.min.y);
                Expect(bench.RestingSlot == null && bench.LiftMm == 0,
                    $"{label}: drone rests on {bench.RestingSlot} (lift {bench.LiftMm:0.0} mm)");
                Expect(lowest - ground > 50f, $"{label}: {lowest - ground:0.0} mm above ground");
            }
            Report();
        }

        [Test]
        public void EveryLidarClearsGearBatteryGimbalCompanionPropellersAndKeepsAClearView()
        {
            foreach (var (frame, motor, prop) in GearFrames)
            {
                Expect(Put("frame", frame) && Put("motor", motor) && Put("esc", "tmotor-air-40a") &&
                       Put("propeller", prop) && Put("battery", "tattu-10000mah-6s-25c") &&
                       Put("flightController", "holybro-pixhawk-6c") && Put("gnss", "holybro-m10-gps-v2"),
                    $"{frame}: base build");

                var gearBoxes = FramePieces("Leg", "LegMount", "LegTee", "Skid", "SkidFoam", "BottomPlate", "TopPlate");
                var legMeshes = bench.Mounts.Single(m => m.slot == "frame").mount
                    .GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Leg").ToArray();
                float propMinY = bench.Mounts.Where(m => m.slot == "propeller" && m.Shows)
                    .SelectMany(AllBoxes).Min(b => b.min.y);
                var batteryBoxes = AllBoxes(Shown("battery")).ToArray();
                float batteryBottom = batteryBoxes.Min(b => b.min.y);

                foreach (var lidar in Lidars)
                {
                    Expect(Put("lidar", lidar), $"{frame} {lidar}: install");
                    var lidarMount = Shown("lidar");
                    var lidarBoxes = AllBoxes(lidarMount).ToArray();
                    string tag = $"{lidar} on {frame}";

                    // Completely below the propeller discs.
                    Expect(lidarBoxes.Max(b => b.max.y) < propMinY, $"{tag}: below propeller discs");

                    // Clear of landing gear, plates and largest battery.
                    foreach (var a in lidarBoxes)
                    {
                        foreach (var g in gearBoxes)
                            Expect(!Overlap(a, g), $"{tag}: touches frame/gear");
                        foreach (var b in batteryBoxes)
                            Expect(!Overlap(a, b), $"{tag}: touches battery");
                    }

                    // Clear of every gimbal camera and every companion computer.
                    foreach (var gimbal in Gimbals)
                    {
                        Expect(Put("gimbalCamera", gimbal), $"{tag} {gimbal}");
                        var gimbalBoxes = AllBoxes(Shown("gimbalCamera")).ToArray();
                        if (lidarBoxes.Any(a => gimbalBoxes.Any(b => Overlap(a, b))))
                            problems.Add($"{tag}: touches gimbal {gimbal}");
                    }
                    foreach (var companion in Companions)
                    {
                        Expect(Put("companionComputer", companion), $"{tag} {companion}");
                        var compBoxes = AllBoxes(Shown("companionComputer")).ToArray();
                        if (lidarBoxes.Any(a => compBoxes.Any(b => Overlap(a, b))))
                            problems.Add($"{tag}: touches companion {companion}");
                    }

                    // Field of view checks.
                    if (Is360(lidar))
                    {
                        var dome = BenchFixture.Box(lidarMount, named: "Window").Value;
                        Expect(dome.max.y <= batteryBottom + 1f,
                            $"{tag}: dome top ({dome.max.y:0.0}) sits below battery bottom ({batteryBottom:0.0})");
                        int clear = 0, rearBlocked = 0;
                        const int rays = 72;
                        for (int i = 0; i < rays; i++)
                        {
                            float rad = i * (360f / rays) * Mathf.Deg2Rad;
                            var dir = new Vector3(Mathf.Sin(rad), 0, Mathf.Cos(rad));
                            bool hit = legMeshes.Any(f => HitsRay(Drone, f, dome.center, dir));
                            if (!hit) clear++;
                            else if (dir.z > .05f) rearBlocked++;
                        }
                        Expect(clear >= 58, $"{tag}: only {clear}/{rays} horizontal rays clear of legs");
                        Expect(rearBlocked == 0, $"{tag}: {rearBlocked} rear rays blocked by legs");
                    }
                    else
                    {
                        var lens = BenchFixture.Box(lidarMount, named: "Lens").Value;
                        var obstacles = bench.Mounts
                            .Where(m => m.Shows && (m.slot == "frame" || m.slot == "battery" || m.slot == "gimbalCamera" || m.slot == "companionComputer"))
                            .SelectMany(m => m.mount.GetComponentsInChildren<MeshFilter>())
                            .ToArray();
                        Expect(!obstacles.Any(f => HitsRay(Drone, f, lens.center, Vector3.down)),
                            $"{tag}: downward view blocked");
                    }
                }
            }
            Report();
        }

        [Test]
        public void FpvFrameHangsEveryLidarBelowTheBodyClearOfBatteryAndPropellers()
        {
            Expect(Put("frame", "tbs-source-one-v5") && Put("motor", "tmotor-velox-v2207-v3-kv1950") &&
                   Put("esc", "speedybee-bls-50a-4in1") && Put("propeller", "hqprop-ethix-s5-5x4x3") &&
                   Put("battery", "tattu-10000mah-6s-25c") && Put("gimbalCamera", "siyi-zr10") &&
                   Put("companionComputer", "nvidia-jetson-orin-nano-super"),
                "FPV build");

            var bottomPlate = FramePieces("BottomPlate").Single();
            var batteryBoxes = AllBoxes(Shown("battery")).ToArray();
            var gimbalBoxes = AllBoxes(Shown("gimbalCamera")).ToArray();
            var companionBoxes = AllBoxes(Shown("companionComputer")).ToArray();
            float propMinY = bench.Mounts.Where(m => m.slot == "propeller" && m.Shows)
                .SelectMany(AllBoxes).Min(b => b.min.y);

            foreach (var lidar in Lidars)
            {
                Expect(Put("lidar", lidar), $"FPV {lidar}");
                var m = Shown("lidar");
                var boxes = AllBoxes(m).ToArray();
                Expect(boxes.Max(b => b.max.y) < propMinY, $"FPV {lidar}: below propeller discs");
                Expect(!boxes.Any(a => batteryBoxes.Any(b => Overlap(a, b))), $"FPV {lidar}: clear of 10Ah battery");
                Expect(!boxes.Any(a => gimbalBoxes.Any(b => Overlap(a, b))), $"FPV {lidar}: clear of gimbal");
                Expect(!boxes.Any(a => companionBoxes.Any(b => Overlap(a, b))), $"FPV {lidar}: clear of companion");
                if (Is360(lidar))
                {
                    var housing = BenchFixture.Box(m, named: "Housing").Value;
                    var dome = BenchFixture.Box(m, named: "Window").Value;
                    Expect(housing.max.y < bottomPlate.min.y, $"FPV {lidar}: below bottom plate");
                    Expect(dome.center.y < housing.center.y, $"FPV {lidar}: upside down");
                }
                else
                {
                    var body = BenchFixture.Box(m, named: "Body").Value;
                    var lens = BenchFixture.Box(m, named: "Lens").Value;
                    Expect(body.max.y < bottomPlate.min.y, $"FPV {lidar}: below bottom plate");
                    Expect(lens.center.y < body.center.y, $"FPV {lidar}: lenses downward");
                }
            }
            Report();
        }

        [TestCase("unitree-l2")]
        [TestCase("livox-mid-360")]
        [TestCase("benewake-tfmini-s")]
        public void BenchWorkshopAndFlyingDroneShowTheLidarInTheSamePlace(string lidar)
        {
            var build = new Dictionary<string, string>
            {
                ["frame"] = "readytosky-zd550",
                ["motor"] = "tmotor-mn3508-kv380",
                ["esc"] = "tmotor-air-40a",
                ["propeller"] = "tmotor-p14x4-8-cf",
                ["battery"] = "tattu-10000mah-6s-25c",
                ["flightController"] = "holybro-pixhawk-6c",
                ["companionComputer"] = "modalai-voxl-2",
                ["gimbalCamera"] = "siyi-zr10",
                ["lidar"] = lidar,
            };
            foreach (var pair in build) Assert.IsTrue(Put(pair.Key, pair.Value), pair.Value);

            string piece = Is360(lidar) ? "Window" : "Lens";
            (Vector3 center, Vector3 mountPos) Measure(DroneBuildView view)
            {
                var frame = view.Mounts.Single(m => m.slot == "frame").mount;
                var m = view.Mounts.Single(x => x.slot == "lidar" && x.Shows);
                var r = m.mount.GetComponentsInChildren<Renderer>().First(x => x.name == piece);
                var worldCenter = r.transform.TransformPoint(r.localBounds.center);
                return (frame.InverseTransformPoint(worldCenter), frame.InverseTransformPoint(m.mount.position));
            }

            var benchView = bench.GetComponentInChildren<DroneBuildView>();
            var onBench = Measure(benchView);

            // Mounting workshop brings the LiDAR in cleanly without hitting the table and ends in the same pose.
            var toolsParent = new GameObject("Tools");
            created.Add(toolsParent);
            var workshopObj = new GameObject("Workshop");
            created.Add(workshopObj);
            var workshop = workshopObj.AddComponent<MountingWorkshop>();
            workshop.Configure(null, bench, null, null, null, HangarPartModels.Workshop(toolsParent.transform), null);
            float table = bench.transform.TransformPoint(Vector3.up * bench.RestHeight).y;
            workshop.Begin(new[] { "lidar" });
            for (int i = 0; workshop.Active && i < 2000; i++)
            {
                var m = bench.Mounts.Single(x => x.slot == "lidar");
                if (m.Shows)
                    Assert.Greater(m.mount.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.y),
                        table - .004f, "LiDAR goes through the table during mounting");
                if (workshop.Job.Stage == MountStage.Explain) workshop.Continue();
                else workshop.Step(.05f, true);
            }
            Assert.IsFalse(workshop.Active);
            var afterWorkshop = Measure(benchView);
            Assert.AreEqual(0, Vector3.Distance(onBench.center, afterWorkshop.center), .05f, "workshop matches bench");
            Assert.AreEqual(0, Vector3.Distance(onBench.mountPos, afterWorkshop.mountPos), .05f);

            // Flying drone wears the same DroneBuildView through BuiltDroneVisual.
            var dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabBuilder.DefaultPrefabPath);
            Assert.IsNotNull(dronePrefab);
            var flying = Object.Instantiate(dronePrefab);
            created.Add(flying);
            var visual = flying.GetComponent<BuiltDroneVisual>();
            var so = new SerializedObject(visual);
            so.FindProperty("viewPrefab").objectReferenceValue = benchView;
            so.ApplyModifiedPropertiesWithoutUndo();
            visual.Show(build);

            var onFlying = Measure(visual.View);
            Assert.AreEqual(0, Vector3.Distance(onBench.center, onFlying.center), .05f, "flying drone matches bench");
            Assert.AreEqual(0, Vector3.Distance(onBench.mountPos, onFlying.mountPos), .05f);

            // Shelf display resets visual rotation and strips Riser: 360° domes stand upright without a bracket.
            var activeVisual = Shown("lidar").mount.GetComponentsInChildren<Transform>(false)
                .First(t => t.parent == Shown("lidar").mount && t.gameObject.activeSelf);
            var shelfCopy = Object.Instantiate(activeVisual.gameObject);
            created.Add(shelfCopy);
            shelfCopy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var riser in shelfCopy.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name == HangarPartModels.RiserName).ToArray())
                if (riser) Object.DestroyImmediate(riser.gameObject);
            if (Is360(lidar))
            {
                var housing = shelfCopy.GetComponentsInChildren<Renderer>().First(r => r.name == "Housing").bounds;
                var dome = shelfCopy.GetComponentsInChildren<Renderer>().First(r => r.name == "Window").bounds;
                Assert.Greater(dome.center.y, housing.center.y, "shelf copy stands upright with dome on top");
            }
        }

        static bool HitsRay(Transform space, MeshFilter f, Vector3 origin, Vector3 dir)
        {
            var m = f.transform.worldToLocalMatrix * space.localToWorldMatrix;
            var o = m.MultiplyPoint3x4(origin);
            var d = m.MultiplyVector(dir);
            var box = f.sharedMesh.bounds;
            box.Expand(.01f);
            if (!box.IntersectRay(new Ray(o, d))) return false;
            var v = f.sharedMesh.vertices;
            var t = f.sharedMesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
                if (Crosses(o, d, v[t[i]], v[t[i + 1]], v[t[i + 2]])) return true;
            return false;
        }

        static bool Crosses(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-9f) return false;
            var s = o - a;
            float u = Vector3.Dot(s, p) / det;
            var q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(d, q) / det, k = Vector3.Dot(e2, q) / det;
            return u >= 0 && v >= 0 && u + v <= 1 && k >= 0;
        }
    }
}
