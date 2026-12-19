using System;
using System.Linq;
using FlyZone.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FlyZone.Tests.EditMode
{
    public class SurfaceTexturesTests
    {
        private const int Size = 64;

        private static readonly (string Name, Func<int, SurfaceMap> Generate)[] Generators =
        {
            ("GrassBlades", SurfaceTextures.GrassBlades),
            ("GrassPatches", SurfaceTextures.GrassPatches),
            ("Concrete", SurfaceTextures.Concrete),
            ("Gravel", SurfaceTextures.Gravel),
            ("Dirt", SurfaceTextures.Dirt),
            ("Plaster", SurfaceTextures.Plaster),
            ("RoofTiles", SurfaceTextures.RoofTiles),
            ("Shingles", SurfaceTextures.Shingles),
            ("Corrugated", SurfaceTextures.Corrugated),
            ("Bark", SurfaceTextures.Bark),
            ("Leaves", SurfaceTextures.Leaves),
            ("Asphalt", SurfaceTextures.Asphalt),
        };

        [Test]
        public void EverySurfaceIsDeterministicAndNotFlat()
        {
            foreach (var (name, generate) in Generators)
            {
                SurfaceMap map = generate(Size);
                SurfaceMap again = generate(Size);
                Assert.That(again.Albedo, Is.EqualTo(map.Albedo), name);
                Assert.That(again.Height, Is.EqualTo(map.Height), name);
                Assert.That(map.Albedo.Max(c => c.g) - map.Albedo.Min(c => c.g), Is.GreaterThan(0.04f), $"{name} is flat.");
                Assert.That(map.Height.All(h => h >= 0f && h <= 1.001f), Is.True, name);
            }
        }

        [Test]
        public void EverySurfaceTilesWithoutASeam()
        {
            foreach (var (name, generate) in Generators)
            {
                SurfaceMap map = generate(Size);
                foreach (bool columns in new[] { true, false })
                {
                    Assert.That(EdgesMeet(map, columns), Is.True,
                        $"{name}: the {(columns ? "left/right" : "top/bottom")} edges do not meet.");
                }
            }
        }

        [Test]
        public void LeafCardsAreCutOutAndTheirShapeStaysInsideTheCard()
        {
            foreach (Func<int, SurfaceMap> generate in new Func<int, SurfaceMap>[] { SurfaceTextures.LeafSpray, SurfaceTextures.PineBranch })
            {
                const int size = 128;
                SurfaceMap map = generate(size);
                Assert.That(generate(size).Albedo, Is.EqualTo(map.Albedo));
                float covered = map.Albedo.Average(c => c.a);
                Assert.That(covered, Is.InRange(0.15f, 0.75f));
                for (int i = 0; i < size; i++)
                {
                    Assert.That(map.Albedo[map.Index(0, i)].a, Is.Zero, "A leaf cut off at the edge would show the card.");
                    Assert.That(map.Albedo[map.Index(size - 1, i)].a, Is.Zero);
                    Assert.That(map.Albedo[map.Index(i, size - 1)].a, Is.Zero);
                }
            }
        }

        [Test]
        public void TheSeamCheckCatchesATextureThatDoesNotWrap()
        {
            var ramp = new SurfaceMap(Size);
            for (int i = 0; i < ramp.Albedo.Length; i++)
            {
                ramp.Albedo[i] = Color.white * ((float)(i % Size) / Size);
            }

            Assert.That(EdgesMeet(ramp, columns: true), Is.False);
        }

        /// <summary>True when the step across the tile edge is no rougher than the roughest step inside the tile.
        /// The margin covers brick-like patterns, whose rows differ by a random shade.</summary>
        private static bool EdgesMeet(SurfaceMap map, bool columns)
        {
            float roughest = Enumerable.Range(0, map.Size - 1).Max(i => Step(map, i, columns));
            return Step(map, map.Size - 1, columns) <= roughest * 1.5f + 0.01f;
        }

        /// <summary>Mean change in green from line i to the next one, wrapping at the last.</summary>
        private static float Step(SurfaceMap map, int i, bool columns)
        {
            return Enumerable.Range(0, map.Size).Average(j => columns
                ? Mathf.Abs(map.Albedo[map.Index(i, j)].g - map.Albedo[map.Index(i + 1, j)].g)
                : Mathf.Abs(map.Albedo[map.Index(j, i)].g - map.Albedo[map.Index(j, i + 1)].g));
        }

        [Test]
        public void ADetailMapKeepsTheMaterialsOwnColour()
        {
            SurfaceMap map = SurfaceTextures.GrassBlades(Size).AsDetail();
            Assert.That(map.Albedo.Average(c => c.r), Is.EqualTo(0.5f).Within(0.005f));
            Assert.That(map.Albedo.Average(c => c.g), Is.EqualTo(0.5f).Within(0.005f));
            Assert.That(map.Albedo.Average(c => c.b), Is.EqualTo(0.5f).Within(0.005f));
        }

        [Test]
        public void NormalsPointAwayFromTheSlope()
        {
            var map = new SurfaceMap(8);
            Assert.That(map.Normals(0.1f)[0], Is.EqualTo(new Color(0.5f, 0.5f, 1f, 1f)), "A flat surface faces straight out.");
            map.Height[map.Index(4, 4)] = 1f;
            Color[] normals = map.Normals(0.1f);
            Assert.That(normals[map.Index(3, 4)].r, Is.LessThan(0.5f), "Left of a bump the surface leans left.");
            Assert.That(normals[map.Index(5, 4)].r, Is.GreaterThan(0.5f));
            Assert.That(normals[map.Index(4, 5)].g, Is.GreaterThan(0.5f));
        }

        [Test]
        public void MetricUvs_UseWorldMetresAndFollowTheSlope()
        {
            Assert.That(MetricUv.Project(new Vector3(7f, 0f, -3f), Vector3.up), Is.EqualTo(new Vector2(7f, -3f)));

            Vector2 wall = MetricUv.Project(new Vector3(5f, 2f, 0f), Vector3.back);
            Assert.That(wall.y, Is.EqualTo(2f).Within(1e-4f), "Up the wall is +v.");
            Assert.That(Mathf.Abs(wall.x), Is.EqualTo(5f).Within(1e-4f));

            // A 45 degree roof: 1 m out and 1 m up is sqrt(2) m of tiles.
            Vector3 normal = new Vector3(1f, 1f, 0f).normalized;
            float eaves = MetricUv.Project(new Vector3(1f, 0f, 0f), normal).y;
            float ridge = MetricUv.Project(new Vector3(0f, 1f, 0f), normal).y;
            Assert.That(ridge - eaves, Is.EqualTo(Mathf.Sqrt(2f)).Within(1e-4f));
        }

        [Test]
        public void EverySurfacedMaterialHasItsTexturesAndANormalMap()
        {
            TrainingFieldAssets.BeginBuild();
            foreach (var entry in TrainingFieldAssets.Specs.Where(e => e.Value.Surface != TrainingFieldAssets.Surface.None))
            {
                Material material = TrainingFieldAssets.Get(entry.Key);
                bool grass = entry.Value.Surface == TrainingFieldAssets.Surface.Grass;
                Assert.That(material.GetTexture("_BaseMap"), Is.Not.Null, entry.Key);
                if (TrainingFieldAssets.HasNormalMap(entry.Value.Surface))
                {
                    Assert.That(material.GetTexture(grass ? "_DetailNormalMap" : "_BumpMap"), Is.Not.Null, entry.Key);
                    Assert.That(material.IsKeywordEnabled(grass ? "_DETAIL_MULX2" : "_NORMALMAP"), Is.True, entry.Key);
                }

                Vector2 tiling = material.GetTextureScale("_BaseMap");
                if (grass)
                {
                    tiling = Vector2.Scale(tiling, material.GetTextureScale("_DetailAlbedoMap"));
                }

                Assert.That(1f / tiling.x, Is.EqualTo(entry.Value.Tile.x).Within(1e-3f), entry.Key);
            }
        }

        [Test]
        public void AnOrdinaryBuildLeavesAHandTunedMaterialAlone()
        {
            TrainingFieldAssets.BeginBuild();
            Material material = TrainingFieldAssets.Get(TrainingFieldAssets.Grass);
            Color original = material.GetColor("_BaseColor");
            try
            {
                material.SetColor("_BaseColor", Color.magenta);
                TrainingFieldAssets.BeginBuild();
                Assert.That(TrainingFieldAssets.Get(TrainingFieldAssets.Grass).GetColor("_BaseColor"), Is.EqualTo(Color.magenta));
            }
            finally
            {
                material.SetColor("_BaseColor", original);
                // The asset is back to what is on disk; do not let the test save it again.
                EditorUtility.ClearDirty(material);
            }
        }
    }
}
