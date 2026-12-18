using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Materials, the ground noise texture and the low-poly meshes used by <see cref="TrainingFieldSceneBuilder"/>.
    /// Materials and the texture are created only when missing, so hand tuning in the editor survives a rebuild.
    /// Meshes are regenerated in place (GUID kept) because they come from code.
    /// </summary>
    internal static class TrainingFieldAssets
    {
        public const string MaterialFolder = "Assets/_Project/Art/Materials/TrainingField";
        public const string TextureFolder = "Assets/_Project/Art/Textures/TrainingField";
        public const string MeshFolder = "Assets/_Project/Art/Models/TrainingField";
        public const string NoiseTexturePath = TextureFolder + "/TF_GroundNoise.png";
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
        public const string Hill = "Hill";

        public static readonly string[] GateMaterials = { GateGreen, GateBlue, GateYellow, GateRed };
        public static readonly string[] ContainerMaterials = { ContainerBlue, ContainerRed, ContainerGreen, ContainerYellow };

        private readonly struct MaterialSpec
        {
            public readonly Color Color;
            public readonly float Smoothness;
            public readonly float TileMetres;

            public MaterialSpec(Color color, float smoothness, float tileMetres = 0f)
            {
                Color = color;
                Smoothness = smoothness;
                TileMetres = tileMetres;
            }
        }

        private static readonly Dictionary<string, MaterialSpec> Specs = new Dictionary<string, MaterialSpec>
        {
            { Grass, new MaterialSpec(Rgb(0.40f, 0.56f, 0.27f), 0.05f, 6f) },
            { GrassMown, new MaterialSpec(Rgb(0.49f, 0.65f, 0.32f), 0.05f, 3f) },
            { GrassMownDark, new MaterialSpec(Rgb(0.43f, 0.59f, 0.29f), 0.05f, 3f) },
            { GrassFar, new MaterialSpec(Rgb(0.36f, 0.50f, 0.26f), 0.0f) },
            { Concrete, new MaterialSpec(Rgb(0.66f, 0.66f, 0.63f), 0.1f, 4f) },
            { Gravel, new MaterialSpec(Rgb(0.55f, 0.52f, 0.47f), 0.05f, 2f) },
            { Dirt, new MaterialSpec(Rgb(0.58f, 0.48f, 0.36f), 0.05f, 4f) },
            { PadDark, new MaterialSpec(Rgb(0.20f, 0.22f, 0.24f), 0.2f) },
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
            { PlasterWarm, new MaterialSpec(Rgb(0.88f, 0.82f, 0.72f), 0.1f) },
            { PlasterCool, new MaterialSpec(Rgb(0.76f, 0.80f, 0.82f), 0.1f) },
            { PlasterSand, new MaterialSpec(Rgb(0.86f, 0.74f, 0.55f), 0.1f) },
            { RoofTerracotta, new MaterialSpec(Rgb(0.66f, 0.32f, 0.22f), 0.15f) },
            { RoofSlate, new MaterialSpec(Rgb(0.32f, 0.34f, 0.37f), 0.2f) },
            { WarehouseWall, new MaterialSpec(Rgb(0.55f, 0.62f, 0.66f), 0.3f) },
            { Rubble, new MaterialSpec(Rgb(0.62f, 0.60f, 0.56f), 0.05f) },
            { RubbleDark, new MaterialSpec(Rgb(0.42f, 0.40f, 0.38f), 0.05f) },
            { ContainerBlue, new MaterialSpec(Rgb(0.16f, 0.36f, 0.62f), 0.3f) },
            { ContainerRed, new MaterialSpec(Rgb(0.66f, 0.21f, 0.16f), 0.3f) },
            { ContainerGreen, new MaterialSpec(Rgb(0.21f, 0.46f, 0.32f), 0.3f) },
            { ContainerYellow, new MaterialSpec(Rgb(0.88f, 0.66f, 0.16f), 0.3f) },
            { VehicleWhite, new MaterialSpec(Rgb(0.92f, 0.92f, 0.93f), 0.6f) },
            { VehicleBlue, new MaterialSpec(Rgb(0.22f, 0.32f, 0.52f), 0.6f) },
            { CanopyBlue, new MaterialSpec(Rgb(0.20f, 0.42f, 0.78f), 0.2f) },
            { TankWhite, new MaterialSpec(Rgb(0.85f, 0.88f, 0.90f), 0.4f) },
            { Bark, new MaterialSpec(Rgb(0.40f, 0.29f, 0.20f), 0.05f) },
            { Foliage, new MaterialSpec(Rgb(0.25f, 0.46f, 0.22f), 0.05f) },
            { FoliageDark, new MaterialSpec(Rgb(0.17f, 0.36f, 0.20f), 0.05f) },
            { Hill, new MaterialSpec(Rgb(0.34f, 0.46f, 0.30f), 0.0f) },
        };

        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static Texture2D _noise;

        public static IEnumerable<string> MaterialNames => Specs.Keys;

        public static string MaterialPath(string name) => $"{MaterialFolder}/TF_{name}.mat";

        /// <summary>Clears the per-build cache; call once before building the scene.</summary>
        public static void BeginBuild()
        {
            Cache.Clear();
            _noise = null;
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
                material.SetColor("_BaseColor", spec.Color);
                material.SetFloat("_Smoothness", spec.Smoothness);
                if (spec.TileMetres > 0f)
                {
                    material.SetTexture("_BaseMap", GetNoiseTexture());
                    material.SetTextureScale("_BaseMap", Vector2.one / spec.TileMetres);
                }

                material.enableInstancing = true;
                AssetDatabase.CreateAsset(material, path);
            }

            Cache[name] = material;
            return material;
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

        private static Texture2D GetNoiseTexture()
        {
            if (_noise != null)
            {
                return _noise;
            }

            _noise = AssetDatabase.LoadAssetAtPath<Texture2D>(NoiseTexturePath);
            if (_noise != null)
            {
                return _noise;
            }

            const int size = 256;
            float[] values = TileableNoise.Generate(size, baseCells: 8, octaves: 4, seed: 47);
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                // Keep the texture light so the material's base colour dominates: 0.72..1.0.
                byte v = (byte)Mathf.RoundToInt(Mathf.Lerp(184f, 255f, values[i]));
                pixels[i] = new Color32(v, v, v, 255);
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            EnsureFolder(TextureFolder);
            File.WriteAllBytes(ToAbsolutePath(NoiseTexturePath), texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(NoiseTexturePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(NoiseTexturePath);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();

            _noise = AssetDatabase.LoadAssetAtPath<Texture2D>(NoiseTexturePath);
            return _noise;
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
