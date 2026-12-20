using System.Collections.Generic;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Flat-shaded unit meshes for TrainingField props (cones, gable roofs, rocks). All are convex,
    /// so they can back a convex <see cref="MeshCollider"/>. Built in code; no imported models.
    /// </summary>
    internal static class LowPolyMeshes
    {
        /// <summary>Cone with base radius 0.5 centred on the origin (y = 0) and apex at y = 1.</summary>
        public static Mesh Cone(int segments)
        {
            var builder = new FlatMeshBuilder(new Vector3(0f, 0.3f, 0f));
            var apex = new Vector3(0f, 1f, 0f);
            for (int i = 0; i < segments; i++)
            {
                Vector3 p0 = Ring(i, segments);
                Vector3 p1 = Ring(i + 1, segments);
                builder.Triangle(apex, p0, p1);
                builder.Triangle(Vector3.zero, p0, p1);
            }

            return builder.ToMesh("TF_Cone");
        }

        /// <summary>Flat disc of diameter 1 at y = 0, seen from both sides, its texture laid on from above.</summary>
        public static Mesh Disc(int segments)
        {
            var vertices = new Vector3[2 * (segments + 1)];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[6 * segments];
            for (int side = 0; side < 2; side++)
            {
                int first = side * (segments + 1);
                for (int i = 0; i <= segments; i++)
                {
                    Vector3 p = i == segments ? Vector3.zero : Ring(i, segments);
                    vertices[first + i] = p;
                    normals[first + i] = side == 0 ? Vector3.up : Vector3.down;
                    uv[first + i] = new Vector2(p.x + 0.5f, p.z + 0.5f);
                }

                for (int i = 0; i < segments; i++)
                {
                    int t = 3 * (side * segments + i), a = first + i, b = first + (i + 1) % segments;
                    bool flip = Vector3.Cross(vertices[a], vertices[b]).y > 0f != (side == 0);
                    (triangles[t], triangles[t + 1], triangles[t + 2]) = (first + segments, flip ? b : a, flip ? a : b);
                }
            }

            var mesh = new Mesh { name = "Disc", vertices = vertices, normals = normals, uv = uv, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Gable roof: base x∈[-0.5, 0.5], z∈[-0.5, 0.5] at y = 0, ridge at y = 1 running along z.
        /// </summary>
        public static Mesh Prism()
        {
            var builder = new FlatMeshBuilder(new Vector3(0f, 0.33f, 0f));
            var bl = new Vector3(-0.5f, 0f, -0.5f);
            var br = new Vector3(0.5f, 0f, -0.5f);
            var fl = new Vector3(-0.5f, 0f, 0.5f);
            var fr = new Vector3(0.5f, 0f, 0.5f);
            var rb = new Vector3(0f, 1f, -0.5f);
            var rf = new Vector3(0f, 1f, 0.5f);

            builder.Quad(bl, rb, rf, fl);
            builder.Quad(br, fr, rf, rb);
            builder.Triangle(bl, br, rb);
            builder.Triangle(fl, rf, fr);
            builder.Quad(bl, fl, fr, br);
            return builder.ToMesh("TF_Prism");
        }

        /// <summary>Jittered icosphere of radius about 0.5 centred on the origin (one subdivision, 80 faces).</summary>
        public static Mesh Rock(int seed, float jitter)
        {
            IcoSphere(1, out List<Vector3> vertices, out List<int[]> faces);

            var random = new System.Random(seed);
            for (int i = 0; i < vertices.Count; i++)
            {
                float r = 0.5f * (1f + TrainingFieldDressing.Range(random, -jitter, jitter));
                vertices[i] = vertices[i].normalized * r;
            }

            var builder = new FlatMeshBuilder(Vector3.zero);
            foreach (int[] f in faces)
            {
                builder.Triangle(vertices[f[0]], vertices[f[1]], vertices[f[2]]);
            }

            return builder.ToMesh("TF_Rock");
        }

        /// <summary>
        /// One propeller blade, root at the origin and tip at x = 1, chord along z, thickness along y.
        /// Sections taper and twist from <paramref name="rootPitchDegrees"/> to <paramref name="tipPitchDegrees"/>
        /// so the blade reads as a real, pitched prop. Chord and thickness are fractions of the length.
        /// The leading edge is at +z, which suits a counter-clockwise (seen from above) rotor; mirror z for clockwise.
        /// </summary>
        public static Mesh Blade(float rootPitchDegrees, float tipPitchDegrees)
        {
            float[] t = { 0f, 0.12f, 0.3f, 0.55f, 0.8f, 0.95f, 1f };
            float[] chord = { 0.07f, 0.11f, 0.125f, 0.105f, 0.075f, 0.05f, 0.03f };
            float[] thick = { 0.035f, 0.03f, 0.022f, 0.016f, 0.012f, 0.009f, 0.007f };
            var sections = new Vector3[t.Length][];
            for (int i = 0; i < t.Length; i++)
            {
                float pitch = Mathf.Lerp(rootPitchDegrees, tipPitchDegrees, t[i]);
                // Negative about +x raises the leading edge (+z) above the trailing edge.
                Quaternion twist = Quaternion.AngleAxis(-pitch, Vector3.right);
                float c = chord[i] * 0.5f;
                float h = thick[i] * 0.5f;
                // Leading edge, upper surface, trailing edge, lower surface (an airfoil-like diamond).
                sections[i] = new[]
                {
                    new Vector3(t[i], 0f, c),
                    new Vector3(t[i], h, c * 0.3f),
                    new Vector3(t[i], 0f, -c),
                    new Vector3(t[i], -h * 0.6f, c * 0.3f),
                };
                for (int k = 0; k < 4; k++)
                {
                    sections[i][k] = twist * sections[i][k];
                }
            }

            var builder = new FlatMeshBuilder(Vector3.zero);
            for (int i = 0; i < t.Length - 1; i++)
            {
                var axis = new Vector3((t[i] + t[i + 1]) * 0.5f, 0f, 0f);
                for (int k = 0; k < 4; k++)
                {
                    int n = (k + 1) % 4;
                    Vector3 a = sections[i][k], b = sections[i][n], c2 = sections[i + 1][n], d = sections[i + 1][k];
                    builder.Triangle(a, b, c2, (a + b + c2) / 3f - axis);
                    builder.Triangle(a, c2, d, (a + c2 + d) / 3f - axis);
                }
            }

            Vector3[] root = sections[0];
            Vector3[] tip = sections[t.Length - 1];
            builder.Triangle(root[0], root[1], root[2], Vector3.left);
            builder.Triangle(root[0], root[2], root[3], Vector3.left);
            builder.Triangle(tip[0], tip[1], tip[2], Vector3.right);
            builder.Triangle(tip[0], tip[2], tip[3], Vector3.right);
            return builder.ToMesh("TF_Blade");
        }

        /// <summary>Unit sphere of 20 · 4^subdivisions triangles with shared vertices.</summary>
        internal static void IcoSphere(int subdivisions, out List<Vector3> vertices, out List<int[]> faces)
        {
            vertices = new List<Vector3>();
            faces = new List<int[]>();
            Icosahedron(vertices, faces);
            for (int i = 0; i < subdivisions; i++)
            {
                Subdivide(vertices, faces);
            }

            for (int i = 0; i < vertices.Count; i++)
            {
                vertices[i] = vertices[i].normalized;
            }
        }

        private static Vector3 Ring(int i, int segments)
        {
            float a = Mathf.PI * 2f * i / segments;
            return new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
        }

        private static void Icosahedron(List<Vector3> v, List<int[]> f)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            v.AddRange(new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            });
            int[,] idx =
            {
                { 0, 11, 5 }, { 0, 5, 1 }, { 0, 1, 7 }, { 0, 7, 10 }, { 0, 10, 11 },
                { 1, 5, 9 }, { 5, 11, 4 }, { 11, 10, 2 }, { 10, 7, 6 }, { 7, 1, 8 },
                { 3, 9, 4 }, { 3, 4, 2 }, { 3, 2, 6 }, { 3, 6, 8 }, { 3, 8, 9 },
                { 4, 9, 5 }, { 2, 4, 11 }, { 6, 2, 10 }, { 8, 6, 7 }, { 9, 8, 1 },
            };
            for (int i = 0; i < idx.GetLength(0); i++)
            {
                f.Add(new[] { idx[i, 0], idx[i, 1], idx[i, 2] });
            }
        }

        private static void Subdivide(List<Vector3> v, List<int[]> f)
        {
            var cache = new Dictionary<long, int>();
            var result = new List<int[]>();

            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (!cache.TryGetValue(key, out int index))
                {
                    index = v.Count;
                    v.Add((v[a] + v[b]) * 0.5f);
                    cache[key] = index;
                }

                return index;
            }

            foreach (int[] face in f)
            {
                int ab = Mid(face[0], face[1]);
                int bc = Mid(face[1], face[2]);
                int ca = Mid(face[2], face[0]);
                result.Add(new[] { face[0], ab, ca });
                result.Add(new[] { face[1], bc, ab });
                result.Add(new[] { face[2], ca, bc });
                result.Add(new[] { ab, bc, ca });
            }

            f.Clear();
            f.AddRange(result);
        }

        /// <summary>Collects unshared triangles wound so their normals point away from an interior point.</summary>
        private sealed class FlatMeshBuilder
        {
            private readonly Vector3 _interior;
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int> _triangles = new List<int>();

            public FlatMeshBuilder(Vector3 interior)
            {
                _interior = interior;
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Triangle(a, b, c);
                Triangle(a, c, d);
            }

            public void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                Triangle(a, b, c, (a + b + c) / 3f - _interior);
            }

            /// <summary>Adds a triangle wound so its normal points along <paramref name="outward"/>.</summary>
            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(normal, outward) < 0f)
                {
                    (b, c) = (c, b);
                }

                // Unwrapped face by face in the mesh's own units, so a texture is not smeared down the steep sides.
                Vector3 face = Vector3.Cross(b - a, c - a).normalized;
                foreach (Vector3 p in new[] { a, b, c })
                {
                    _triangles.Add(_vertices.Count);
                    _vertices.Add(p);
                    _uvs.Add(MetricUv.Project(p, face));
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
