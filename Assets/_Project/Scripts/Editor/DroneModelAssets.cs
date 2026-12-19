using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Materials and meshes for the code-built drone model. Materials are created only when missing,
    /// so hand tuning survives a rebuild; meshes are regenerated in place from code.
    /// </summary>
    internal static class DroneModelAssets
    {
        public const string MaterialFolder = "Assets/_Project/Art/Materials/Drone";
        public const string MeshFolder = "Assets/_Project/Art/Models/Drone";

        public const string Carbon = "Carbon";
        public const string AnodizedBlack = "AnodizedBlack";
        public const string AnodizedRed = "AnodizedRed";
        public const string MotorBell = "MotorBell";
        public const string MotorBase = "MotorBase";
        public const string Copper = "Copper";
        public const string PropCarbon = "PropCarbon";
        public const string PropDisc = "PropDisc";
        public const string BatteryWrap = "BatteryWrap";
        public const string BatteryLabel = "BatteryLabel";
        public const string Strap = "Strap";
        public const string FcCase = "FcCase";
        public const string FcTop = "FcTop";
        public const string Foam = "Foam";
        public const string EscWrap = "EscWrap";
        public const string Wire = "Wire";
        public const string FrontMarker = "FrontMarker";
        public const string RearMarker = "RearMarker";
        public const string SkidFoam = "SkidFoam";

        private readonly struct Spec
        {
            public readonly Color Color;
            public readonly float Smoothness;
            public readonly float Metallic;
            public readonly bool Transparent;

            public Spec(Color color, float smoothness, float metallic = 0f, bool transparent = false)
            {
                Color = color;
                Smoothness = smoothness;
                Metallic = metallic;
                Transparent = transparent;
            }
        }

        private static readonly Dictionary<string, Spec> Specs = new Dictionary<string, Spec>
        {
            { Carbon, new Spec(new Color(0.07f, 0.07f, 0.08f), 0.75f, 0.2f) },
            { AnodizedBlack, new Spec(new Color(0.12f, 0.12f, 0.13f), 0.55f, 0.8f) },
            { AnodizedRed, new Spec(new Color(0.70f, 0.10f, 0.08f), 0.6f, 0.8f) },
            { MotorBell, new Spec(new Color(0.78f, 0.79f, 0.80f), 0.7f, 1f) },
            { MotorBase, new Spec(new Color(0.16f, 0.16f, 0.17f), 0.5f, 0.9f) },
            { Copper, new Spec(new Color(0.72f, 0.42f, 0.22f), 0.6f, 1f) },
            { PropCarbon, new Spec(new Color(0.05f, 0.05f, 0.06f), 0.85f, 0.1f) },
            { PropDisc, new Spec(new Color(0.08f, 0.08f, 0.09f, 0.22f), 0.3f, 0f, transparent: true) },
            { BatteryWrap, new Spec(new Color(0.10f, 0.10f, 0.11f), 0.35f) },
            { BatteryLabel, new Spec(new Color(0.85f, 0.62f, 0.12f), 0.3f) },
            { Strap, new Spec(new Color(0.15f, 0.16f, 0.19f), 0.2f) },
            { FcCase, new Spec(new Color(0.55f, 0.57f, 0.60f), 0.45f) },
            { FcTop, new Spec(new Color(0.18f, 0.19f, 0.21f), 0.5f) },
            { Foam, new Spec(new Color(0.85f, 0.80f, 0.20f), 0.05f) },
            { EscWrap, new Spec(new Color(0.12f, 0.25f, 0.55f), 0.5f) },
            { Wire, new Spec(new Color(0.55f, 0.08f, 0.06f), 0.4f) },
            { FrontMarker, new Spec(new Color(0.96f, 0.45f, 0.10f), 0.4f) },
            { RearMarker, new Spec(new Color(0.85f, 0.87f, 0.90f), 0.4f) },
            { SkidFoam, new Spec(new Color(0.18f, 0.18f, 0.19f), 0.1f) },
        };

        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        public static IEnumerable<string> MaterialNames => Specs.Keys;

        public static string MaterialPath(string name) => $"{MaterialFolder}/DR_{name}.mat";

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

            if (!Specs.TryGetValue(name, out Spec spec))
            {
                throw new ArgumentException($"[FlyZone] Unknown drone material '{name}'.", nameof(name));
            }

            string path = MaterialPath(name);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                TrainingFieldAssets.EnsureFolder(MaterialFolder);
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "DR_" + name };
                material.SetColor("_BaseColor", spec.Color);
                material.SetFloat("_Smoothness", spec.Smoothness);
                material.SetFloat("_Metallic", spec.Metallic);
                if (spec.Transparent)
                {
                    MakeTransparent(material);
                }

                AssetDatabase.CreateAsset(material, path);
            }

            Cache[name] = material;
            return material;
        }

        public static Mesh GetMesh(string name, Func<Mesh> generate)
        {
            string path = $"{MeshFolder}/{name}.asset";
            Mesh generated = generate();
            generated.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                TrainingFieldAssets.EnsureFolder(MeshFolder);
                AssetDatabase.CreateAsset(generated, path);
                return generated;
            }

            EditorUtility.CopySerialized(generated, existing);
            UnityEngine.Object.DestroyImmediate(generated);
            AssetDatabase.SaveAssetIfDirty(existing);
            return existing;
        }

        // URP Lit transparent setup, the same switches the material inspector makes.
        internal static void MakeTransparent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("SHADOWCASTER", false);
        }
    }
}
