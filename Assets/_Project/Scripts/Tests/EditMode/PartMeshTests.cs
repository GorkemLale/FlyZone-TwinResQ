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
            yield return Case("CaseWithRearBay", PartMeshes.Case(52.4f, 103.4f, 2.5f, 1, new Rect(-20.8f, 1.6f, 43.6f, 8), 4.2f,
                new Vector2(-51.7f, 12), new Vector2(-28.5f, 12), new Vector2(-26.5f, 8.6f), new Vector2(51.7f, 8.6f)),
                52.4f * (23.2f * 12 + 2 * 10.3f + 78.2f * 8.6f) - 43.6f * 8 * 4.2f, .06f);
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

        [Test]
        public void MapTopLeavesSidesAndUndersidePlain()
        {
            var shapes = new[]
            {
                ("Box", PartMeshes.Box(new Vector3(20, 4, 30), 2, .4f).MapTop(20, 30), float.NegativeInfinity),
                ("Plate", PartMeshes.Plate(PartMeshes.RoundedRect(20, 30, 2), 1.6f, 0, PartMeshes.Circle(4, 12)).MapTop(20, 30), float.NegativeInfinity),
                ("CaseWithRearBay", PartMeshes.Case(52.4f, 103.4f, 2.5f, 1, new Rect(-20.8f, 1.6f, 43.6f, 8), 4.2f,
                    new Vector2(-51.7f, 12), new Vector2(-28.5f, 12), new Vector2(-26.5f, 8.6f), new Vector2(51.7f, 8.6f)).MapTop(52.4f, 103.4f, 7.1f), 7.1f),
            };
            foreach (var (name, shape, minY) in shapes)
            {
                var mesh = shape.Bake(name);
                try
                {
                    var v = mesh.vertices;
                    var uv = mesh.uv;
                    var t = mesh.triangles;
                    var topMin = Vector2.positiveInfinity;
                    var topMax = Vector2.negativeInfinity;
                    int bottom = 0, side = 0;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                        var n = Vector3.Cross(b - a, c - a).normalized;
                        bool isTop = n.y > .1f && Mathf.Min(a.y, Mathf.Min(b.y, c.y)) >= minY;
                        for (int k = 0; k < 3; k++)
                        {
                            var u = uv[t[i + k]];
                            if (isTop) { topMin = Vector2.Min(topMin, u); topMax = Vector2.Max(topMax, u); }
                            else Assert.AreEqual(0, Vector2.Distance(PartMeshBuilder.PlainUv, u), 1e-4f, $"{name}: non-top triangle mapped to {u}");
                        }
                        if (n.y < -.5f) bottom++;
                        else if (Mathf.Abs(n.y) < .1f) side++;
                    }
                    Assert.Greater(bottom, 0, name + ": has underside");
                    Assert.Greater(side, 0, name + ": has sides");
                    Assert.Greater(topMax.x - topMin.x, .5f, name + ": top spans width");
                    Assert.Greater(topMax.y - topMin.y, .5f, name + ": top spans length");
                }
                finally
                {
                    Object.DestroyImmediate(mesh);
                }
            }

            // The canvas keeps the PlainUv corner (top-left) at its background colour even if shapes cover the whole face.
            var bg = new Color(.12f, .34f, .56f);
            var canvas = new PartCanvas(20, 10, 64, 32, bg);
            canvas.Rect(Vector2.zero, new Vector2(20, 10), Color.white);
            Assert.AreEqual(bg, canvas.Pixels[31 * 64], "top-left corner stays plain background");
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
        public void MotorWindingsShowAboveAndBelowThePoleFaces()
        {
            foreach (var motor in bench.Build.Choices("motor"))
            {
                Assert.IsTrue(Put("motor", motor.Id), motor.Id);
                var meshes = Shown("motor").First().mount.GetComponentsInChildren<MeshFilter>();
                var copper = meshes.Single(f => f.name == "Windings").sharedMesh.bounds;
                var poles = meshes.Single(f => f.name == "Laminations").sharedMesh.bounds;
                Assert.Less(copper.min.y, poles.min.y, motor.Id);
                Assert.Greater(copper.max.y, poles.max.y, motor.Id);
                Assert.AreEqual(meshes.Single(f => f.name == "Bell").sharedMesh.bounds.min.y, copper.max.y, .01f, motor.Id);
            }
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

        // Issue #156: no flight controller or other labelled model projects its top writing onto its underside.
        [TestCase("flightController")]
        [TestCase("receiver")]
        [TestCase("companionComputer")]
        [TestCase("gnss")]
        [TestCase("lidar")]
        public void LabelledModelsKeepTheirBacksPlain(string slot)
        {
            int checkedMeshes = 0;
            foreach (var part in bench.Catalog.Parts.Where(p => p.Slot == slot))
            {
                Assert.IsTrue(Put(slot, part.Id), part.Id);
                var mount = Shown(slot).First().mount;
                foreach (var r in mount.GetComponentsInChildren<Renderer>())
                {
                    if (!r.sharedMaterial || !r.sharedMaterial.name.StartsWith("HP_Print_")) continue;
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    var v = mesh.vertices;
                    var uv = mesh.uv;
                    var t = mesh.triangles;
                    int bottom = 0;
                    var topMin = Vector2.positiveInfinity;
                    var topMax = Vector2.negativeInfinity;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        var n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).normalized;
                        if (n.y < -.5f)
                        {
                            bottom++;
                            for (int k = 0; k < 3; k++)
                                Assert.AreEqual(0, Vector2.Distance(PartMeshBuilder.PlainUv, uv[t[i + k]]), 1e-4f,
                                    $"{part.Id} ({r.name}): underside uses top print UV {uv[t[i + k]]}");
                        }
                        else if (n.y > .5f)
                        {
                            for (int k = 0; k < 3; k++)
                            {
                                topMin = Vector2.Min(topMin, uv[t[i + k]]);
                                topMax = Vector2.Max(topMax, uv[t[i + k]]);
                            }
                        }
                    }
                    Assert.Greater(bottom, 0, $"{part.Id} ({r.name}) has underside triangles");
                    Assert.Greater(topMax.x - topMin.x, .1f, $"{part.Id} ({r.name}) still maps its top");
                    Assert.Greater(topMax.y - topMin.y, .1f, $"{part.Id} ({r.name}) still maps its top");
                    checkedMeshes++;
                }
            }
            Assert.Greater(checkedMeshes, 0, slot);
        }

        // Bounds of one mesh in the model's own millimetre axes (+Y up, +Z front).
        static Bounds ModelBox(Transform model, MeshFilter filter)
        {
            var verts = filter.sharedMesh.vertices;
            var box = new Bounds(model.InverseTransformPoint(filter.transform.TransformPoint(verts[0])), Vector3.zero);
            for (int i = 1; i < verts.Length; i++)
                box.Encapsulate(model.InverseTransformPoint(filter.transform.TransformPoint(verts[i])));
            return box;
        }

        // Issue #156: no bare flight controller pins stick out; headers sit inside shrouds or recessed in the case,
        // and the bare F7 board keeps shrouded JST sockets.
        [Test]
        public void FlightControllerPinsSitInsideShroudsOrCaseRecesses()
        {
            Transform Load(string id)
            {
                Assert.IsTrue(Put("flightController", id), id);
                var mount = Shown("flightController").Single().mount;
                return mount.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Body").transform.parent;
            }

            void AssertContactsInsideSockets(Transform model, string what)
            {
                var sockets = model.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Sockets").ToArray();
                var contacts = model.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Contacts").ToArray();
                Assert.AreEqual(sockets.Length, contacts.Length, what);
                Assert.Greater(sockets.Length, 0, what);
                for (int i = 0; i < sockets.Length; i++)
                {
                    var s = ModelBox(model, sockets[i]);
                    var c = ModelBox(model, contacts[i]);
                    Assert.Less(c.max.y, s.max.y - .15f, $"{what}: contacts end below socket rim");
                    Assert.Greater(c.min.x, s.min.x + .5f, what);
                    Assert.Less(c.max.x, s.max.x - .5f, what);
                    Assert.Greater(c.min.z, s.min.z + .5f, what);
                    Assert.Less(c.max.z, s.max.z - .5f, what);
                }
            }

            // Pixhawk 6C: recessed top JST sockets, no bare pins.
            var p6c = Load("holybro-pixhawk-6c");
            Assert.IsFalse(p6c.GetComponentsInChildren<Transform>().Any(t => t.name.Contains("Pins")), "6C has no bare pins");
            AssertContactsInsideSockets(p6c, "Pixhawk 6C");

            // Pixhawk 6X: top JST sockets plus rear servo pins recessed inside the case's rear bay.
            var p6x = Load("holybro-pixhawk-6x");
            AssertContactsInsideSockets(p6x, "Pixhawk 6X");
            var body6x = p6x.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Body");
            var caseBox = ModelBox(p6x, body6x);
            var servoPins = ModelBox(p6x, p6x.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "ServoPins"));
            Assert.Greater(servoPins.min.z, caseBox.min.z + .5f, "6X servo pins stay recessed inside the rear wall");
            Assert.Greater(servoPins.min.x, caseBox.min.x + 1f, "6X servo pins inside case width");
            Assert.Less(servoPins.max.x, caseBox.max.x - 1f, "6X servo pins inside case width");
            Assert.Greater(servoPins.min.y, caseBox.min.y + 1f, "6X servo pins inside case height");
            Assert.Less(servoPins.max.y, caseBox.max.y - 1f, "6X servo pins inside case height");
            Assert.IsTrue(body6x.sharedMesh.vertices.Any(v => v.z > caseBox.min.z + 3f && v.z < caseBox.min.z + 5f && v.y > 1f && v.y < 10f),
                "6X case actually has a recessed rear bay");

            // APM 2.8: all three pin headers sit inside protective black shrouds, plus shrouded JST sockets.
            var apm = Load("ardupilot-apm-2-8");
            AssertContactsInsideSockets(apm, "APM 2.8");
            foreach (string name in new[] { "Analog", "Outputs", "Inputs" })
            {
                var shroud = ModelBox(apm, apm.GetComponentsInChildren<MeshFilter>().Single(f => f.name == name));
                var pins = ModelBox(apm, apm.GetComponentsInChildren<MeshFilter>().Single(f => f.name == name + "Pins"));
                Assert.Less(pins.max.y, shroud.max.y - .8f, $"APM {name}: pins end inside shroud");
                Assert.Greater(pins.min.x, shroud.min.x + .3f, $"APM {name}");
                Assert.Less(pins.max.x, shroud.max.x - .3f, $"APM {name}");
                Assert.Greater(pins.min.z, shroud.min.z + .3f, $"APM {name}");
                Assert.Less(pins.max.z, shroud.max.z - .3f, $"APM {name}");
            }

            // SpeedyBee F7 V3: bare board with no pin headers and shrouded underside JST sockets.
            var f7 = Load("speedybee-f7-v3");
            Assert.IsFalse(f7.GetComponentsInChildren<Transform>().Any(t => t.name.Contains("Pins")), "F7 has no bare pins");
            var bottomSockets = f7.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "BottomSockets");
            var bottomBox = ModelBox(f7, bottomSockets);
            var bottomContacts = ModelBox(f7, f7.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "BottomContacts"));
            Assert.Greater(bottomContacts.min.y, bottomBox.min.y + .5f, "F7 underside contacts sit recessed inside sockets");
            Assert.Greater(bottomContacts.min.x, bottomBox.min.x + .5f, "F7 underside contacts");
            Assert.Less(bottomContacts.max.x, bottomBox.max.x - .5f, "F7 underside contacts");
            Assert.Greater(bottomContacts.min.z, bottomBox.min.z + .5f, "F7 underside contacts");
            Assert.Less(bottomContacts.max.z, bottomBox.max.z - .5f, "F7 underside contacts");
            Assert.IsTrue(bottomSockets.sharedMesh.vertices.Any(v => v.y > bottomBox.min.y + .5f && v.y < bottomBox.max.y - .3f),
                "F7 underside sockets have hollow recessed cavities");
        }
    }
}
