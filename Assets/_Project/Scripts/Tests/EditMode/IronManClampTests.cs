using System.Collections.Generic;
using System.Linq;
using FlyZone.EditorTools;
using FlyZone.Hangar.Parts;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    // Issue #182: Tarot Iron Man 650 arm tubes pass cleanly through their clamps' bores and nothing pierces a tube.
    public sealed class IronManClampTests
    {
        const string IronManId = "tarot-iron-man-650-tl65b01";

        GameObject host;
        Transform model;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("IronManTest");
            model = HangarPartModels.BuildRaw(host.transform, new PartDefinitionData { slot = "frame", id = IronManId });
        }

        [TearDown]
        public void TearDown()
        {
            if (host) Object.DestroyImmediate(host);
        }

        [Test]
        public void EveryArmTubePassesThroughItsSplitClampBoreWithoutIntersecting()
        {
            var arms = model.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Arm").ToArray();
            var clamps = model.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "MountClamp").ToArray();
            var hinges = model.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Hinge").ToArray();
            Assert.AreEqual(4, arms.Length, "four arm tubes");
            Assert.AreEqual(4, clamps.Length, "one motor mount clamp per arm");
            Assert.AreEqual(4, hinges.Length, "one folding hinge per arm");

            foreach (var arm in arms)
            {
                var tube = MeasureTube(arm);
                Assert.AreEqual(8f, tube.radius, .05f, "Ø16 mm arm tube");

                // Find the clamp and hinge belonging to this arm (by 3D distance so opposite collinear arms never collide).
                var clamp = clamps.OrderBy(c => DistanceToTubeCenter(c, tube)).First();
                var clampVerts = LocalVertices(clamp, tube);

                float clampMinZ = clampVerts.Min(v => v.z);
                float clampMaxZ = clampVerts.Max(v => v.z);
                Assert.Less(tube.minZ, clampMinZ, "arm tube enters the clamp before its inner face");
                Assert.Greater(tube.maxZ, clampMaxZ, "arm tube exits the clamp past its outer face");

                // Bore is slightly larger than the tube, and the two clamp halves close around it (above, below, both sides) with a split gap.
                float boreRadius = clampVerts.Min(v => Mathf.Sqrt(v.x * v.x + v.y * v.y));
                Assert.Greater(boreRadius, tube.radius + .05f, "bore must be larger than the tube");
                Assert.Less(boreRadius, tube.radius + 1f, "bore should stay close to the tube diameter");
                Assert.Greater(clampVerts.Max(v => v.y), tube.radius, "upper clamp half closes above the tube");
                Assert.Less(clampVerts.Min(v => v.y), -tube.radius, "lower clamp half closes below the tube");
                Assert.Less(clampVerts.Min(v => v.x), -tube.radius, "clamp encloses left side of the tube");
                Assert.Greater(clampVerts.Max(v => v.x), tube.radius, "clamp encloses right side of the tube");
                Assert.IsFalse(clampVerts.Any(v => Mathf.Abs(v.y) < .3f), "distinct split gap between upper and lower clamp halves");

                // Exact triangle-vs-cylinder check: no clamp triangle intersects the tube.
                float clampClearance = MinDistanceToCylinder(clamp, tube);
                Assert.Greater(clampClearance, tube.radius, "MountClamp must not intersect its arm tube");

                // The tube also enters the folding hinge's bore cleanly without intersection.
                var hinge = hinges.OrderBy(h => DistanceToTubeCenter(h, tube)).First();
                float hingeMaxZ = LocalVertices(hinge, tube).Max(v => v.z);
                Assert.Greater(hingeMaxZ, tube.minZ + 10f, "arm tube seats inside the hinge collar");
                Assert.Greater(MinDistanceToCylinder(hinge, tube), tube.radius, "Hinge must not intersect its arm tube");
            }
        }

        [Test]
        public void NothingElseOnTheIronManFramePiercesAnArmTube()
        {
            var arms = model.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Arm").ToArray();
            var solids = model.GetComponentsInChildren<MeshFilter>().Where(f => f.name != "Arm").ToArray();
            Assert.AreEqual(4, arms.Length);

            var hits = new List<string>();
            foreach (var arm in arms)
            {
                var tube = MeasureTube(arm);
                foreach (var other in solids)
                {
                    float minDist = MinDistanceToCylinder(other, tube);
                    if (minDist <= tube.radius)
                        hits.Add($"{other.name} ({other.sharedMesh.name}) pierces {arm.name} (radial distance {minDist:0.00} mm <= {tube.radius:0.00} mm)");
                }
            }
            Assert.IsEmpty(hits, string.Join("\n", hits));
        }

        readonly struct TubeFrame
        {
            public readonly Vector3 origin, axis, right, up;
            public readonly float minZ, maxZ, radius;

            public TubeFrame(Vector3 origin, Vector3 axis, Vector3 right, Vector3 up, float minZ, float maxZ, float radius)
            {
                this.origin = origin;
                this.axis = axis;
                this.right = right;
                this.up = up;
                this.minZ = minZ;
                this.maxZ = maxZ;
                this.radius = radius;
            }

            public Vector3 ToLocal(Vector3 modelPoint)
            {
                Vector3 d = modelPoint - origin;
                return new Vector3(Vector3.Dot(d, right), Vector3.Dot(d, up), Vector3.Dot(d, axis));
            }
        }

        TubeFrame MeasureTube(MeshFilter arm)
        {
            Vector3 origin = model.InverseTransformPoint(arm.transform.position);
            Vector3 axis = model.InverseTransformDirection(arm.transform.up).normalized;
            Vector3 up = Vector3.up;
            Vector3 right = Vector3.Cross(up, axis).normalized;

            float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity, maxR = 0f;
            foreach (var v in arm.sharedMesh.vertices)
            {
                Vector3 d = model.InverseTransformPoint(arm.transform.TransformPoint(v)) - origin;
                float z = Vector3.Dot(d, axis);
                float x = Vector3.Dot(d, right);
                float y = Vector3.Dot(d, up);
                if (z < minZ) minZ = z;
                if (z > maxZ) maxZ = z;
                float r = Mathf.Sqrt(x * x + y * y);
                if (r > maxR) maxR = r;
            }
            return new TubeFrame(origin, axis, right, up, minZ, maxZ, maxR);
        }

        Vector3[] LocalVertices(MeshFilter filter, TubeFrame tube)
        {
            var mesh = filter.sharedMesh;
            var verts = mesh.vertices;
            var result = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
                result[i] = tube.ToLocal(model.InverseTransformPoint(filter.transform.TransformPoint(verts[i])));
            return result;
        }

        float DistanceToTubeCenter(MeshFilter filter, TubeFrame tube)
        {
            Vector3 pieceCenter = model.InverseTransformPoint(filter.transform.TransformPoint(filter.sharedMesh.bounds.center));
            Vector3 tubeCenter = tube.origin + tube.axis * ((tube.minZ + tube.maxZ) * .5f);
            return Vector3.Distance(pieceCenter, tubeCenter);
        }

        // Exact minimum radial distance from the tube axis to any point of the mesh within z in [tube.minZ, tube.maxZ].
        // Returns PositiveInfinity if the mesh does not overlap the tube's Z span at all.
        float MinDistanceToCylinder(MeshFilter filter, TubeFrame tube)
        {
            var mesh = filter.sharedMesh;
            var local = LocalVertices(filter, tube);
            var tris = mesh.triangles;
            float best = float.PositiveInfinity;
            var poly = new List<Vector3>(8);
            var scratch = new List<Vector3>(8);

            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = local[tris[i]], b = local[tris[i + 1]], c = local[tris[i + 2]];
                if (Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < tube.minZ || Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > tube.maxZ)
                    continue;

                poly.Clear();
                poly.Add(a); poly.Add(b); poly.Add(c);
                ClipPlane(poly, scratch, tube.minZ, keepGreater: true);
                if (poly.Count == 0) continue;
                ClipPlane(poly, scratch, tube.maxZ, keepGreater: false);
                if (poly.Count == 0) continue;

                float d = DistanceOriginToPolygonXY(poly);
                if (d < best) best = d;
                if (best <= 0f) return 0f;
            }
            return best;
        }

        static void ClipPlane(List<Vector3> poly, List<Vector3> output, float zPlane, bool keepGreater)
        {
            output.Clear();
            int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = poly[i], q = poly[(i + 1) % n];
                bool pIn = keepGreater ? p.z >= zPlane : p.z <= zPlane;
                bool qIn = keepGreater ? q.z >= zPlane : q.z <= zPlane;
                if (pIn) output.Add(p);
                if (pIn != qIn)
                {
                    float t = (zPlane - p.z) / (q.z - p.z);
                    output.Add(Vector3.Lerp(p, q, t));
                }
            }
            poly.Clear();
            poly.AddRange(output);
        }

        static float DistanceOriginToPolygonXY(List<Vector3> poly)
        {
            if (poly.Count == 1) return Mathf.Sqrt(poly[0].x * poly[0].x + poly[0].y * poly[0].y);
            if (poly.Count >= 3)
            {
                bool pos = false, neg = false;
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector3 a = poly[i], b = poly[(i + 1) % poly.Count];
                    float cross = a.x * b.y - a.y * b.x;
                    if (cross > 1e-6f) pos = true;
                    else if (cross < -1e-6f) neg = true;
                }
                if (pos ^ neg) return 0f;
            }

            float best = float.PositiveInfinity;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = new Vector2(poly[i].x, poly[i].y);
                Vector2 b = new Vector2(poly[(i + 1) % poly.Count].x, poly[(i + 1) % poly.Count].y);
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float t = lenSq > 1e-12f ? Mathf.Clamp01(-Vector2.Dot(a, ab) / lenSq) : 0f;
                float d = (a + ab * t).magnitude;
                if (d < best) best = d;
            }
            return best;
        }
    }
}
