using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Parts;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    /// <summary>Builds the bench as the Hangar builder does, with in-memory part definitions.</summary>
    internal static class BenchFixture
    {
        public static AssemblyBench Create(List<Object> created)
        {
            var parts = PartDefinitionMapper.Map(Catalog.Parse(File.ReadAllText("data/parts/catalog.json")))
                .Select(data =>
                {
                    var definition = ScriptableObject.CreateInstance<PartDefinition>();
                    definition.data = data;
                    created.Add(definition);
                    return definition;
                }).ToArray();
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            created.Add(material);
            CinemachineCamera View(string name, Vector3 at, Quaternion turn, float size)
            {
                var view = new GameObject(name).AddComponent<CinemachineCamera>();
                created.Add(view.gameObject);
                return view;
            }
            var (bench, _, _) = HangarBenchBuilder.Build(parts, View);
            created.Add(bench.gameObject);
            return bench;
        }

        public static bool IsAccessory(Transform t) => IsUnder(t, HangarPartModels.AccessoriesName);

        /// <summary>True for what only holds a part up over the drone (a hanger, a bracket): not the part itself.</summary>
        public static bool IsRiser(Transform t) => IsUnder(t, HangarPartModels.RiserName) || IsUnder(t, DroneBuildView.DamperName);

        static bool IsUnder(Transform t, string name)
        {
            for (; t != null; t = t.parent)
                if (t.name == name) return true;
            return false;
        }

        /// <summary>Union of a mount's active renderers in drone millimetres; body only, or accessories only;
        /// without what holds it up (a hanger, a vibration damper) when <paramref name="risers"/> is false.</summary>
        public static Bounds? Box(PartMount m, bool accessories = false, string named = null, bool risers = true)
        {
            var drone = m.mount.parent;
            Bounds? box = null;
            foreach (var r in m.mount.GetComponentsInChildren<Renderer>())
            {
                if (IsAccessory(r.transform) != accessories || (named != null && r.name != named)) continue;
                if (!risers && IsRiser(r.transform)) continue;
                var b = new Bounds(drone.InverseTransformPoint(r.bounds.center), r.bounds.size * 1000);
                if (box is Bounds sofar) { sofar.Encapsulate(b); box = sofar; } else box = b;
            }
            return box;
        }

        public static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
    }

    // Issue #77: every part sits where it is held, on every frame, whatever its size.
    public sealed class BenchSeatingTests
    {
        readonly List<Object> created = new List<Object>();
        AssemblyBench bench;

        static readonly string[] Frames =
            { "readytosky-zd550", "holybro-x500-v2", "holybro-s500-v2", "tarot-iron-man-650-tl65b01", "tbs-source-one-v5" };
        static readonly string[] Motors =
            { "tmotor-mn3508-kv380", "tmotor-mn3508-kv700", "tmotor-air2216-ii-kv920", "tmotor-mn4014-kv400", "tmotor-velox-v2207-v3-kv1950" };
        static readonly string[] Props =
            { "apc-10x4-5-mr", "apc-12x4-5-mr", "tmotor-p14x4-8-cf", "tmotor-p16x5-4-cf", "hqprop-ethix-s5-5x4x3" };

        readonly List<string> problems = new List<string>();

        // Installing the part that is already there changes nothing and returns false; both are fine here.
        bool Put(string slot, string id) => bench.Build[slot] == id || bench.Install(slot, id);

        void Problem(string what) => problems.Add(what);
        void Expect(bool ok, string what) { if (!ok) problems.Add(what); }
        void Near(float expected, float actual, float tolerance, string what)
        {
            if (Mathf.Abs(expected - actual) > tolerance) problems.Add($"{what}: expected {expected:0.0}, got {actual:0.0}");
        }
        void Report() => Assert.IsEmpty(problems, $"{problems.Count} problems:\n" + string.Join("\n", problems.Take(25)));

        [SetUp]
        public void SetUp()
        {
            problems.Clear();
            bench = BenchFixture.Create(created);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        IEnumerable<PartMount> Shown(string slot) =>
            bench.Mounts.Where(m => m.slot == slot && m.mount.GetComponentsInChildren<Renderer>().Length > 0);

        Bounds[] FramePieces(string name) => bench.Mounts.Single(m => m.slot == "frame").mount
            .GetComponentsInChildren<Renderer>().Where(r => r.name == name)
            .Select(r => new Bounds(bench.Mounts[0].mount.parent.InverseTransformPoint(r.bounds.center), r.bounds.size * 1000))
            .ToArray();

        [Test]
        public void EveryMotorStandsCentredOnItsArmPadWithItsLeadsTowardTheFrame()
        {
                foreach (var frame in Frames)
                foreach (var motor in Motors)
                {
                    Expect(Put("frame", frame) && Put("motor", motor), "install");
                    var pads = FramePieces("MotorMount");
                    var shown = Shown("motor").ToArray();
                    Expect(shown.Length == 4, $"{frame} {motor}");
                    foreach (var m in shown)
                    {
                        var body = BenchFixture.Box(m).Value;
                        var pad = pads.OrderBy(p => Vector2.Distance(BenchFixture.Flat(p.center), BenchFixture.Flat(body.center))).First();
                        var label = $"{motor} on {frame} at {m.mount.name}";
                        Near(0, Vector2.Distance(BenchFixture.Flat(pad.center), BenchFixture.Flat(body.center)), .5f, label + ": centred on the pad");
                        Near(pad.max.y, body.min.y, .5f, label + ": standing on the pad");
                        var leads = BenchFixture.Box(m, accessories: true, named: "Wire").Value;
                        Expect(BenchFixture.Flat(leads.center).magnitude < BenchFixture.Flat(body.center).magnitude, label + ": leads run to the frame");
                    }
                }
            Report();
        }

        [Test]
        public void EveryPropellerSitsOnItsOwnMotorsBell()
        {
                foreach (var frame in Frames)
                foreach (var motor in Motors)
                foreach (var prop in Props)
                {
                    Expect(Put("frame", frame) && Put("motor", motor) && Put("propeller", prop), "install");
                    var motors = Shown("motor").Select(m => BenchFixture.Box(m).Value).ToArray();
                    foreach (var p in Shown("propeller"))
                    {
                        var hub = BenchFixture.Box(p, named: "Hub").Value;
                        var bell = motors.OrderBy(b => Vector2.Distance(BenchFixture.Flat(b.center), BenchFixture.Flat(hub.center))).First();
                        var label = $"{prop} on {motor} on {frame}";
                        Near(0, Vector2.Distance(BenchFixture.Flat(bell.center), BenchFixture.Flat(hub.center)), .5f, label + ": on the motor axis");
                        Near(bell.max.y, hub.min.y, .5f, label + ": hub on the bell");
                    }
                }
            Report();
        }

        [Test]
        public void AnArmEscHangsUnderItsArmWithItsMotorWiresTowardTheMotor()
        {
            foreach (var frame in Frames)
            {
                Assert.IsTrue(Put("frame", frame) && Put("esc", "tmotor-air-40a"));
                // A rotated rod's renderer box is too tall: take the arm's real underside from its diameter. A flat
                // FPV arm is a plate turned about Y only, so its renderer box is exact.
                var drone = bench.Mounts[0].mount.parent;
                var arms = bench.Mounts.Single(m => m.slot == "frame").mount.GetComponentsInChildren<Renderer>()
                    .Where(r => r.name == "Arm")
                    .Select(r =>
                    {
                        var centre = drone.InverseTransformPoint(r.bounds.center);
                        bool rod = r.GetComponent<MeshFilter>().sharedMesh.name.StartsWith("Cylinder");
                        float underside = !rod ? centre.y - r.bounds.extents.y * 1000 : centre.y - r.transform.lossyScale.x * 1000 / 2;
                        return (centre, underside);
                    })
                    .ToArray();
                var shown = Shown("esc").ToArray();
                Assert.AreEqual(4, shown.Length, frame);
                foreach (var m in shown)
                {
                    var body = BenchFixture.Box(m).Value;
                    var whole = body;
                    whole.Encapsulate(BenchFixture.Box(m, accessories: true).Value);
                    var wires = BenchFixture.Box(m, accessories: true, named: "MotorWire").Value;
                    var power = BenchFixture.Box(m, accessories: true, named: "PowerRed").Value;
                    Assert.Greater(BenchFixture.Flat(wires.center).magnitude, BenchFixture.Flat(power.center).magnitude, $"{frame}: motor wires outward");
                    var arm = arms.OrderBy(a => Vector2.Distance(BenchFixture.Flat(a.centre), BenchFixture.Flat(body.center))).First();
                    Assert.AreEqual(arm.underside, whole.max.y, .5f, $"{frame}: hangs under the arm, its heatsink touching it");
                }
            }
        }

        [Test]
        public void AFourInOneEscIsOneBoardOnTheBottomPlate()
        {
            foreach (var frame in Frames)
            {
                Assert.IsTrue(Put("frame", frame) && Put("esc", "speedybee-bls-50a-4in1"));
                var shown = Shown("esc").ToArray();
                Assert.AreEqual(1, shown.Length, frame);
                Assert.IsTrue(shown[0].stack, frame);
                var plate = FramePieces("BottomPlate").Single();
                Assert.AreEqual(plate.max.y, BenchFixture.Box(shown[0]).Value.min.y, .5f, $"{frame}: on the bottom plate");
            }
            Assert.IsTrue(Put("esc", "holybro-tekko32-f4-45a"));
            Assert.AreEqual(4, Shown("esc").Count(), "single ESCs go back on the arms");
            Assert.IsFalse(Shown("esc").Any(m => m.stack));
        }

        // A 4-in-1 ESC needs no distribution board, but a plain power module may sit beside it: never through it.
        [Test]
        public void APowerModuleBesideAFourInOneEscStaysClearOfIt()
        {
            foreach (var frame in Frames)
            {
                Assert.IsTrue(Put("frame", frame) && Put("esc", "speedybee-bls-50a-4in1") && Put("powerBoard", "holybro-pm02-v3"), frame);
                var esc = BenchFixture.Box(Shown("esc").Single()).Value;
                var board = BenchFixture.Box(Shown("powerBoard").Single(), accessories: true).Value;
                esc.Expand(-.5f);
                if (esc.Intersects(board)) problems.Add($"{frame}: ESC {esc.min}..{esc.max}, power module {board.min}..{board.max}");
                Assert.IsTrue(bench.Remove("powerBoard") && bench.Remove("esc"));
            }
            CollectionAssert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void TheGnssArrowPointsForward()
        {
            Assert.IsTrue(Put("gnss", "holybro-m10-gps-v2"));
            var gnss = Shown("gnss").Single();
            var shaft = BenchFixture.Box(gnss, accessories: true, named: "Arrow").Value;
            var head = BenchFixture.Box(gnss, accessories: true, named: "ArrowHeadL").Value;
            Assert.Less(head.center.z, shaft.center.z, "forward is -Z, like the flight controller's arrow");
        }

        [Test]
        public void APartWithoutCatalogSizeLooksAsBigAsItsMassSuggests()
        {
            Part P(string id) => bench.Catalog.Parts.Single(p => p.Id == id);
            Assert.IsTrue(Put("battery", "tattu-10000mah-6s-25c"));
            var big = BenchFixture.Box(Shown("battery").Single()).Value.size;
            Assert.IsTrue(Put("battery", "tattu-1300mah-3s-45c"));
            var small = BenchFixture.Box(Shown("battery").Single()).Value.size;
            float expected = Mathf.Pow((float)(P("tattu-1300mah-3s-45c").MassG / P("tattu-10000mah-6s-25c").MassG), 1f / 3);
            Assert.AreEqual(expected, small.x / big.x, .02f, "length follows the cube root of the mass");
            Assert.AreEqual(expected, small.y / big.y, .05f);
        }

        static readonly string[] BodySlots =
            { "battery", "flightController", "camera", "receiver", "companionComputer", "gnss", "gimbalCamera", "lidar" };

        static bool Overlap(Bounds a, Bounds b, float tolerance) =>
            Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x) > tolerance &&
            Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y) > tolerance &&
            Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z) > tolerance;

        IEnumerable<Bounds> Pieces(PartMount m)
        {
            var drone = m.mount.parent;
            // Flexible motor leads bend around parts; a box around a bent wire says nothing (MotorWireTests checks them).
            return m.mount.GetComponentsInChildren<Renderer>().Where(r => !(r is SkinnedMeshRenderer))
                .Select(r => new Bounds(drone.InverseTransformPoint(r.bounds.center), r.bounds.size * 1000));
        }

        // The builds the inspector renders are the ones a person looks at: nothing in them may collide.
        [Test]
        public void TheInspectionBuildsHaveNoCollidingPartsAndNothingInAPropellerDisc()
        {
                foreach (var (tag, slots) in BenchInspector.DefaultBuilds)
                {
                    foreach (var slot in bench.Build.Slots.Keys.ToArray()) bench.Remove(slot);
                    foreach (var pair in slots.Split(';'))
                    {
                        var kv = pair.Split('=');
                        Expect(Put(kv[0], kv[1]), $"{tag}: {kv[1]}");
                    }
                    var body = bench.Mounts.Where(m => (BodySlots.Contains(m.slot) || m.stack) && Pieces(m).Any()).ToArray();
                    for (int i = 0; i < body.Length; i++)
                    for (int j = i + 1; j < body.Length; j++)
                        if (Pieces(body[i]).Any(a => Pieces(body[j]).Any(b => Overlap(a, b, 1.5f))))
                            Problem($"{tag}: {body[i].slot} touches {body[j].slot}");

                    float radius = (float)bench.Build.Part("propeller").DiameterIn.Value * 25.4f / 2;
                    foreach (var prop in Shown("propeller"))
                    {
                        var centre = prop.mount.localPosition;
                        var disc = Pieces(prop).Aggregate((x, y) => { x.Encapsulate(y); return x; });
                        foreach (var m in body)
                        foreach (var b in Pieces(m))
                        {
                            if (b.max.y < disc.min.y || b.min.y > disc.max.y) continue;
                            float dx = Mathf.Max(b.min.x - centre.x, 0, centre.x - b.max.x);
                            float dz = Mathf.Max(b.min.z - centre.z, 0, centre.z - b.max.z);
                            if (dx * dx + dz * dz <= radius * radius) Problem($"{tag}: {m.slot} is inside a propeller disc");
                        }
                    }
                }
            Report();
        }
    }
}
