using System.Collections.Generic;
using System.Linq;
using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public class TrainingFieldDressingTests
    {
        [Test]
        public void FlightCorridor_CoversEveryGateAndThePad()
        {
            Rect corridor = TrainingFieldDressing.FlightCorridor;
            foreach (TrainingFieldLayout.GatePose gate in TrainingFieldLayout.Gates)
            {
                Rect inner = TrainingFieldDressing.Expand(corridor, -TrainingFieldDressing.CorridorMargin + 0.01f);
                Assert.That(inner.Contains(new Vector2(gate.BasePosition.x, gate.BasePosition.z)), gate.Name);
            }

            Assert.That(corridor.Overlaps(TrainingFieldDressing.ApronArea), Is.True);
        }

        [Test]
        public void Props_StayOutOfTheFlightCorridorAndApron()
        {
            foreach (PropSpec prop in TrainingFieldDressing.Props)
            {
                Assert.That(prop.Footprint.Overlaps(TrainingFieldDressing.FlightCorridor), Is.False,
                    $"{prop.Name} stands in the flight corridor.");
                Assert.That(prop.Footprint.Overlaps(TrainingFieldDressing.ApronArea), Is.False,
                    $"{prop.Name} stands on the pad apron.");
            }
        }

        [Test]
        public void Props_LieInsideThePerimeterAndGround()
        {
            Rect inside = TrainingFieldDressing.Expand(TrainingFieldDressing.PerimeterArea, -0.25f);
            float halfGround = TrainingFieldLayout.GroundWidth * 0.5f;
            foreach (PropSpec prop in TrainingFieldDressing.Props)
            {
                Rect f = prop.Footprint;
                Assert.That(inside.Contains(f.min) && inside.Contains(f.max), Is.True, $"{prop.Name} crosses the perimeter.");
                Assert.That(Mathf.Abs(f.xMin) <= halfGround && Mathf.Abs(f.xMax) <= halfGround, Is.True, prop.Name);
                Assert.That(prop.Height, Is.GreaterThan(0f), prop.Name);
            }
        }

        [Test]
        public void Props_StandOnTheGroundOrOnAnotherProp_AndDoNotOverlap()
        {
            PropSpec[] props = TrainingFieldDressing.Props;
            Assert.That(props.Select(p => p.Name).Distinct().Count(), Is.EqualTo(props.Length), "Prop names must be unique.");

            foreach (PropSpec prop in props)
            {
                if (prop.BaseY > 0f)
                {
                    bool supported = props.Any(o => !o.Name.Equals(prop.Name)
                        && Mathf.Abs(o.TopY - prop.BaseY) < 0.001f
                        && o.Footprint.Contains(prop.Center));
                    Assert.That(supported, Is.True, $"{prop.Name} floats at y = {prop.BaseY}.");
                }
                else
                {
                    Assert.That(prop.BaseY, Is.EqualTo(0f), prop.Name);
                }
            }

            for (int i = 0; i < props.Length; i++)
            {
                for (int j = i + 1; j < props.Length; j++)
                {
                    bool stacked = Mathf.Abs(props[i].BaseY - props[j].BaseY) > 0.001f;
                    if (!stacked)
                    {
                        Assert.That(props[i].Footprint.Overlaps(props[j].Footprint), Is.False,
                            $"{props[i].Name} overlaps {props[j].Name}.");
                    }
                }
            }
        }

        [Test]
        public void GroundPatches_DoNotOverlapEachOther()
        {
            GroundPatch[] patches = TrainingFieldDressing.GroundPatches;
            for (int i = 0; i < patches.Length; i++)
            {
                for (int j = i + 1; j < patches.Length; j++)
                {
                    Assert.That(patches[i].Area.Overlaps(patches[j].Area), Is.False,
                        $"{patches[i].Name} overlaps {patches[j].Name} (z-fighting).");
                }
            }

            Assert.That(TrainingFieldDressing.PatchTopY, Is.LessThan(TrainingFieldDressing.MarkingTopY));
            Assert.That(TrainingFieldDressing.ApronTopY, Is.LessThan(TrainingFieldLayout.LandingPadHeight));
        }

        [Test]
        public void Trees_AreDeterministicSpacedAndClearOfTheTrainingArea()
        {
            TreeSpec[] first = TrainingFieldDressing.BuildTrees();
            TreeSpec[] second = TrainingFieldDressing.BuildTrees();
            Assert.That(first.Length, Is.GreaterThanOrEqualTo(100));
            Assert.That(second.Length, Is.EqualTo(first.Length));

            for (int i = 0; i < first.Length; i++)
            {
                Assert.That(second[i].Position, Is.EqualTo(first[i].Position));
                Assert.That(second[i].Height, Is.EqualTo(first[i].Height));

                Vector2 p = first[i].Position;
                Assert.That(TrainingFieldDressing.FlightCorridor.Contains(p), Is.False, $"Tree {i} in the corridor.");
                foreach (PropSpec prop in TrainingFieldDressing.Props)
                {
                    Assert.That(prop.Footprint.Contains(p), Is.False, $"Tree {i} inside {prop.Name}.");
                }

                for (int j = i + 1; j < first.Length; j++)
                {
                    float d = Vector2.Distance(p, first[j].Position);
                    Assert.That(d, Is.GreaterThanOrEqualTo(TrainingFieldDressing.TreeMinSpacing - 0.0001f),
                        $"Trees {i} and {j} are {d:F2} m apart.");
                }
            }
        }

        [Test]
        public void Perimeter_LeavesAGapForTheRoadAndHasPostsOnEverySide()
        {
            Vector2[] posts = TrainingFieldDressing.BuildPerimeterPosts();
            float h = TrainingFieldDressing.PerimeterHalfExtent;
            Assert.That(posts.Any(TrainingFieldDressing.IsInRoadGap), Is.False);
            Assert.That(posts.Count(p => Mathf.Approximately(p.y, -h)), Is.GreaterThan(5));
            Assert.That(posts.Count(p => Mathf.Approximately(p.y, h)), Is.GreaterThan(5));
            Assert.That(posts.Count(p => Mathf.Approximately(p.x, -h)), Is.GreaterThan(5));
            Assert.That(posts.Count(p => Mathf.Approximately(p.x, h)), Is.GreaterThan(5));

            var ropes = TrainingFieldDressing.BuildPerimeterRopes();
            var roadMid = new Vector2(TrainingFieldDressing.RoadCenterX, -h);
            foreach (var rope in ropes)
            {
                bool onSouth = Mathf.Approximately(rope.Start.y, -h) && Mathf.Approximately(rope.End.y, -h);
                if (onSouth)
                {
                    float min = Mathf.Min(rope.Start.x, rope.End.x);
                    float max = Mathf.Max(rope.Start.x, rope.End.x);
                    Assert.That(roadMid.x > min && roadMid.x < max, Is.False, "A rope crosses the road.");
                }
            }
        }

        [Test]
        public void Hills_AreDeterministicAndBeyondTheField()
        {
            HillSpec[] a = TrainingFieldDressing.BuildHills();
            HillSpec[] b = TrainingFieldDressing.BuildHills();
            Assert.That(a.Length, Is.EqualTo(TrainingFieldDressing.HillCount));
            for (int i = 0; i < a.Length; i++)
            {
                Assert.That(b[i].Position, Is.EqualTo(a[i].Position));
                float r = new Vector2(a[i].Position.x, a[i].Position.z).magnitude;
                Assert.That(r - a[i].Scale.x * 0.5f, Is.GreaterThan(TrainingFieldDressing.TreeBandOuter));
            }
        }

        [Test]
        public void TileableNoise_WrapsAtThePeriodAndStaysInRange()
        {
            const int period = 8;
            for (int i = 0; i < 50; i++)
            {
                float x = i * 0.37f;
                float y = i * 0.53f;
                float v = TileableNoise.Sample(x, y, period, 3);
                Assert.That(v, Is.InRange(0f, 1f));
                Assert.That(TileableNoise.Sample(x + period, y, period, 3), Is.EqualTo(v).Within(1e-5f));
                Assert.That(TileableNoise.Sample(x, y - period, period, 3), Is.EqualTo(v).Within(1e-5f));
            }

            float[] grid = TileableNoise.Generate(32, 2, 3, 7);
            Assert.That(grid, Is.EqualTo(TileableNoise.Generate(32, 2, 3, 7)));
            Assert.That(grid.All(v => v >= 0f && v <= 1f), Is.True);
            Assert.That(grid.Max() - grid.Min(), Is.GreaterThan(0.2f), "Noise should not be flat.");
        }

        [Test]
        public void LowPolyMeshes_HaveUnitBoundsAndOutwardNormals()
        {
            Mesh cone = LowPolyMeshes.Cone(12);
            Assert.That(cone.bounds.min.y, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(cone.bounds.max.y, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(cone.bounds.size.x, Is.EqualTo(1f).Within(0.01f));

            Mesh prism = LowPolyMeshes.Prism();
            Assert.That(prism.bounds.size, Is.EqualTo(Vector3.one));
            Assert.That(prism.bounds.min.y, Is.EqualTo(0f).Within(1e-5f));

            Mesh rock = LowPolyMeshes.Rock(11, 0.18f);
            Assert.That(rock.triangles.Length / 3, Is.EqualTo(80));

            foreach (Mesh mesh in new[] { cone, prism, rock })
            {
                Vector3 centre = mesh.bounds.center;
                Vector3[] v = mesh.vertices;
                int[] t = mesh.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                    Vector3 normal = Vector3.Cross(b - a, c - a);
                    Vector3 outward = (a + b + c) / 3f - centre;
                    Assert.That(Vector3.Dot(normal, outward), Is.GreaterThan(0f), $"{mesh.name} triangle {i / 3} faces inward.");
                }

                Object.DestroyImmediate(mesh);
            }
        }
    }
}
