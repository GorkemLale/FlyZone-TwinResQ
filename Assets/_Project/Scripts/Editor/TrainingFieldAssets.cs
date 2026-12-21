using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Materials, surface textures and the low-poly meshes used by <see cref="TrainingFieldSceneBuilder"/>.
    /// Materials and textures are created only when missing, so hand tuning in the editor survives a rebuild;
    /// <see cref="RewriteMaterials"/> puts them back to the values in this file.
    /// Meshes are regenerated in place (GUID kept) because they come from code.
    /// </summary>
    internal static class TrainingFieldAssets
    {
        public const string MaterialFolder = "Assets/_Project/Art/Materials/TrainingField";
        public const string TextureFolder = "Assets/_Project/Art/Textures/TrainingField";
        public const string MeshFolder = "Assets/_Project/Art/Models/TrainingField";
        public const string SkyboxMaterialPath = MaterialFolder + "/TF_Sky.mat";

        public const string Grass = "Grass";
        public const string GrassMown = "GrassMown";
        public const string GrassMownDark = "GrassMownDark";
        public const string GrassFar = "GrassFar";
        public const string Concrete = "Concrete";
        public const string Gravel = "Gravel";
        public const string Dirt = "Dirt";
        public const string PadDark = "PadDark";
        public const string PaintWhite = "PaintWhite";
        public const string PaintYellow = "PaintYellow";
        public const string SafetyOrange = "SafetyOrange";
        public const string SignalRed = "SignalRed";
        public const string GateGreen = "GateGreen";
        public const string GateBlue = "GateBlue";
        public const string GateYellow = "GateYellow";
        public const string GateRed = "GateRed";
        public const string GateFoot = "GateFoot";
        public const string Metal = "Metal";
        public const string MetalDark = "MetalDark";
        public const string Rubber = "Rubber";
        public const string Glass = "Glass";
        public const string PlasterWarm = "PlasterWarm";
        public const string PlasterCool = "PlasterCool";
        public const string PlasterSand = "PlasterSand";
        public const string RoofTerracotta = "RoofTerracotta";
        public const string RoofSlate = "RoofSlate";
        public const string WarehouseWall = "WarehouseWall";
        public const string Rubble = "Rubble";
        public const string RubbleDark = "RubbleDark";
        public const string ContainerBlue = "ContainerBlue";
        public const string ContainerRed = "ContainerRed";
        public const string ContainerGreen = "ContainerGreen";
        public const string ContainerYellow = "ContainerYellow";
        public const string VehicleWhite = "VehicleWhite";
        public const string VehicleBlue = "VehicleBlue";
        public const string CanopyBlue = "CanopyBlue";
        public const string TankWhite = "TankWhite";
        public const string Bark = "Bark";
        public const string Foliage = "Foliage";
        public const string FoliageDark = "FoliageDark";
        public const string LeafCard = "LeafCard";
        public const string PineCard = "PineCard";
        public const string GrassBlade = "GrassBlade";
        public const string Hill = "Hill";
        public const string MannequinSkin = "MannequinSkin";

        public static readonly string[] GateMaterials = { GateGreen, GateBlue, GateYellow, GateRed };
        public static readonly string[] ContainerMaterials = { ContainerBlue, ContainerRed, ContainerGreen, ContainerYellow };

        /// <summary>How a material uses its surface: what it is made of, how large one tile is and how deep the relief reads.</summary>
        internal readonly struct MaterialSpec
        {
            public readonly Color Color;
            public readonly float Smoothness;
            public readonly Surface Surface;
            public readonly Vector2 Tile;
            public readonly float Relief;

            /// <summary>The tile is in metres and the mesh needs <see cref="MetricUv"/>; otherwise it is in the mesh's own UV units.</summary>
            public readonly bool Metric;

            public MaterialSpec(Color color, float smoothness, Surface surface = Surface.None, float tile = 1f,
                float relief = 1f, bool metric = true, float tileV = 0f)
            {
                Color = color;
                Smoothness = smoothness;
                Surface = surface;
                Tile = new Vector2(tile, tileV > 0f ? tileV : tile);
                Relief = relief;
                Metric = metric && surface != Surface.None;
            }
        }

        internal enum Surface
        {
            None,
            Grass,
            Concrete,
            Gravel,
            Dirt,
            Plaster,
            RoofTiles,
            Shingles,
            Corrugated,
            Bark,
            Leaves,
            Asphalt,
            LeafSpray,
            PineBranch,
            BladeRamp,
        }

        /// <summary>One generated texture set. <see cref="Depth"/> is the relief's full height as a fraction of the tile; 0 means no normal map.</summary>
        private readonly struct SurfaceSpec
        {
            public readonly int Size;
            public readonly float Depth;
            public readonly Func<int, SurfaceMap> Generate;

            /// <summary>The colour map's alpha cuts the shape out (leaves and needles).</summary>
            public readonly bool Cutout;

            public SurfaceSpec(int size, float depth, Func<int, SurfaceMap> generate, bool cutout = false)
            {
                Cutout = cutout;
                Size = size;
                Depth = depth;
                Generate = generate;
            }
        }

        private static readonly Dictionary<Surface, SurfaceSpec> Surfaces = new Dictionary<Surface, SurfaceSpec>
        {
            { Surface.Grass, new SurfaceSpec(1024, 0.006f, size => SurfaceTextures.GrassBlades(size).AsDetail()) },
            { Surface.Concrete, new SurfaceSpec(1024, 0.0015f, SurfaceTextures.Concrete) },
            { Surface.Gravel, new SurfaceSpec(1024, 0.010f, SurfaceTextures.Gravel) },
            { Surface.Dirt, new SurfaceSpec(1024, 0.012f, SurfaceTextures.Dirt) },
            { Surface.Plaster, new SurfaceSpec(512, 0.004f, SurfaceTextures.Plaster) },
            { Surface.RoofTiles, new SurfaceSpec(512, 0.030f, SurfaceTextures.RoofTiles) },
            { Surface.Shingles, new SurfaceSpec(512, 0.012f, SurfaceTextures.Shingles) },
            { Surface.Corrugated, new SurfaceSpec(512, 0.030f, SurfaceTextures.Corrugated) },
            { Surface.Bark, new SurfaceSpec(512, 0.030f, SurfaceTextures.Bark) },
            { Surface.Leaves, new SurfaceSpec(512, 0.030f, SurfaceTextures.Leaves) },
            { Surface.Asphalt, new SurfaceSpec(512, 0.004f, SurfaceTextures.Asphalt) },
            { Surface.LeafSpray, new SurfaceSpec(512, 0f, SurfaceTextures.LeafSpray, cutout: true) },
            { Surface.PineBranch, new SurfaceSpec(512, 0f, SurfaceTextures.PineBranch, cutout: true) },
            { Surface.BladeRamp, new SurfaceSpec(64, 0f, SurfaceTextures.BladeRamp) },
        };

        /// <summary>Side of one tile of the soft grass colour patches, in metres.</summary>
        internal const float GrassPatchTile = 36f;
        private const float MatteSmoothness = 0.05f;
        private const float CutoutThreshold = 0.4f;
        private const string GrassPatchesName = "GrassPatches";

        internal static readonly Dictionary<string, MaterialSpec> Specs = new Dictionary<string, MaterialSpec>
        {
            { Grass, new MaterialSpec(Rgb(0.44f, 0.55f, 0.29f), 0.05f, Surface.Grass, 2.4f) },
            { GrassMown, new MaterialSpec(Rgb(0.55f, 0.66f, 0.36f), 0.05f, Surface.Grass, 1.8f, relief: 0.6f) },
            { GrassMownDark, new MaterialSpec(Rgb(0.46f, 0.57f, 0.31f), 0.05f, Surface.Grass, 1.8f, relief: 0.6f) },
            { GrassFar, new MaterialSpec(Rgb(0.43f, 0.54f, 0.29f), 0.0f, Surface.Grass, 2.4f) },
            { Concrete, new MaterialSpec(Rgb(0.66f, 0.66f, 0.63f), 0.1f, Surface.Concrete, 3f) },
            { Gravel, new MaterialSpec(Rgb(0.82f, 0.79f, 0.73f), 0.05f, Surface.Gravel, 1.6f) },
            { Dirt, new MaterialSpec(Rgb(0.68f, 0.57f, 0.44f), 0.05f, Surface.Dirt, 3f) },
            { PadDark, new MaterialSpec(Rgb(0.20f, 0.22f, 0.24f), 0.2f, Surface.Asphalt, 1f) },
            { PaintWhite, new MaterialSpec(Rgb(0.93f, 0.93f, 0.90f), 0.2f) },
            { PaintYellow, new MaterialSpec(Rgb(0.98f, 0.78f, 0.12f), 0.2f) },
            { SafetyOrange, new MaterialSpec(Rgb(0.96f, 0.45f, 0.10f), 0.25f) },
            { SignalRed, new MaterialSpec(Rgb(0.85f, 0.18f, 0.15f), 0.25f) },
            { GateGreen, new MaterialSpec(Rgb(0.20f, 0.78f, 0.38f), 0.3f) },
            { GateBlue, new MaterialSpec(Rgb(0.18f, 0.48f, 0.95f), 0.3f) },
            { GateYellow, new MaterialSpec(Rgb(0.98f, 0.80f, 0.12f), 0.3f) },
            { GateRed, new MaterialSpec(Rgb(0.92f, 0.24f, 0.20f), 0.3f) },
            { GateFoot, new MaterialSpec(Rgb(0.16f, 0.16f, 0.18f), 0.2f) },
            { Metal, new MaterialSpec(Rgb(0.62f, 0.64f, 0.67f), 0.5f) },
            { MetalDark, new MaterialSpec(Rgb(0.30f, 0.31f, 0.33f), 0.4f) },
            { Rubber, new MaterialSpec(Rgb(0.08f, 0.08f, 0.09f), 0.1f) },
            { Glass, new MaterialSpec(Rgb(0.14f, 0.20f, 0.27f), 0.8f) },
            { PlasterWarm, new MaterialSpec(Rgb(0.88f, 0.82f, 0.72f), 0.1f, Surface.Plaster, 2f) },
            { PlasterCool, new MaterialSpec(Rgb(0.76f, 0.80f, 0.82f), 0.1f, Surface.Plaster, 2f) },
            { PlasterSand, new MaterialSpec(Rgb(0.86f, 0.74f, 0.55f), 0.1f, Surface.Plaster, 2f) },
            { RoofTerracotta, new MaterialSpec(Rgb(0.84f, 0.50f, 0.37f), 0.15f, Surface.RoofTiles, 1.8f) },
            { RoofSlate, new MaterialSpec(Rgb(0.42f, 0.44f, 0.48f), 0.2f, Surface.Shingles, 2f) },
            { WarehouseWall, new MaterialSpec(Rgb(0.55f, 0.62f, 0.66f), 0.3f, Surface.Corrugated, 1.4f) },
            { Rubble, new MaterialSpec(Rgb(0.62f, 0.60f, 0.56f), 0.05f, Surface.Concrete, 3f) },
            { RubbleDark, new MaterialSpec(Rgb(0.42f, 0.40f, 0.38f), 0.05f, Surface.Concrete, 3f) },
            { ContainerBlue, new MaterialSpec(Rgb(0.16f, 0.36f, 0.62f), 0.3f, Surface.Corrugated, 1.12f) },
            { ContainerRed, new MaterialSpec(Rgb(0.66f, 0.21f, 0.16f), 0.3f, Surface.Corrugated, 1.12f) },
            { ContainerGreen, new MaterialSpec(Rgb(0.21f, 0.46f, 0.32f), 0.3f, Surface.Corrugated, 1.12f) },
            { ContainerYellow, new MaterialSpec(Rgb(0.88f, 0.66f, 0.16f), 0.3f, Surface.Corrugated, 1.12f) },
            { VehicleWhite, new MaterialSpec(Rgb(0.92f, 0.92f, 0.93f), 0.6f) },
            { VehicleBlue, new MaterialSpec(Rgb(0.22f, 0.32f, 0.52f), 0.6f) },
            { CanopyBlue, new MaterialSpec(Rgb(0.20f, 0.42f, 0.78f), 0.2f) },
            { TankWhite, new MaterialSpec(Rgb(0.85f, 0.88f, 0.90f), 0.4f) },
            { Bark, new MaterialSpec(Rgb(0.56f, 0.43f, 0.32f), 0.05f, Surface.Bark, 0.5f, metric: false, tileV: 0.35f) },
            { Foliage, new MaterialSpec(Rgb(0.62f, 0.82f, 0.44f), 0.05f, Surface.Leaves, 0.6f, metric: false) },
            { FoliageDark, new MaterialSpec(Rgb(0.45f, 0.68f, 0.42f), 0.05f, Surface.Leaves, 0.5f, metric: false) },
            { LeafCard, new MaterialSpec(Rgb(0.52f, 0.68f, 0.35f), 0.05f, Surface.LeafSpray, metric: false) },
            { PineCard, new MaterialSpec(Rgb(0.38f, 0.56f, 0.35f), 0.05f, Surface.PineBranch, metric: false) },
            { GrassBlade, new MaterialSpec(Rgb(0.49f, 0.61f, 0.32f), 0.05f, Surface.BladeRamp, metric: false) },
            { MannequinSkin, new MaterialSpec(Rgb(0.80f, 0.62f, 0.48f), 0.25f) },
            { Hill, new MaterialSpec(Rgb(0.58f, 0.70f, 0.46f), 0.0f, Surface.Leaves, 0.22f, metric: false) },
        };

        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        public static IEnumerable<string> MaterialNames => Specs.Keys;

        public static string MaterialPath(string name) => $"{MaterialFolder}/TF_{name}.mat";

        /// <summary>Clears the per-build cache; call once before building the scene.</summary>
        public static void BeginBuild()
        {
            Cache.Clear();
        }

        public static Material Get(string name)
        {
            if (Cache.TryGetValue(name, out Material cached) && cached != null)
            {
                return cached;
            }

            if (!Specs.TryGetValue(name, out MaterialSpec spec))
            {
                throw new ArgumentException($"[FlyZone] Unknown TrainingField material '{name}'.", nameof(name));
            }

            string path = MaterialPath(name);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                EnsureFolder(MaterialFolder);
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "TF_" + name };
                Apply(material, spec);
                AssetDatabase.CreateAsset(material, path);
            }

            Cache[name] = material;
            return material;
        }

        /// <summary>True when <paramref name="material"/> is a field material whose tile size is in metres.</summary>
        public static bool NeedsMetricUv(Material material)
        {
            return material != null && material.name.StartsWith("TF_", StringComparison.Ordinal)
                && Specs.TryGetValue(material.name.Substring(3), out MaterialSpec spec) && spec.Metric;
        }

        /// <summary>
        /// Regenerates every surface texture and puts every field material back to its spec in this file, keeping
        /// GUIDs. Overwrites hand tuning, so it is a separate menu item and not part of the scene build.
        /// </summary>
        [MenuItem("FlyZone/Build/Rewrite TrainingField Materials")]
        public static void RewriteMaterials()
        {
            BeginBuild();
            foreach (KeyValuePair<Surface, SurfaceSpec> entry in Surfaces)
            {
                WriteSurface(entry.Key);
            }

            WriteGrassPatches();
            foreach (KeyValuePair<string, MaterialSpec> entry in Specs)
            {
                Material material = Get(entry.Key);
                Apply(material, entry.Value);
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
            }

            Debug.Log($"[FlyZone] Rewrote {Specs.Count} TrainingField materials and {Surfaces.Count} surfaces.");
        }

        private static void Apply(Material material, MaterialSpec spec)
        {
            material.SetColor("_BaseColor", spec.Color);
            material.SetFloat("_Smoothness", spec.Smoothness);
            material.enableInstancing = true;
            if (spec.Surface == Surface.None)
            {
                return;
            }

            Vector2 tiling = new Vector2(1f / spec.Tile.x, 1f / spec.Tile.y);
            Texture2D colour = SurfaceTexture(spec.Surface, normal: false);
            Texture2D normal = HasNormalMap(spec.Surface) ? SurfaceTexture(spec.Surface, normal: true) : null;
            if (spec.Surface == Surface.Grass)
            {
                // Two scales: soft colour patches many metres wide, with the blades as a detail map on top.
                // One scale alone either blurs at the pad or repeats visibly from the air.
                Vector2 patches = Vector2.one / GrassPatchTile;
                material.SetTexture("_BaseMap", GrassPatches());
                material.SetTextureScale("_BaseMap", patches);
                material.SetTexture("_DetailAlbedoMap", colour);
                material.SetTexture("_DetailNormalMap", normal);
                // URP applies the detail scale on top of the base map's.
                material.SetTextureScale("_DetailAlbedoMap", new Vector2(tiling.x / patches.x, tiling.y / patches.y));
                material.SetFloat("_DetailNormalMapScale", spec.Relief);
                material.EnableKeyword("_DETAIL_MULX2");
            }
            else
            {
                material.SetTexture("_BaseMap", colour);
                material.SetTextureScale("_BaseMap", tiling);
                if (normal != null)
                {
                    material.SetTexture("_BumpMap", normal);
                    material.SetFloat("_BumpScale", spec.Relief);
                    material.EnableKeyword("_NORMALMAP");
                }
            }

            if (Surfaces[spec.Surface].Cutout || spec.Surface == Surface.BladeRamp)
            {
                // Cards and blades are single sheets: show both sides.
                material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                material.doubleSidedGI = true;
            }

            if (Surfaces[spec.Surface].Cutout)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", CutoutThreshold);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }

            if (spec.Smoothness <= MatteSmoothness)
            {
                // Grass, soil and leaves have no mirror sheen at a low angle; without this they look like plastic.
                material.SetFloat("_SpecularHighlights", 0f);
                material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                material.SetFloat("_EnvironmentReflections", 0f);
                material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
        }

        public static Material GetSkybox()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMaterialPath);
            if (material != null)
            {
                return material;
            }

            EnsureFolder(MaterialFolder);
            material = new Material(Shader.Find("Skybox/Procedural")) { name = "TF_Sky" };
            material.SetFloat("_SunSize", 0.035f);
            material.SetFloat("_SunSizeConvergence", 6f);
            material.SetFloat("_AtmosphereThickness", 0.85f);
            material.SetColor("_SkyTint", Rgb(0.48f, 0.56f, 0.68f));
            // Below the horizon the sky shows the fog colour, so the far ground fades into it without a band.
            material.SetColor("_GroundColor", TrainingFieldSceneBuilder.FogColor);
            material.SetFloat("_Exposure", 1.15f);
            AssetDatabase.CreateAsset(material, SkyboxMaterialPath);
            return material;
        }

        /// <summary>Returns the mesh asset at <c>MeshFolder/name.asset</c>, rewritten from <paramref name="generated"/>.</summary>
        public static Mesh GetMesh(string name, Func<Mesh> generate)
        {
            string path = $"{MeshFolder}/{name}.asset";
            Mesh generated = generate();
            generated.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                EnsureFolder(MeshFolder);
                AssetDatabase.CreateAsset(generated, path);
                return generated;
            }

            EditorUtility.CopySerialized(generated, existing);
            UnityEngine.Object.DestroyImmediate(generated);
            AssetDatabase.SaveAssetIfDirty(existing);
            return existing;
        }

        public static string TexturePath(string name) => $"{TextureFolder}/TF_{name}.png";

        internal static bool HasNormalMap(Surface surface) => Surfaces[surface].Depth > 0f;

        internal static Texture2D SurfaceTexture(Surface surface, bool normal)
        {
            string path = TexturePath(normal ? surface + "_Normal" : surface.ToString());
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
            {
                WriteSurface(surface);
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D GrassPatches()
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(GrassPatchesName)) == null)
            {
                WriteGrassPatches();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(GrassPatchesName));
        }

        private static void WriteSurface(Surface surface)
        {
            SurfaceSpec spec = Surfaces[surface];
            SurfaceMap map = spec.Generate(spec.Size);
            // URP reads detail maps as linear data; ordinary colour maps are sRGB.
            WriteTexture(surface.ToString(), map.Size, map.Albedo, TextureImporterType.Default, srgb: surface != Surface.Grass, spec.Cutout);
            if (HasNormalMap(surface))
            {
                WriteTexture(surface + "_Normal", map.Size, map.Normals(spec.Depth), TextureImporterType.NormalMap, srgb: false);
            }
        }

        private static void WriteGrassPatches()
        {
            SurfaceMap map = SurfaceTextures.GrassPatches(512);
            WriteTexture(GrassPatchesName, map.Size, map.Albedo, TextureImporterType.Default, srgb: true);
        }

        private static void WriteTexture(string name, int size, Color[] pixels, TextureImporterType type, bool srgb, bool cutout = false)
        {
            string path = TexturePath(name);
            var texture = new Texture2D(size, size, cutout ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
            texture.SetPixels(pixels);
            texture.Apply();
            EnsureFolder(TextureFolder);
            File.WriteAllBytes(ToAbsolutePath(path), texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = type;
            importer.sRGBTexture = srgb;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 8;
            if (cutout)
            {
                // Without this, small mip levels fall under the threshold and distant trees go bald.
                importer.alphaIsTransparency = true;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = CutoutThreshold;
                importer.wrapMode = TextureWrapMode.Clamp;
            }

            importer.SaveAndReimport();
        }

        private static string ToAbsolutePath(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.Combine(projectRoot, assetPath);
        }

        internal static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            int slash = folder.LastIndexOf('/');
            string parent = folder.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder.Substring(slash + 1));
        }

        private static Color Rgb(float r, float g, float b)
        {
            return new Color(r, g, b, 1f);
        }
    }
}
