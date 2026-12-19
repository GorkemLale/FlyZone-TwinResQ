using System;
using System.Collections.Generic;
using System.Linq;
using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public class FoliageTests
    {
        private readonly List<Mesh> _meshes = new List<Mesh>();

        [TearDown]
        public void TearDown()
        {
            _meshes.ForEach(UnityEngine.Object.DestroyImmediate);
            _meshes.Clear();
        }

        private Mesh Keep(Mesh mesh)
        {
            _meshes.Add(mesh);
            return mesh;
        }

        [Test]
        public void Crowns_AreDeterministicWithinBudgetAndFillTheOldShape()
        {
            foreach (var (generate, centre) in new (Func<int, Mesh>, Vector3)[]
                     {
                         (FoliageMeshes.BroadleafCrown, Vector3.zero),
                         (FoliageMeshes.PineCrown, new Vector3(0f, 0.5f, 0f)),
                     })
            {
                Mesh mesh = Keep(generate(7));
                Assert.That(Keep(generate(7)).vertices, Is.EqualTo(mesh.vertices));
                Assert.That(Keep(generate(8)).vertices, Is.Not.EqualTo(mesh.vertices), "Variants must differ.");

                Assert.That(mesh.subMeshCount, Is.EqualTo(2));
                Assert.That(mesh.GetTriangles(FoliageMeshes.CoreSubmesh), Is.Not.Empty);
                Assert.That(mesh.GetTriangles(FoliageMeshes.CardSubmesh), Is.Not.Empty);
                Assert.That(mesh.triangles.Length / 3, Is.LessThan(1000));

                Assert.That(mesh.bounds.center, Is.EqualTo(centre).Using<Vector3>((a, b) => (a - b).magnitude < 0.12f ? 0 : 1));
                Assert.That(mesh.bounds.size.x, Is.InRange(0.8f, 1.3f));
                Assert.That(mesh.bounds.size.y, Is.InRange(0.8f, 1.2f));
                Assert.That(mesh.normals.All(n => Mathf.Abs(n.magnitude - 1f) < 1e-3f), Is.True);
            }
        }

        [Test]
        public void Trunk_TapersFromAFlaredRoot()
        {
            Vector3[] vertices = Keep(FoliageMeshes.Trunk()).vertices;
            float root = vertices.Where(v => v.y < -0.99f).Max(v => new Vector2(v.x, v.z).magnitude);
            float top = vertices.Where(v => v.y > 0.99f).Max(v => new Vector2(v.x, v.z).magnitude);
            Assert.That(root, Is.GreaterThan(top * 2f));
        }

        [Test]
        public void Tufts_StandOnTheGroundInsideTheirAreaAndThinOutWithDistance()
        {
            var size = new Vector2(3f, 3f);
            Mesh near = Keep(FoliageMeshes.Tufts(size, 100, 5, 0.04f, 0.17f, 5));
            Mesh far = Keep(FoliageMeshes.Tufts(size, 100, 5, 0.04f, 0.17f, 5, keepEvery: 4));
            Assert.That(near.triangles.Length, Is.EqualTo(100 * 5 * 9));
            Assert.That(far.triangles.Length * 4, Is.EqualTo(near.triangles.Length));
            Assert.That(near.bounds.min.y, Is.Zero);
            Assert.That(near.bounds.max.y, Is.LessThanOrEqualTo(0.171f), "Rough grass stays below knee height.");
            Assert.That(near.bounds.extents.x, Is.LessThan(size.x * 0.5f + 0.2f));

            // The far mesh is a subset of the same blades, so nothing jumps at the switch.
            var tips = new HashSet<Vector3>(near.vertices.Where((_, i) => i % 5 == 4));
            Assert.That(far.vertices.Where((_, i) => i % 5 == 4).All(tips.Contains), Is.True);
        }

        [Test]
        public void RoughGrass_StaysOffTheMownStripHardGroundAndTrainingMarks()
        {
            List<Vector2> cells = GrassTufts.Cells();
            Assert.That(cells.Count, Is.InRange(200, 432));
            foreach (Vector2 center in cells)
            {
                var cell = new Rect(center - Vector2.one * 1.49f, Vector2.one * 2.98f);
                foreach (GroundPatch patch in TrainingFieldDressing.GroundPatches)
                {
                    Assert.That(patch.Area.Overlaps(cell), Is.False, $"Cell {center} grows on {patch.Name}.");
                }

                foreach (PropSpec prop in TrainingFieldDressing.Props.Where(p => p.Kind == PropKind.HoverBox || p.Kind == PropKind.SearchMarker))
                {
                    Assert.That(prop.Footprint.Overlaps(cell), Is.False, $"Cell {center} hides {prop.Name}.");
                }
            }
        }

        [Test]
        public void Fringes_RunBesideHardGroundAndNeverOnIt()
        {
            List<GrassTufts.Fringe> fringes = GrassTufts.Fringes();
            Assert.That(fringes.Count, Is.GreaterThan(30));
            foreach (GrassTufts.Fringe fringe in fringes)
            {
                Assert.That(TrainingFieldDressing.ApronArea.Overlaps(fringe.Area), Is.False, "The pad apron stays clean.");
                foreach (GroundPatch patch in TrainingFieldDressing.GroundPatches.Where(p => p.Surface != GroundSurface.Mown))
                {
                    Assert.That(patch.Area.Overlaps(fringe.Area), Is.False, $"Fringe at {fringe.Center} grows on {patch.Name}.");
                }
            }
        }

        [Test]
        public void Clumps_GrowAtBothFeetOfEveryGate()
        {
            List<Vector2> clumps = GrassTufts.Clumps();
            foreach (TrainingFieldLayout.GatePose gate in TrainingFieldLayout.Gates)
            {
                var foot = new Vector2(gate.BasePosition.x, gate.BasePosition.z);
                Assert.That(clumps.Count(c => (c - foot).magnitude < TrainingFieldLayout.GateOpeningWidth), Is.EqualTo(2), gate.Name);
            }
        }
    }
}
