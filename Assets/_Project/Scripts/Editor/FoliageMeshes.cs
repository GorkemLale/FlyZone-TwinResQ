using System.Collections.Generic;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Tree crowns, trunks and grass tufts, generated and seeded. Crowns fit the unit space of the meshes they
    /// replaced (radius about 0.5), so <see cref="TrainingFieldDressing"/> keeps deciding their size. Every crown has
    /// two submeshes: 0 is the dense core, 1 the see-through leaf cards that break up its outline.
    /// </summary>
    internal static class FoliageMeshes
    {
        public const int CoreSubmesh = 0;
        public const int CardSubmesh = 1;

        private const int CardsPerLobe = 18;
        private const int PineWhorls = 11;

        /// <summary>A round crown: overlapping lobes about a centre at the origin, with leaf cards over them.</summary>
        public static Mesh BroadleafCrown(int seed)
        {
            var random = new System.Random(seed);
            var lobes = new List<Vector4> { new Vector4(0f, -0.02f, 0f, 0.31f) };
            for (int i = 0; i < 6; i++)
            {
                float angle = (i + R(random, -0.25f, 0.25f)) / 6f * Mathf.PI * 2f;
                float reach = R(random, 0.20f, 0.26f);
                lobes.Add(new Vector4(Mathf.Cos(angle) * reach, R(random, -0.16f, 0.04f), Mathf.Sin(angle) * reach, R(random, 0.18f, 0.23f)));
            }

            for (int i = 0; i < 3; i++)
            {
                float angle = (i + R(random, -0.3f, 0.3f)) / 3f * Mathf.PI * 2f;
                lobes.Add(new Vector4(Mathf.Cos(angle) * 0.12f, R(random, 0.14f, 0.22f), Mathf.Sin(angle) * 0.12f, R(random, 0.17f, 0.22f)));
            }

            var builder = new Builder(2);
            LowPolyMeshes.IcoSphere(1, out List<Vector3> sphere, out List<int[]> faces);
            for (int l = 0; l < lobes.Count; l++)
            {
                Vector3 centre = lobes[l];
                float radius = lobes[l].w;
                foreach (int[] face in faces)
                {
                    Vector3 a = centre + sphere[face[0]] * radius;
                    Vector3 b = centre + sphere[face[1]] * radius;
                    Vector3 c = centre + sphere[face[2]] * radius;
                    if (!IsInside((a + b + c) / 3f, lobes, l, 0.95f))
                    {
                        builder.Triangle(CoreSubmesh, a, b, c, CrownNormal(a, centre), CrownNormal(b, centre), CrownNormal(c, centre));
                    }
                }

                for (int i = 0; i < CardsPerLobe; i++)
                {
                    Vector3 outward = Fibonacci(i, CardsPerLobe, R(random, 0f, 0.5f));
                    Vector3 point = centre + outward * (radius * R(random, 0.92f, 1.08f));
                    Vector3 facing = (outward + RandomUnit(random) * 0.75f).normalized;
                    float half = R(random, 0.085f, 0.125f);
                    float spin = R(random, 0f, 360f);
                    if (!IsInside(point, lobes, l, 0.9f))
                    {
                        builder.Card(CardSubmesh, point, facing, spin, half, CrownNormal(point, centre));
                    }
                }
            }

            return builder.ToMesh();
        }

        /// <summary>A pine crown from y = 0 to 1: a dark cone inside whorls of drooping branches.</summary>
        public static Mesh PineCrown(int seed)
        {
            var random = new System.Random(seed);
            var builder = new Builder(2);
            const int sides = 12;
            var apex = new Vector3(0f, 0.96f, 0f);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Around(i, sides, 0.30f, 0.05f);
                Vector3 b = Around(i + 1, sides, 0.30f, 0.05f);
                Vector3 na = PineNormal(a);
                Vector3 nb = PineNormal(b);
                builder.Triangle(CoreSubmesh, a, b, apex, na, nb, (na + nb).normalized);
                builder.Triangle(CoreSubmesh, a, b, new Vector3(0f, 0.08f, 0f), Vector3.down, Vector3.down, Vector3.down);
            }

            for (int w = 0; w < PineWhorls; w++)
            {
                float t = (float)w / PineWhorls;
                float height = 0.06f + 0.90f * t;
                float reach = 0.48f * Mathf.Pow(1f - t, 0.85f) + 0.03f;
                int branches = Mathf.RoundToInt(Mathf.Lerp(10f, 5f, t));
                float turn = R(random, 0f, 1f);
                for (int i = 0; i < branches; i++)
                {
                    float angle = (i + turn + R(random, -0.2f, 0.2f)) / branches * Mathf.PI * 2f;
                    Branch(builder, angle, height + R(random, -0.015f, 0.015f), reach * R(random, 0.85f, 1.05f), R(random, -18f, 18f));
                }
            }

            // The leader: two crossed upright sprays at the very top.
            for (int i = 0; i < 2; i++)
            {
                Vector3 side = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.right * 0.045f;
                var foot = new Vector3(0f, 0.86f, 0f);
                var top = new Vector3(0f, 1.0f, 0f);
                builder.Quad(CardSubmesh, foot - side, foot + side, top + side, top - side, 0f, 1f, Vector3.up, Vector3.up);
            }

            return builder.ToMesh();
        }

        private static void Branch(Builder builder, float angle, float height, float reach, float rollDegrees)
        {
            var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 side = Quaternion.AngleAxis(rollDegrees, outward) * Vector3.Cross(Vector3.up, outward) * (reach * 0.36f);
            const int segments = 2;
            for (int s = 0; s < segments; s++)
            {
                float v0 = (float)s / segments;
                float v1 = (float)(s + 1) / segments;
                Vector3 p0 = Bough(outward, height, reach, v0);
                Vector3 p1 = Bough(outward, height, reach, v1);
                builder.Quad(CardSubmesh, p0 - side, p0 + side, p1 + side, p1 - side, v0, v1, PineNormal(p0), PineNormal(p1));
            }
        }

        /// <summary>Boughs leave the trunk level and droop more the further out they go.</summary>
        private static Vector3 Bough(Vector3 outward, float height, float reach, float v)
        {
            return outward * (reach * v) + Vector3.up * (height - 0.16f * reach * v * v);
        }

        /// <summary>Trunk with a root flare, in the space of Unity's cylinder primitive (y from -1 to 1, radius 0.5).</summary>
        public static Mesh Trunk()
        {
            const int sides = 10;
            float[] y = { -1f, -0.86f, -0.55f, 1f };
            float[] radius = { 0.72f, 0.54f, 0.46f, 0.28f };
            var builder = new Builder(1);
            for (int r = 0; r < y.Length - 1; r++)
            {
                for (int i = 0; i < sides; i++)
                {
                    Vector3 a = Around(i, sides, radius[r], y[r]);
                    Vector3 b = Around(i + 1, sides, radius[r], y[r]);
                    Vector3 c = Around(i + 1, sides, radius[r + 1], y[r + 1]);
                    Vector3 d = Around(i, sides, radius[r + 1], y[r + 1]);
                    var ua = new Vector2((float)i / sides, y[r] * 0.5f + 0.5f);
                    var ub = new Vector2((float)(i + 1) / sides, ua.y);
                    var uc = new Vector2(ub.x, y[r + 1] * 0.5f + 0.5f);
                    var ud = new Vector2(ua.x, uc.y);
                    builder.Triangle(0, a, b, c, Level(a), Level(b), Level(c), ua, ub, uc);
                    builder.Triangle(0, a, c, d, Level(a), Level(c), Level(d), ua, uc, ud);
                }
            }

            return builder.ToMesh();
        }

        /// <summary>
        /// Tufts of separate bent blades scattered over <paramref name="size"/> (x, z) metres about the origin.
        /// <paramref name="keepEvery"/> thins the same tufts for the distance, with wider blades to cover as much.
        /// </summary>
        public static Mesh Tufts(Vector2 size, int tufts, int bladesPerTuft, float minHeight, float maxHeight, int seed, int keepEvery = 1)
        {
            var random = new System.Random(seed);
            var builder = new Builder(1);
            int blade = 0;
            for (int i = 0; i < tufts; i++)
            {
                var root = new Vector3(R(random, -0.5f, 0.5f) * size.x, 0f, R(random, -0.5f, 0.5f) * size.y);
                // Squared: mostly short grass with a few taller tufts.
                float tall = R(random, 0f, 1f);
                float tuftHeight = Mathf.Lerp(minHeight, maxHeight, tall * tall);
                for (int b = 0; b < bladesPerTuft; b++)
                {
                    float yaw = R(random, 0f, Mathf.PI * 2f);
                    var lean = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                    Vector3 foot = root + lean * R(random, 0f, 0.035f);
                    float height = tuftHeight * R(random, 0.6f, 1f);
                    float bend = height * R(random, 0.25f, 0.8f);
                    float tint = (random.Next(16) + 0.5f) / 16f;
                    float width = R(random, 0.006f, 0.010f);
                    // Blades are drawn in every case, so the thinned mesh keeps exactly the same ones.
                    if (blade++ % keepEvery != 0)
                    {
                        continue;
                    }

                    if (keepEvery > 1)
                    {
                        width *= 2.2f;
                    }

                    Vector3 side = Vector3.Cross(Vector3.up, lean) * width;
                    Vector3 middle = foot + Vector3.up * (height * 0.6f) + lean * (bend * 0.35f);
                    Vector3 tip = foot + Vector3.up * height + lean * bend;
                    // Lit almost like the ground below, so the tufts belong to the lawn instead of standing out.
                    Vector3 normal = (Vector3.up + lean * 0.35f).normalized;
                    var low = new Vector2(tint, 0.03f);
                    var mid = new Vector2(tint, 0.6f);
                    var high = new Vector2(tint, 0.97f);
                    int first = builder.Vertex(foot - side, normal, low);
                    builder.Vertex(foot + side, normal, low);
                    builder.Vertex(middle + side * 0.8f, normal, mid);
                    builder.Vertex(middle - side * 0.8f, normal, mid);
                    builder.Vertex(tip, normal, high);
                    builder.Indices(0, first, first + 3, first + 2, first, first + 2, first + 1, first + 3, first + 4, first + 2);
                }
            }

            return builder.ToMesh(tangents: false);
        }

        // ---- helpers ----

        /// <summary>Crowns are shaded as one round volume rather than card by card.</summary>
        private static Vector3 CrownNormal(Vector3 point, Vector3 lobe)
        {
            return ((point - lobe).normalized * 0.6f + point.normalized * 0.5f + Vector3.up * 0.25f).normalized;
        }

        private static Vector3 PineNormal(Vector3 point) => (Level(point) * 0.75f + Vector3.up * 0.6f).normalized;

        private static Vector3 Level(Vector3 point) => new Vector3(point.x, 0f, point.z).normalized;

        private static bool IsInside(Vector3 point, List<Vector4> lobes, int except, float scale)
        {
            for (int i = 0; i < lobes.Count; i++)
            {
                if (i != except && (point - (Vector3)lobes[i]).magnitude < lobes[i].w * scale)
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 Around(int i, int sides, float radius, float y)
        {
            float a = Mathf.PI * 2f * (i % sides) / sides;
            return new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
        }

        private static Vector3 Fibonacci(int i, int count, float shift)
        {
            float y = 1f - 2f * (i + 0.5f) / count;
            float ring = Mathf.Sqrt(1f - y * y);
            float a = (i + shift) * 2.39996f;
            return new Vector3(Mathf.Cos(a) * ring, y, Mathf.Sin(a) * ring);
        }

        private static Vector3 RandomUnit(System.Random random)
        {
            return Fibonacci(random.Next(64), 64, R(random, 0f, 1f));
        }

        private static float R(System.Random random, float min, float max) => TrainingFieldDressing.Range(random, min, max);

        private sealed class Builder
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int>[] _indices;

            public Builder(int submeshes)
            {
                _indices = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++)
                {
                    _indices[i] = new List<int>();
                }
            }

            public int Vertex(Vector3 position, Vector3 normal, Vector2 uv)
            {
                _vertices.Add(position);
                _normals.Add(normal);
                _uvs.Add(uv);
                return _vertices.Count - 1;
            }

            public void Indices(int submesh, params int[] indices) => _indices[submesh].AddRange(indices);

            /// <summary>A triangle unwrapped flat on its own face, wound to face along its normals.</summary>
            public void Triangle(int submesh, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
            {
                Vector3 face = Vector3.Cross(b - a, c - a).normalized;
                Triangle(submesh, a, b, c, na, nb, nc, MetricUv.Project(a, face), MetricUv.Project(b, face), MetricUv.Project(c, face));
            }

            public void Triangle(int submesh, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc)
            {
                int first = Vertex(a, na, ua);
                Vertex(b, nb, ub);
                Vertex(c, nc, uc);
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), na + nb + nc) < 0f;
                Indices(submesh, first, first + (flip ? 2 : 1), first + (flip ? 1 : 2));
            }

            public void Card(int submesh, Vector3 centre, Vector3 facing, float spinDegrees, float half, Vector3 normal)
            {
                Quaternion turn = Quaternion.LookRotation(facing) * Quaternion.Euler(0f, 0f, spinDegrees);
                Vector3 x = turn * Vector3.right * half;
                Vector3 y = turn * Vector3.up * half;
                Quad(submesh, centre - x - y, centre + x - y, centre + x + y, centre - x + y, 0f, 1f, normal, normal);
            }

            /// <summary>a and b at texture height v0, c and d at v1; a and d on the texture's left edge.</summary>
            public void Quad(int submesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float v0, float v1, Vector3 n0, Vector3 n1)
            {
                int first = Vertex(a, n0, new Vector2(0f, v0));
                Vertex(b, n0, new Vector2(1f, v0));
                Vertex(c, n1, new Vector2(1f, v1));
                Vertex(d, n1, new Vector2(0f, v1));
                Indices(submesh, first, first + 2, first + 1, first, first + 3, first + 2);
            }

            public Mesh ToMesh(bool tangents = true)
            {
                var mesh = new Mesh { subMeshCount = _indices.Length };
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                for (int i = 0; i < _indices.Length; i++)
                {
                    mesh.SetTriangles(_indices[i], i);
                }

                if (tangents)
                {
                    mesh.RecalculateTangents();
                }

                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
