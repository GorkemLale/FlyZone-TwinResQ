using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Collects triangles (millimetres) and bakes them into a mesh: edges flatter than the smoothing angle are
    /// shaded round, sharper ones stay crisp. Faces are wound by the caller so that they look outwards.
    /// </summary>
    internal sealed class PartMeshBuilder
    {
        readonly List<Vector3> positions = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-12f) return;
            positions.Add(a); positions.Add(b); positions.Add(c);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
        }

        /// <summary>A triangle whose texture is laid on in millimetres (<see cref="PartMeshes.UvTileMm"/> per repeat).</summary>
        public void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            Triangle(a, b, c, Uv(a, n), Uv(b, n), Uv(c, n));
        }

        /// <summary>a, b, c, d clockwise as seen from outside.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Triangle(a, b, c); Triangle(a, c, d); }

        static Vector2 Uv(Vector3 p, Vector3 normal) => MetricUv.Project(p / PartMeshes.UvTileMm, normal);

        public void Append(PartMeshBuilder other, Vector3 at, Quaternion? turn = null)
        {
            var rotation = turn ?? Quaternion.identity;
            for (int i = 0; i < other.positions.Count; i++)
            {
                positions.Add(at + rotation * other.positions[i]);
                uvs.Add(other.uvs[i]);
            }
        }

        /// <summary>Top-left texel of a painted canvas, kept at its plain background colour for non-top faces.</summary>
        internal static readonly Vector2 PlainUv = new Vector2(0, 1);

        /// <summary>
        /// Replaces the texture coordinates of upward-facing triangles by a look straight down on the given rectangle (x, z),
        /// and maps side and underside faces to <see cref="PlainUv"/> so top markings never show on the back.
        /// </summary>
        public PartMeshBuilder MapTop(float width, float length, float minY = float.NegativeInfinity)
        {
            for (int i = 0; i < positions.Count; i += 3)
            {
                Vector3 a = positions[i], b = positions[i + 1], c = positions[i + 2];
                var n = Vector3.Cross(b - a, c - a).normalized;
                bool top = n.y > .1f && Mathf.Min(a.y, Mathf.Min(b.y, c.y)) >= minY;
                for (int k = 0; k < 3; k++)
                {
                    var p = positions[i + k];
                    uvs[i + k] = top ? new Vector2(p.x / width + .5f, p.z / length + .5f) : PlainUv;
                }
            }
            return this;
        }

        public Mesh Bake(string name, float smoothingAngle = 35)
        {
            float cosine = Mathf.Cos(smoothingAngle * Mathf.Deg2Rad);
            var faces = new Vector3[positions.Count / 3];
            var at = new Dictionary<Vector3Int, List<int>>();
            for (int f = 0; f < faces.Length; f++)
            {
                faces[f] = Vector3.Cross(positions[f * 3 + 1] - positions[f * 3], positions[f * 3 + 2] - positions[f * 3]);
                for (int k = 0; k < 3; k++)
                {
                    var key = Key(positions[f * 3 + k]);
                    if (!at.TryGetValue(key, out var list)) at[key] = list = new List<int>();
                    list.Add(f);
                }
            }

            var welded = new Dictionary<(Vector3Int, Vector3Int, Vector2), int>();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var coordinates = new List<Vector2>();
            var triangles = new int[positions.Count];
            for (int i = 0; i < positions.Count; i++)
            {
                var own = faces[i / 3].normalized;
                var sum = Vector3.zero;
                foreach (int f in at[Key(positions[i])])
                    if (Vector3.Dot(faces[f].normalized, own) >= cosine) sum += faces[f];
                var normal = sum.normalized;
                var id = (Key(positions[i]), Vector3Int.RoundToInt(normal * 500), uvs[i]);
                if (!welded.TryGetValue(id, out int index))
                {
                    welded[id] = index = vertices.Count;
                    vertices.Add(positions[i]);
                    normals.Add(normal);
                    coordinates.Add(uvs[i]);
                }
                triangles[i] = index;
            }

            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, coordinates);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents(); // the carbon weave has a normal map
            mesh.RecalculateBounds();
            return mesh;
        }

        static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 1000);
    }

    /// <summary>
    /// Shapes for the code-built parts, in millimetres: plates with rounded corners and cut-outs, turned parts,
    /// connectors, curved wires and propeller blades. Finished meshes are kept as sub-assets of one file, so
    /// scenes and prefabs share them; a full Hangar build rewrites them in place.
    /// </summary>
    internal static class PartMeshes
    {
        internal const string AssetPath = "Assets/_Project/Art/Models/Hangar/PartMeshes.asset";

        /// <summary>Side of one repeat of a surface texture (the carbon weave) on these meshes.</summary>
        internal const float UvTileMm = 12;

        // ---- shapes ----

        /// <summary>A rectangle with rounded corners, counter-clockwise seen from above (x right, z up the page).</summary>
        public static Vector2[] RoundedRect(float width, float length, float radius, int corner = 4)
        {
            radius = Mathf.Clamp(radius, 0, Mathf.Min(width, length) / 2 - .001f);
            if (radius < .01f)
                return new[] { new Vector2(width, length) / 2, new Vector2(-width, length) / 2, new Vector2(-width, -length) / 2, new Vector2(width, -length) / 2 };
            var points = new List<Vector2>();
            for (int q = 0; q < 4; q++)
            {
                var centre = new Vector2((q == 0 || q == 3 ? 1 : -1) * (width / 2 - radius), (q < 2 ? 1 : -1) * (length / 2 - radius));
                for (int i = 0; i <= corner; i++)
                {
                    float a = (q + (float)i / corner) * Mathf.PI / 2;
                    points.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                }
            }
            return points.ToArray();
        }

        public static Vector2[] Circle(float diameter, int segments = 24, Vector2 centre = default)
        {
            var points = new Vector2[segments];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                points[i] = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * diameter / 2;
            }
            return points;
        }

        public static Vector2[] Move(Vector2[] outline, Vector2 by, float degrees = 0)
        {
            float c = Mathf.Cos(degrees * Mathf.Deg2Rad), s = Mathf.Sin(degrees * Mathf.Deg2Rad);
            return outline.Select(p => new Vector2(p.x * c - p.y * s, p.x * s + p.y * c) + by).ToArray();
        }

        /// <summary>A counter-clockwise outline raised from y = 0 to the height, with bevelled edges and cut-outs.</summary>
        public static PartMeshBuilder Plate(Vector2[] outline, float height, float bevel = 0, params Vector2[][] holes)
        {
            var b = new PartMeshBuilder();
            bevel = Mathf.Min(bevel, height * .49f);
            var cap = bevel > .001f ? Inset(outline, bevel) : outline;
            Wall(b, outline, bevel, height - bevel);
            if (bevel > .001f)
            {
                Band(b, outline, height - bevel, cap, height);
                Band(b, cap, 0, outline, bevel);
            }
            foreach (var hole in holes) Wall(b, hole.Reverse().ToArray(), 0, height);
            foreach (var (p, q, r) in Triangulate(cap, holes))
            {
                // p, q, r run counter-clockwise from above, so the top face takes them in reverse.
                b.Triangle(V(p, height), V(r, height), V(q, height));
                b.Triangle(V(p, 0), V(q, 0), V(r, 0));
            }
            return b;
        }

        public static PartMeshBuilder Box(Vector3 size, float corner, float bevel)
        {
            // A bevel as deep as the corner's radius would fold the corner into a point.
            if (corner > 0) corner = Mathf.Max(corner, bevel * 1.4f);
            return Plate(RoundedRect(size.x, size.z, corner), size.y, bevel);
        }

        /// <summary>A turned part: (radius, y) pairs from the bottom to the top, closed at both ends.</summary>
        public static PartMeshBuilder Lathe(int segments, params Vector2[] profile)
        {
            var b = new PartMeshBuilder();
            for (int s = 0; s < segments; s++)
            {
                float a0 = s * Mathf.PI * 2 / segments, a1 = (s + 1) * Mathf.PI * 2 / segments;
                Vector3 P(Vector2 p, float a) => new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x);
                for (int i = 0; i + 1 < profile.Length; i++)
                    b.Quad(P(profile[i], a0), P(profile[i + 1], a0), P(profile[i + 1], a1), P(profile[i], a1));
                var bottom = new Vector3(0, profile[0].y, 0);
                var top = new Vector3(0, profile[profile.Length - 1].y, 0);
                b.Triangle(bottom, P(profile[0], a0), P(profile[0], a1));
                b.Triangle(top, P(profile[profile.Length - 1], a1), P(profile[profile.Length - 1], a0));
            }
            return b;
        }

        /// <summary>A round wire that curves smoothly through the points.</summary>
        public static PartMeshBuilder Wire(float diameter, params Vector3[] points)
        {
            // Eight sides show on a thick power lead.
            int sides = diameter > 2 ? 14 : 8;
            const int steps = 6;
            var path = new List<Vector3>();
            Vector3 At(int i) => points[Mathf.Clamp(i, 0, points.Length - 1)];
            for (int i = 0; i + 1 < points.Length; i++)
                for (int s = 0; s < (points.Length == 2 ? 1 : steps); s++)
                {
                    float t = (float)s / steps;
                    Vector3 a = At(i - 1), p = At(i), q = At(i + 1), d = At(i + 2);
                    path.Add(.5f * (2 * p + (q - a) * t + (2 * a - 5 * p + 4 * q - d) * t * t + (3 * p - a - 3 * q + d) * t * t * t));
                }
            path.Add(points[points.Length - 1]);

            var b = new PartMeshBuilder();
            var rings = new Vector3[path.Count][];
            var side = Vector3.zero;
            for (int i = 0; i < path.Count; i++)
            {
                var along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                // Carry the previous side along, so the tube does not twist.
                side = side == Vector3.zero ? Vector3.Cross(along, Mathf.Abs(along.y) > .9f ? Vector3.right : Vector3.up) : side - along * Vector3.Dot(side, along);
                side.Normalize();
                var up = Vector3.Cross(along, side);
                rings[i] = new Vector3[sides];
                for (int k = 0; k < sides; k++)
                {
                    float a = k * Mathf.PI * 2 / sides;
                    rings[i][k] = path[i] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * diameter / 2;
                }
            }
            for (int k = 0; k < sides; k++)
            {
                int n = (k + 1) % sides;
                for (int i = 0; i + 1 < rings.Length; i++) b.Quad(rings[i][k], rings[i][n], rings[i + 1][n], rings[i + 1][k]);
                b.Triangle(path[0], rings[0][n], rings[0][k]);
                b.Triangle(path[path.Count - 1], rings[rings.Length - 1][k], rings[rings.Length - 1][n]);
            }
            return b;
        }

        /// <summary>
        /// An autopilot case: a box with bevelled corners whose top follows a side profile. The stations run from
        /// the rear (-z) to the front, each with the top height there; the last two bevel the front edge.
        /// </summary>
        public static PartMeshBuilder Case(float width, float length, float corner, float bevel, params Vector2[] topProfile) =>
            Case(width, length, corner, bevel, default, 0, topProfile);

        /// <summary>
        /// Same as <see cref="Case(float, float, float, float, Vector2[])"/>, with a rectangular bay recessed into
        /// the flat rear (-z) wall: <paramref name="rearBay"/> gives its (x, y) opening and <paramref name="bayDepth"/>
        /// how far it goes into the case (+z).
        /// </summary>
        public static PartMeshBuilder Case(float width, float length, float corner, float bevel, Rect rearBay, float bayDepth, params Vector2[] topProfile)
        {
            float Top(float z)
            {
                for (int i = 0; i + 1 < topProfile.Length; i++)
                    if (z <= topProfile[i + 1].x)
                        return Mathf.Lerp(topProfile[i].y, topProfile[i + 1].y, Mathf.InverseLerp(topProfile[i].x, topProfile[i + 1].x, z));
                return topProfile[topProfile.Length - 1].y;
            }

            // Bottom outline, the same outline just under the top, and the top face drawn in by the bevel. The
            // long sides carry a point at every bend of the profile, so the walls follow it.
            var outline = new List<Vector2>();
            var rect = RoundedRect(width, length, corner, 1);
            for (int i = 0; i < rect.Length; i++)
            {
                var p = rect[i];
                var q = rect[(i + 1) % rect.Length];
                outline.Add(p);
                if (Mathf.Abs(p.x - q.x) > .01f) continue;
                var bends = topProfile.Select(t => t.x).Where(z => z > Mathf.Min(p.y, q.y) + .01f && z < Mathf.Max(p.y, q.y) - .01f);
                foreach (float z in p.y < q.y ? bends.OrderBy(z => z) : bends.OrderByDescending(z => z)) outline.Add(new Vector2(p.x, z));
            }
            var inset = Inset(outline.ToArray(), bevel);
            var b = new PartMeshBuilder();
            int n = outline.Count;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector2 p = outline[i], q = outline[j];
                float hp = Top(p.y) - bevel, hq = Top(q.y) - bevel;
                if (bayDepth > 0 && Mathf.Abs(p.y + length / 2) < .01f && Mathf.Abs(q.y + length / 2) < .01f && q.x > p.x)
                    RearBay(b, p.x, q.x, hp, -length / 2, rearBay, bayDepth);
                else
                    b.Quad(V(p, 0), V(p, hp), V(q, hq), V(q, 0));
                b.Quad(V(p, hp), V(inset[i], hp + bevel), V(inset[j], hq + bevel), V(q, hq));
            }
            foreach (var (p, q, r) in Triangulate(outline.ToArray())) b.Triangle(V(p, 0), V(q, 0), V(r, 0));
            // The top: strips across, between neighbouring z values of the inset outline.
            var levels = inset.Select(p => Mathf.Round(p.y * 1000) / 1000).Distinct().OrderBy(z => z).ToArray();
            float Half(float z) => inset.Where(p => Mathf.Abs(p.y - z) < .002f).Max(p => p.x);
            float Height(float z) => inset.Select((p, i) => (p, h: Top(outline[i].y))).First(e => Mathf.Abs(e.p.y - z) < .002f).h;
            for (int i = 0; i + 1 < levels.Length; i++)
            {
                float z0 = levels[i], z1 = levels[i + 1], w0 = Half(z0), w1 = Half(z1), h0 = Height(z0), h1 = Height(z1);
                b.Quad(new Vector3(-w0, h0, z0), new Vector3(-w1, h1, z1), new Vector3(w1, h1, z1), new Vector3(w0, h0, z0));
            }
            return b;
        }

        // Replaces the flat rear wall with four framing trapezoids around a recessed pocket (no T-junctions).
        static void RearBay(PartMeshBuilder b, float xLeft, float xRight, float wallTop, float z0, Rect bay, float depth)
        {
            float x0 = bay.xMin, x1 = bay.xMax, y0 = bay.yMin, y1 = bay.yMax, z1 = z0 + depth;
            Vector3 oBL = new Vector3(xLeft, 0, z0), oTL = new Vector3(xLeft, wallTop, z0),
                oTR = new Vector3(xRight, wallTop, z0), oBR = new Vector3(xRight, 0, z0);
            Vector3 iBL = new Vector3(x0, y0, z0), iTL = new Vector3(x0, y1, z0),
                iTR = new Vector3(x1, y1, z0), iBR = new Vector3(x1, y0, z0);
            Vector3 bBL = new Vector3(x0, y0, z1), bTL = new Vector3(x0, y1, z1),
                bTR = new Vector3(x1, y1, z1), bBR = new Vector3(x1, y0, z1);
            b.Quad(oBL, oTL, iTL, iBL);
            b.Quad(oTL, oTR, iTR, iTL);
            b.Quad(oTR, oBR, iBR, iTR);
            b.Quad(oBR, oBL, iBL, iBR);
            b.Quad(iBL, iTL, bTL, bBL);
            b.Quad(iTL, iTR, bTR, bTL);
            b.Quad(iTR, iBR, bBR, bTR);
            b.Quad(iBR, iBL, bBL, bBR);
            b.Quad(bBL, bTL, bTR, bBR);
        }

        /// <summary>
        /// One propeller blade along +x from the hub, shaped by the propeller's real pitch: every section stands at
        /// atan(pitch / 2πr). For a rotor that turns counter-clockwise seen from above; mirrored for clockwise.
        /// </summary>
        public static PartMeshBuilder Blade(float hubRadius, float tipRadius, float pitch, float maxChord, float thickness, float y, bool clockwise)
        {
            const int sections = 22, around = 10;
            var rings = new Vector3[sections + 1][];
            for (int s = 0; s <= sections; s++)
            {
                float t = (float)s / sections;
                float r = Mathf.Lerp(hubRadius * .55f, tipRadius, t);
                // A narrow root that widens quickly, then tapers to a rounded tip.
                float grow = Mathf.SmoothStep(.42f, 1, Mathf.InverseLerp(0, .28f, t));
                float taper = Mathf.Lerp(1, .42f, Mathf.Pow(Mathf.InverseLerp(.28f, 1, t), 1.15f));
                float tip = Mathf.Sqrt(Mathf.Clamp01(1 - Mathf.Pow(Mathf.InverseLerp(.9f, 1.004f, t), 2)));
                float chord = maxChord * grow * taper * Mathf.Max(tip, .08f);
                float thick = Mathf.Lerp(thickness, thickness * .3f, t) * Mathf.Max(tip, .25f);
                float angle = Mathf.Min(38, Mathf.Atan2(pitch, 2 * Mathf.PI * r) * Mathf.Rad2Deg);
                // The leading edge leads: at +x a counter-clockwise rotor (seen from above) moves towards +z.
                var twist = Quaternion.AngleAxis(-angle, Vector3.right);
                rings[s] = new Vector3[around];
                for (int k = 0; k < around; k++)
                {
                    float a = k * Mathf.PI * 2 / around;
                    float along = Mathf.Cos(a); // 1 at the leading edge
                    float camber = (1 - along * along) * chord * .05f;
                    float half = Mathf.Sin(a) * thick / 2 * Mathf.Lerp(.55f, 1, (along + 1) / 2);
                    // The blade sweeps a little: the quarter chord stays on the axis.
                    var p = twist * new Vector3(0, camber + half, along * chord / 2 - chord * .12f);
                    rings[s][k] = new Vector3(r, y + p.y, clockwise ? -p.z : p.z);
                }
            }
            var b = new PartMeshBuilder();
            void Face(Vector3 p, Vector3 q, Vector3 r) { if (clockwise) b.Triangle(p, q, r); else b.Triangle(p, r, q); }
            for (int k = 0; k < around; k++)
            {
                int n = (k + 1) % around;
                for (int s = 0; s < sections; s++)
                {
                    Face(rings[s][k], rings[s][n], rings[s + 1][n]);
                    Face(rings[s][k], rings[s + 1][n], rings[s + 1][k]);
                }
                if (k > 0 && k < around - 1) Face(rings[sections][0], rings[sections][k], rings[sections][k + 1]);
                if (k > 0 && k < around - 1) Face(rings[0][0], rings[0][k + 1], rings[0][k]);
            }
            return b;
        }

        /// <summary>A curved label on a cylinder, around +z, from y = 0 upwards; the texture fills it. Open at the back.</summary>
        public static PartMeshBuilder Arc(float radius, float height, float degrees, int steps = 16)
        {
            var b = new PartMeshBuilder();
            Vector3 P(float t, float y)
            {
                float a = (t - .5f) * degrees * Mathf.Deg2Rad;
                return new Vector3(-Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius); // left to right as seen from outside
            }
            for (int i = 0; i < steps; i++)
            {
                float t0 = (float)i / steps, t1 = (i + 1f) / steps;
                Vector2 a = new Vector2(t0, 0), c = new Vector2(t0, 1), d = new Vector2(t1, 1), e = new Vector2(t1, 0);
                b.Triangle(P(t0, 0), P(t0, height), P(t1, height), a, c, d);
                b.Triangle(P(t0, 0), P(t1, height), P(t1, 0), a, d, e);
            }
            return b;
        }

        /// <summary>The housing of a JST-style top-entry socket: a rim around a cavity, a notch on one long side.</summary>
        public static PartMeshBuilder Socket(float width, float length, float height, float wall = .7f)
        {
            var inner = RoundedRect(width - 2 * wall, length - 2 * wall, .01f);
            var b = Plate(RoundedRect(width, length, .25f, 2), height, .12f, inner);
            b.Append(Box(new Vector3(width - wall, height * .15f, length - wall), 0, 0), Vector3.zero); // the floor
            return b;
        }

        // ---- polygon helpers ----

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        static void Wall(PartMeshBuilder b, Vector2[] outline, float from, float to) => Band(b, outline, from, outline, to);

        static void Band(PartMeshBuilder b, Vector2[] lower, float y0, Vector2[] upper, float y1)
        {
            for (int i = 0; i < lower.Length; i++)
            {
                int j = (i + 1) % lower.Length;
                b.Quad(V(lower[i], y0), V(upper[i], y1), V(upper[j], y1), V(lower[j], y0));
            }
        }

        static Vector2[] Inset(Vector2[] outline, float by)
        {
            int n = outline.Length;
            var result = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 a = (outline[i] - outline[(i + n - 1) % n]).normalized, c = (outline[(i + 1) % n] - outline[i]).normalized;
                Vector2 na = new Vector2(-a.y, a.x), nc = new Vector2(-c.y, c.x); // inwards on a counter-clockwise outline
                var bisector = (na + nc).normalized;
                result[i] = outline[i] + bisector * by / Mathf.Max(.3f, Vector2.Dot(bisector, na));
            }
            return result;
        }

        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c) =>
            Cross(a, b, p) > -1e-6f && Cross(b, c, p) > -1e-6f && Cross(c, a, p) > -1e-6f;

        /// <summary>Cuts a counter-clockwise outline with holes into triangles (ear clipping; holes joined by a slit).</summary>
        internal static List<(Vector2, Vector2, Vector2)> Triangulate(Vector2[] outline, params Vector2[][] holes)
        {
            var loop = outline.ToList();
            foreach (var hole in holes.OrderByDescending(h => h.Max(p => p.x)))
            {
                // Join the hole's rightmost point to a corner of the outline it can see.
                var ring = hole.Reverse().ToArray();
                int start = Array.IndexOf(ring, ring.OrderByDescending(p => p.x).First());
                var from = ring[start];
                int best = -1;
                foreach (int i in Enumerable.Range(0, loop.Count).OrderBy(i => (loop[i] - from).sqrMagnitude))
                {
                    // A corner another cut-out is already joined to is in the loop twice: take the side that faces this one.
                    if (!Faces(loop[(i + loop.Count - 1) % loop.Count], loop[i], loop[(i + 1) % loop.Count], from)) continue;
                    if (Enumerable.Range(0, loop.Count).Any(k => Crosses(from, loop[i], loop[k], loop[(k + 1) % loop.Count]))) continue;
                    if (holes.Any(h => Enumerable.Range(0, h.Length).Any(k => Crosses(from, loop[i], h[k], h[(k + 1) % h.Length])))) continue;
                    best = i;
                    break;
                }
                if (best < 0) throw new InvalidOperationException("A cut-out lies outside its plate.");
                var slit = Enumerable.Range(0, ring.Length + 1).Select(k => ring[(start + k) % ring.Length]).Append(loop[best]);
                loop.InsertRange(best + 1, slit);
            }

            var triangles = new List<(Vector2, Vector2, Vector2)>();
            bool Flat(int i) => Mathf.Abs(Cross(loop[(i + loop.Count - 1) % loop.Count], loop[i], loop[(i + 1) % loop.Count])) < 1e-6f;
            bool Ear(int i)
            {
                Vector2 a = loop[(i + loop.Count - 1) % loop.Count], p = loop[i], c = loop[(i + 1) % loop.Count];
                return !Flat(i) && Cross(a, p, c) > 0 && !loop.Any(q => q != a && q != p && q != c && Inside(q, a, p, c));
            }
            for (int next = 0; loop.Count > 3;)
            {
                // A corner on a straight edge goes last: dropping it early would leave a gap along the wall below it.
                var order = Enumerable.Range(next, loop.Count).Select(i => i % loop.Count);
                int ear = order.Where(Ear).DefaultIfEmpty(-1).First();
                if (ear >= 0) triangles.Add((loop[(ear + loop.Count - 1) % loop.Count], loop[ear], loop[(ear + 1) % loop.Count]));
                else if ((ear = order.Where(Flat).DefaultIfEmpty(-1).First()) < 0) break;
                loop.RemoveAt(ear);
                next = ear % loop.Count;
            }
            if (loop.Count > 3) throw new InvalidOperationException("An outline crosses itself or one of its cut-outs.");
            triangles.Add((loop[0], loop[1], loop[2]));
            return triangles;
        }

        /// True when a point lies on the inner side of a corner of a counter-clockwise loop.
        static bool Faces(Vector2 before, Vector2 corner, Vector2 after, Vector2 point)
        {
            bool first = Cross(before, corner, point) > 0, second = Cross(corner, after, point) > 0;
            return Cross(before, corner, after) > 0 ? first && second : first || second;
        }

        static bool Crosses(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            if (a == c || a == d || b == c || b == d) return false;
            return Cross(a, b, c) * Cross(a, b, d) < 0 && Cross(c, d, a) * Cross(c, d, b) < 0;
        }

        // ---- storage ----

        static Dictionary<string, Mesh> stored;
        static HashSet<string> written; // null outside a full build

        /// <summary>A full build: every mesh asked for from here on is generated again, the rest is dropped at the end.</summary>
        public static void BeginBuild()
        {
            stored = null;
            written = new HashSet<string>();
        }

        public static void EndBuild()
        {
            Load();
            foreach (var pair in stored.Where(p => !written.Contains(p.Key)).ToArray())
            {
                AssetDatabase.RemoveObjectFromAsset(pair.Value);
                UnityEngine.Object.DestroyImmediate(pair.Value, true);
                stored.Remove(pair.Key);
            }
            written = null;
            AssetDatabase.SaveAssets();
        }

        /// <summary>The stored mesh with this name, generated when it is missing (or once per full build).</summary>
        public static Mesh Get(string name, Func<PartMeshBuilder> generate, float smoothingAngle = 35)
        {
            Load();
            stored.TryGetValue(name, out var mesh);
            if (mesh != null && (written == null || !written.Add(name))) return mesh;
            written?.Add(name);
            var fresh = generate().Bake(name, smoothingAngle);
            MeshUtility.SetMeshCompression(fresh, ModelImporterMeshCompression.Low); // on disk only
            if (mesh != null)
            {
                EditorUtility.CopySerialized(fresh, mesh);
                UnityEngine.Object.DestroyImmediate(fresh);
                return mesh;
            }
            AssetDatabase.AddObjectToAsset(fresh, AssetPath);
            return stored[name] = fresh;
        }

        static void Load()
        {
            if (stored != null && stored.Values.All(m => m != null)) return;
            if (AssetDatabase.LoadMainAssetAtPath(AssetPath) == null)
            {
                TrainingFieldAssets.EnsureFolder(System.IO.Path.GetDirectoryName(AssetPath).Replace('\\', '/'));
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<PartMeshLibrary>(), AssetPath);
            }
            stored = AssetDatabase.LoadAllAssetsAtPath(AssetPath).OfType<Mesh>().GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
        }
    }
}
