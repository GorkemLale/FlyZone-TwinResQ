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
            var vertices = new List<Vector3>();
            var faces = new List<int[]>();
            Icosahedron(vertices, faces);
            Subdivide(vertices, faces);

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
                Vector3 normal = Vector3.Cross(b - a, c - a);
                Vector3 outward = (a + b + c) / 3f - _interior;
                if (Vector3.Dot(normal, outward) < 0f)
                {
                    (b, c) = (c, b);
                }

                foreach (Vector3 p in new[] { a, b, c })
                {
                    _triangles.Add(_vertices.Count);
                    _vertices.Add(p);
                    _uvs.Add(new Vector2(p.x + p.y, p.z + p.y));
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
