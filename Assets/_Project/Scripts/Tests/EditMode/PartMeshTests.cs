using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Parts;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FlyZone.Tests.EditMode
{
    // Issue #116: the generated part shapes are closed, face outwards and keep the sizes they were asked for.
    public sealed class PartMeshTests
    {
        static IEnumerable<TestCaseData> Shapes()
        {
            TestCaseData Case(string name, PartMeshBuilder shape, float volume, float tolerance = .05f) =>
                new TestCaseData(shape, volume, tolerance).SetName("AClosedShapeFacesOutwards_" + name);
            yield return Case("Box", PartMeshes.Box(new Vector3(10, 4, 20), 0, 0), 800);
            yield return Case("RoundedBox", PartMeshes.Box(new Vector3(10, 4, 20), 2, .3f), 790);
            yield return Case("TinyBevelledBox", PartMeshes.Box(new Vector3(1.8f, .6f, 1), .1f, .1f), 1.02f, .06f);
            yield return Case("PlateWithHoles", PartMeshes.Plate(PartMeshes.RoundedRect(20, 20, 0), 2, 0,
                PartMeshes.Circle(4, 32, new Vector2(-5, 0)), PartMeshes.Circle(4, 32, new Vector2(5, 3))), 2 * (400 - 2 * Mathf.PI * 4));
            // Cut-outs in a row, each joined to the one before it.
            yield return Case("TrussArm", PartMeshes.Plate(new[] { new Vector2(10, 0), new Vector2(10, 100), new Vector2(-10, 100), new Vector2(-10, 0) }, 2, 0,
                Enumerable.Range(0, 5).Select(i =>
                {
                    float w = 7 - .4f * i, from = 4 + 18 * i, to = from + 14;
                    return i % 2 == 0 ? new[] { new Vector2(w, from), new Vector2(-w, to), new Vector2(-w, from) }
                        : new[] { new Vector2(w, from), new Vector2(w, to), new Vector2(-w, from) };
                }).ToArray()), 2 * (2000 - 14 * (5 * 7 - .4f * 10)), .01f);
            yield return Case("Lathe", PartMeshes.Lathe(48, new Vector2(5, 0), new Vector2(5, 10)), Mathf.PI * 250);
            yield return Case("StraightWire", PartMeshes.Wire(2, Vector3.zero, new Vector3(0, 0, 20)), Mathf.PI * 20, .12f);
            yield return Case("UprightWire", PartMeshes.Wire(2, Vector3.zero, new Vector3(0, 20, 0)), Mathf.PI * 20, .12f);
            yield return Case("Case", PartMeshes.Case(44, 85, 2, 1, new Vector2(-42.5f, 10), new Vector2(0, 10), new Vector2(5, 12), new Vector2(42.5f, 12)), 44 * (42.5f * 10 + 5 * 11 + 37.5f * 12), .06f);
            // A hollow block: the rim and the floor overlap nowhere.
            yield return Case("Socket", PartMeshes.Socket(12, 5, 4, 1), (60 - 30) * 4 + 11 * 4 * .6f, .12f);
            foreach (bool clockwise in new[] { false, true })
                yield return Case(clockwise ? "BladeCw" : "BladeCcw", PartMeshes.Blade(14, 178, 122, 29, 2.6f, 4.5f, clockwise), 3600, .05f);
        }

        [TestCaseSource(nameof(Shapes))]
        public void AClosedShapeFacesOutwards(object shape, float expected, float tolerance)
        {
            var mesh = ((PartMeshBuilder)shape).Bake("test");
            try
            {
                var v = mesh.vertices;
                var t = mesh.triangles;
                float volume = 0;
                var edges = new Dictionary<(Vector3Int, Vector3Int), int>();
                Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 1000);
                for (int i = 0; i < t.Length; i += 3)
                {
                    volume += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]])) / 6;
                    for (int k = 0; k < 3; k++)
                    {
                        var edge = (Key(v[t[i + k]]), Key(v[t[i + (k + 1) % 3]]));
                        edges[edge] = edges.TryGetValue(edge, out int n) ? n + 1 : 1;
                    }
                }
                Assert.AreEqual(expected, volume, expected * tolerance, "signed volume (negative: inside out)");
                int open = edges.Count(e => !edges.ContainsKey((e.Key.Item2, e.Key.Item1)));
                Assert.LessOrEqual(open, edges.Count / 50, "edges without a neighbour");
                foreach (var n in mesh.normals) Assert.AreEqual(1, n.magnitude, .01f);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void ThePortNamesCanAllBeWritten()
        {
            foreach (var name in HangarPartModels.Pixhawk6CPorts) Assert.IsTrue(PartCanvas.CanWrite(name), name);
            Assert.IsFalse(PartCanvas.CanWrite("É"));
        }

        [Test]
        public void TextPaintsInkInsideItsWidth()
        {
            var canvas = new PartCanvas(20, 10, 200, 100, Color.black);
            canvas.Text("GPS1", Vector2.zero, 3, Color.white, maxWidth: 8);
            var lit = Enumerable.Range(0, 200 * 100).Where(i => canvas.Pixels[i].r > .5f).ToArray();
            Assert.Greater(lit.Length, 100);
            Assert.GreaterOrEqual(lit.Min(i => i % 200), 100 - 43);
            Assert.LessOrEqual(lit.Max(i => i % 200), 100 + 43);
        }
    }

    // Issue #116: each flight controller and propeller in the catalog is drawn as itself.
    public sealed class ControllerAndPropellerModelTests
    {
        readonly List<Object> created = new List<Object>();
        AssemblyBench bench;

        [SetUp]
        public void SetUp() => bench = BenchFixture.Create(created);

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        bool Put(string slot, string id) => bench.Build[slot] == id || bench.Install(slot, id);

        PartMount[] Shown(string slot) =>
            bench.Mounts.Where(m => m.slot == slot && m.mount.GetComponentsInChildren<Renderer>().Length > 0).ToArray();

        [Test]
        public void EveryFlightControllerHasItsOwnModelAtItsPublishedSize()
        {
            var faces = new HashSet<Material>();
            foreach (var part in bench.Catalog.Parts.Where(p => p.Slot == "flightController"))
            {
                Assert.IsTrue(Put("flightController", part.Id), part.Id);
                var mount = Shown("flightController").Single();
                var body = mount.mount.GetComponentsInChildren<Renderer>().Single(r => r.name == "Body");
                Assert.IsTrue(faces.Add(body.sharedMaterial), $"{part.Id} has its own printed face");
                Assert.IsNotNull(body.sharedMaterial.GetTexture("_BaseMap"), part.Id);
                if (!part.LengthMm.HasValue) continue;
                var size = BenchFixture.Box(mount).Value.size;
                Assert.AreEqual((float)part.LengthMm, size.z, 1, part.Id + " length");
                Assert.AreEqual((float)part.WidthMm, size.x, 1, part.Id + " width");
                Assert.AreEqual((float)part.HeightMm, size.y, .3f, part.Id + " height");
            }
            Assert.AreEqual(4, faces.Count);
        }

        // Issue #117: a 4S pack does not read 6S, a 15 A ESC does not read 40 A, and so on.
        [TestCase("motor")]
        [TestCase("esc")]
        [TestCase("battery")]
        [TestCase("receiver")]
        [TestCase("companionComputer")]
        public void EveryPartCarriesItsOwnPrint(string slot)
        {
            var prints = new HashSet<string>();
            var parts = bench.Catalog.Parts.Where(p => p.Slot == slot).ToArray();
            foreach (var part in parts)
            {
                Assert.IsTrue(Put(slot, part.Id), part.Id);
                var own = Shown(slot).First().mount.GetComponentsInChildren<Renderer>().Select(r => r.sharedMaterial)
                    .Where(m => m.name.StartsWith("HP_Print_") && !m.name.StartsWith("HP_Print_XT")).Select(m => m.name).Distinct().ToArray();
                Assert.AreEqual(1, own.Length, part.Id);
                Assert.IsTrue(prints.Add(own[0]), $"{part.Id} shares {own[0]} with another part");
            }
            Assert.AreEqual(parts.Length, prints.Count);
        }

        // Issue #119: the frames are not one model at four sizes.
        [Test]
        public void EveryFrameHasItsOwnModelAtItsWheelbase()
        {
            var arms = new HashSet<Mesh>();
            foreach (var frame in bench.Catalog.Parts.Where(p => p.Slot == "frame"))
            {
                Assert.IsTrue(Put("frame", frame.Id), frame.Id);
                var mount = Shown("frame").Single().mount;
                var pieces = mount.GetComponentsInChildren<MeshFilter>();
                Assert.IsTrue(arms.Add(pieces.First(f => f.name == "BottomPlate").sharedMesh), $"{frame.Id} has its own plates");
                var pads = pieces.Where(f => f.name == "MotorMount").Select(f => mount.InverseTransformPoint(f.transform.position)).ToArray();
                Assert.AreEqual(4, pads.Length, frame.Id);
                float wheelbase = pads.SelectMany(a => pads, (a, b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z))).Max();
                Assert.AreEqual(System.Convert.ToSingle(frame.Specs["wheelbaseMm"]), wheelbase, 1, frame.Id);
            }
        }

        [Test]
        public void ThePrintedNamesCanAllBeWritten()
        {
            foreach (var part in bench.Catalog.Parts.Where(p => p.Slot == "motor" || p.Slot == "battery"))
                Assert.IsTrue(PartCanvas.CanWrite((part.Slot == "motor" ? part.GameName : part.GameBrand).ToUpperInvariant()), part.GameName);
        }

        [Test]
        public void AMotorIsAsWideAndHighAsTheStatorInItsNameSuggests()
        {
            Vector3 Size(string id)
            {
                Assert.IsTrue(Put("motor", id), id);
                var mount = Shown("motor").First();
                // The arm turns the motor by 45 degrees, so its width is read from the round bell itself.
                float width = mount.mount.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Bell").sharedMesh.bounds.size.x;
                return new Vector3(width, BenchFixture.Box(mount).Value.size.y, width);
            }
            var (known, wide, tall) = (Size("tmotor-mn3508-kv700"), Size("tmotor-mn4014-kv400"), Size("tmotor-air2216-ii-kv920"));
            Assert.AreEqual(5, wide.x - known.x, .3f, "a 40 mm stator is 5 mm wider than a 35 mm one");
            Assert.AreEqual(6, wide.y - known.y, .3f, "and 14 mm is 6 mm higher than 8 mm");
            Assert.AreEqual(-13, tall.x - known.x, .3f);
            Assert.Greater(tall.y, known.y);
        }

        [Test]
        public void EveryMotorHasAClosedPlateUnderTheWindings()
        {
            foreach (var motor in bench.Build.Choices("motor"))
            {
                Assert.IsTrue(Put("motor", motor.Id), motor.Id);
                var meshes = Shown("motor").First().mount.GetComponentsInChildren<MeshFilter>();
                var foot = meshes.Single(f => f.name == "Base").sharedMesh;
                var copper = meshes.Single(f => f.name == "Windings").sharedMesh;
                float top = foot.bounds.max.y;
                Assert.GreaterOrEqual(copper.bounds.min.y, top - .01f, motor.Id);
                Assert.Less(copper.bounds.min.y, meshes.Single(f => f.name == "Bell").sharedMesh.bounds.min.y, motor.Id);

                // The top face covers the entire winding radius, including above the screw holes.
                float radius = copper.vertices.Max(v => new Vector2(v.x, v.z).magnitude);
                var vertices = foot.vertices;
                var indices = foot.triangles;
                float area = 0;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var a = vertices[indices[i]];
                    var b = vertices[indices[i + 1]];
                    var c = vertices[indices[i + 2]];
                    if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > top - .01f)
                        area += Vector3.Cross(b - a, c - a).y / 2;
                }
                Assert.Greater(area, Mathf.PI * radius * radius, motor.Id);
            }
        }

        [Test]
        public void PropellersHaveTheCatalogDiameterAndBladeCountOnEveryFrame()
        {
            Assert.IsTrue(Put("motor", "tmotor-mn3508-kv380"));
            foreach (var frame in new[] { "readytosky-zd550", "tbs-source-one-v5" })
            {
                Assert.IsTrue(Put("frame", frame));
                foreach (var part in bench.Catalog.Parts.Where(p => p.Slot == "propeller"))
                {
                    Assert.IsTrue(Put("propeller", part.Id), part.Id);
                    var shown = Shown("propeller");
                    Assert.AreEqual(4, shown.Length);
                    foreach (var mount in shown)
                    {
                        var blades = mount.mount.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Blade").ToArray();
                        Assert.AreEqual(System.Convert.ToInt32(part.Specs["blades"]), blades.Length, part.Id);
                        Assert.AreEqual((float)part.DiameterIn * 25.4f / 2, blades[0].sharedMesh.bounds.max.x, .5f, part.Id + " radius");
                        Assert.AreEqual(1000, 1 / mount.mount.GetComponentInChildren<MeshFilter>().transform.lossyScale.x, 1, "real size, not a scaled stand-in");
                    }
                }
            }
        }

        [Test]
        public void TwoDiagonalPropellersAreMirrored()
        {
            Assert.IsTrue(Put("motor", "tmotor-mn3508-kv380"));
            Assert.IsTrue(Put("propeller", "tmotor-p14x4-8-cf"));
            var pairs = Shown("propeller").Select(m =>
            {
                var at = m.mount.localPosition;
                // The leading edge is the higher one, and lies on the side the blade moves to.
                var mesh = m.mount.GetComponentsInChildren<MeshFilter>().First(f => f.name == "Blade").sharedMesh;
                var highest = mesh.vertices.Where(v => v.x > 40 && v.x < 80).OrderByDescending(v => v.y).First();
                return (at, counterClockwise: highest.z > 0);
            }).ToArray();
            // Front is -Z and right is -X here: front-right and rear-left turn counter-clockwise (PX4 motors 1 and 2).
            foreach (var (at, counterClockwise) in pairs)
                Assert.AreEqual(at.x * at.z > 0, counterClockwise, $"rotor at {at}");
            Assert.AreEqual(2, pairs.Count(p => p.counterClockwise));
        }

        [Test]
        public void TheFpvArmsMeetAndTheStackAndCameraAreHeld()
        {
            Assert.IsTrue(Put("frame", "tbs-source-one-v5"));
            Assert.IsTrue(Put("esc", "speedybee-bls-50a-4in1") && Put("flightController", "speedybee-f7-v3") && Put("camera", "caddx-ratel-2"));
            var drone = bench.Mounts[0].mount.parent;
            foreach (var arm in bench.Mounts.Single(m => m.slot == "frame").mount.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Arm"))
                Assert.Less(arm.sharedMesh.vertices.Min(v => BenchFixture.Flat(drone.InverseTransformPoint(arm.transform.TransformPoint(v))).magnitude), .1f, "reaches the middle");

            var nuts = BenchFixture.Box(Shown("esc").Single(), accessories: true, named: "Nut").Value;
            var controller = Shown("flightController").Single();
            var standoffs = BenchFixture.Box(controller, accessories: true, named: "Standoff").Value;
            Assert.AreEqual(nuts.max.y, standoffs.min.y, .5f, "the standoffs stand on the nuts of the 4-in-1");
            Assert.GreaterOrEqual(standoffs.max.y, BenchFixture.Box(controller).Value.min.y, "and carry the flight controller");

            bool Bracket() => Shown("camera").Single().mount.GetComponentsInChildren<Renderer>().Any(r => r.name == "Bracket");
            Assert.IsFalse(Bracket(), "the frame's camera plates hold the camera");
            Assert.IsTrue(Put("frame", "readytosky-zd550"));
            Assert.IsTrue(Bracket(), "a frame without camera plates needs the bracket");
        }
    }
}
