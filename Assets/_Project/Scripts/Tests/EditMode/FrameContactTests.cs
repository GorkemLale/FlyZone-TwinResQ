using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core.Rules;
using FlyZone.EditorTools;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Parts;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    // Every piece of a frame touches another one and the whole frame holds together: the Iron Man's arm joints hung 4 mm
    // under its top plate and 4 mm over its bottom plate. What hangs under a frame hangs on it: a gimbal's dampers met
    // the rails' level beside the rails, so the gimbal floated 6 mm under them.
    public sealed class FrameContactTests
    {
        // Closer than this (mm), two pieces touch. Pieces that pass through each other touch as well.
        const float Touch = .35f;

        static IEnumerable<string> Frames() => Catalog.Parse(File.ReadAllText("data/parts/catalog.json")).Parts
            .Where(p => p.Slot == "frame").Select(p => p.Id);

        static IEnumerable<string> MultirotorFrames() => Frames().Where(id => !HangarPartModels.IsFpvFrame(id));

        readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created)
                if (o) Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void NoPieceOfAFrameFloats([ValueSource(nameof(Frames))] string frame)
        {
            var host = new GameObject("FrameContact");
            created.Add(host);
            var model = HangarPartModels.BuildRaw(host.transform, new PartDefinitionData { slot = "frame", id = frame });
            var pieces = Pieces(model, model).ToArray();
            Assert.Greater(pieces.Length, 10);
            var loose = Loose(pieces, pieces.Select((_, i) => i).ToArray()).ToArray();
            CollectionAssert.IsEmpty(loose, $"{frame}:\n" + string.Join("\n", loose));
        }

        [Test]
        public void WhatHangsUnderAFrameHangsOnIt([ValueSource(nameof(MultirotorFrames))] string frame)
        {
            var bench = BenchFixture.Create(created);
            bench.Install("frame", frame);
            var drone = bench.Mounts[0].mount.parent;
            var faults = new List<string>();
            foreach (string slot in new[] { "gimbalCamera", "lidar", "companionComputer" })
                foreach (var part in bench.Catalog.Parts.Where(p => p.Slot == slot))
                {
                    Assert.IsTrue(bench.Install(slot, part.Id), part.Id);
                    var frameMount = bench.Mounts.First(m => m.slot == "frame").mount;
                    var mount = bench.Mounts.First(m => m.slot == slot && m.Shows).mount;
                    var pieces = Pieces(frameMount, drone).ToList();
                    int first = pieces.Count;
                    pieces.AddRange(Pieces(mount, drone));
                    // Everything of the part is joined to the frame, through the part's own pieces or straight.
                    var held = Holding(pieces.ToArray());
                    int body = held.Take(first).GroupBy(g => g).OrderByDescending(g => g.Count()).First().Key;
                    foreach (int i in Enumerable.Range(first, pieces.Count - first).Where(i => held[i] != body))
                        faults.Add($"{part.Id} on {frame}: {pieces[i].Name} hangs free, {Nearest(pieces[i], pieces.Take(first)):0.0} mm from the frame");
                    bench.Remove(slot);
                }
            CollectionAssert.IsEmpty(faults, string.Join("\n", faults));
        }

        // ---- geometry ----

        sealed class Piece
        {
            public string Name;
            public Vector3[] V;
            public int[] T;
            public Bounds Box;
            public Bounds[] Tri;
        }

        // The visible meshes under root, in the space of space (mm).
        static IEnumerable<Piece> Pieces(Transform root, Transform space)
        {
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                if (!f.sharedMesh || !f.GetComponent<MeshRenderer>() || !f.GetComponent<MeshRenderer>().enabled) continue;
                var m = space.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var v = f.sharedMesh.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray();
                var t = f.sharedMesh.triangles;
                var tri = new Bounds[t.Length / 3];
                for (int i = 0; i < tri.Length; i++)
                {
                    tri[i] = new Bounds(v[t[3 * i]], Vector3.zero);
                    tri[i].Encapsulate(v[t[3 * i + 1]]);
                    tri[i].Encapsulate(v[t[3 * i + 2]]);
                }
                var box = new Bounds(v[0], Vector3.zero);
                foreach (var p in v) box.Encapsulate(p);
                string name = f.name;
                for (var p = f.transform.parent; p && p != root; p = p.parent) name = p.name + "/" + name;
                yield return new Piece { Name = name, V = v, T = t, Box = box, Tri = tri };
            }
        }

        // The group each piece belongs to: pieces that touch, directly or through others, share one.
        static int[] Holding(Piece[] pieces)
        {
            var group = Enumerable.Range(0, pieces.Length).ToArray();
            int Find(int i) => group[i] == i ? i : group[i] = Find(group[i]);
            for (int a = 0; a < pieces.Length; a++)
                for (int b = a + 1; b < pieces.Length; b++)
                    if (Find(a) != Find(b) && Touches(pieces[a], pieces[b])) group[Find(a)] = Find(b);
            return Enumerable.Range(0, pieces.Length).Select(Find).ToArray();
        }

        // The pieces outside the biggest group, each with how far it is from that group.
        static IEnumerable<string> Loose(Piece[] pieces, int[] all)
        {
            var held = Holding(pieces);
            int main = held.GroupBy(g => g).OrderByDescending(g => g.Count()).First().Key;
            var body = all.Where(i => held[i] == main).Select(i => pieces[i]).ToArray();
            return all.Where(i => held[i] != main).Select(i => $"{pieces[i].Name} floats {Nearest(pieces[i], body):0.0} mm from the rest");
        }

        static bool Touches(Piece a, Piece b)
        {
            var zone = a.Box;
            zone.Expand(2 * Touch);
            if (!zone.Intersects(b.Box)) return false;
            return Near(a, b, Touch) <= Touch || Near(b, a, Touch) <= Touch || Crosses(a, b) || Crosses(b, a);
        }

        // The least distance from a vertex of a to a triangle of b, looked for up to reach.
        static float Near(Piece a, Piece b, float reach)
        {
            float best = float.PositiveInfinity;
            var zone = b.Box;
            zone.Expand(2 * reach);
            var near = a.Box;
            near.Expand(2 * reach);
            var tris = Enumerable.Range(0, b.Tri.Length).Where(i => b.Tri[i].Intersects(near)).ToArray();
            foreach (var v in a.V)
            {
                if (!zone.Contains(v)) continue;
                foreach (int i in tris)
                {
                    var box = b.Tri[i];
                    box.Expand(2 * Mathf.Min(reach, best));
                    if (!box.Contains(v)) continue;
                    float d = (Closest(v, b.V[b.T[3 * i]], b.V[b.T[3 * i + 1]], b.V[b.T[3 * i + 2]]) - v).magnitude;
                    if (d < best) best = d;
                    if (best <= Touch && reach <= Touch) return best;
                }
            }
            return best;
        }

        static float Nearest(Piece a, IEnumerable<Piece> others) =>
            others.Select(b => Mathf.Min(Near(a, b, 80), Near(b, a, 80))).DefaultIfEmpty(float.PositiveInfinity).Min();

        // An edge of a passes through a triangle of b.
        static bool Crosses(Piece a, Piece b)
        {
            var tris = Enumerable.Range(0, b.Tri.Length).Where(i => b.Tri[i].Intersects(a.Box)).ToArray();
            if (tris.Length == 0) return false;
            for (int i = 0; i < a.Tri.Length; i++)
            {
                if (!a.Tri[i].Intersects(b.Box)) continue;
                for (int e = 0; e < 3; e++)
                {
                    Vector3 p = a.V[a.T[3 * i + e]], q = a.V[a.T[3 * i + (e + 1) % 3]];
                    foreach (int j in tris)
                        if (SegmentHits(p, q, b.V[b.T[3 * j]], b.V[b.T[3 * j + 1]], b.V[b.T[3 * j + 2]])) return true;
                }
            }
            return false;
        }

        // Möller–Trumbore, for a segment.
        static bool SegmentHits(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c)
        {
            var dir = q - p;
            Vector3 ab = b - a, ac = c - a, h = Vector3.Cross(dir, ac);
            float det = Vector3.Dot(ab, h);
            if (Mathf.Abs(det) < 1e-9f) return false;
            float inv = 1 / det;
            var s = p - a;
            float u = inv * Vector3.Dot(s, h);
            if (u < 0 || u > 1) return false;
            var qv = Vector3.Cross(s, ab);
            float v = inv * Vector3.Dot(dir, qv);
            if (v < 0 || u + v > 1) return false;
            float t = inv * Vector3.Dot(ac, qv);
            return t > 1e-4f && t < 1 - 1e-4f;
        }

        // The point of triangle abc nearest to p (Ericson, Real-Time Collision Detection 5.1.5).
        static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0) return a;
            var bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0 && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
            var cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0 && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
            float denom = 1 / (va + vb + vc);
            return a + ab * (vb * denom) + ac * (vc * denom);
        }
    }
}
