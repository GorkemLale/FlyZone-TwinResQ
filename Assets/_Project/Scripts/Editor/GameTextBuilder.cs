using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FlyZone.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// What the game's panels need to write Arabic (#145): the Noto font as a fallback for the letters the default font lacks,
    /// and UI Toolkit's advanced text generator, which joins the letters and orders mixed text. Idempotent.
    /// </summary>
    internal static class GameTextBuilder
    {
        const string Fonts = "Assets/ThirdParty/NotoSansArabic/";
        const string Folder = "Assets/_Project/Art/UI/";
        const string RtlPath = Folder + "Rtl.uss";
        const string SignTexture = "Assets/_Project/Art/Textures/Hangar/HT_Garage_ShelfSignsAr.renderTexture";
        const string SignPanel = "Assets/_Project/Settings/GarageSignsPanel.asset";

        /// <summary>Gives a panel the game's fonts and lets its documents follow the language's direction.</summary>
        internal static void SetUp(PanelSettings panel, GameObject anyDocument)
        {
            EnableAdvancedText();
            panel.textSettings = TextSettings();
            AssignLanguageData(panel);
            EditorUtility.SetDirty(panel);
            AssetDatabase.SaveAssetIfDirty(panel);
            if (!anyDocument) return;
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(RtlPath);
            if (!sheet) throw new IOException($"Missing {RtlPath}.");
            anyDocument.AddComponent<PanelLanguage>().Configure(sheet);
        }

        static PanelTextSettings TextSettings()
        {
            const string path = Folder + "GameText.asset";
            var settings = AssetDatabase.LoadAssetAtPath<PanelTextSettings>(path);
            if (!settings)
            {
                settings = ScriptableObject.CreateInstance<PanelTextSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }
            var regular = Font("NotoSansArabic-Regular");
            var bold = Font("NotoSansArabic-Bold");
            var weights = regular.fontWeightTable;
            if (weights[7].regularTypeface != bold)
            {
                weights[7].regularTypeface = bold;
                EditorUtility.SetDirty(regular);
                AssetDatabase.SaveAssetIfDirty(regular);
            }
            if (settings.fallbackFontAssets == null || !settings.fallbackFontAssets.SequenceEqual(new[] { regular }))
            {
                settings.fallbackFontAssets = new List<FontAsset> { regular };
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssetIfDirty(settings);
            }
            return settings;
        }

        static FontAsset Font(string name)
        {
            string path = Folder + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<FontAsset>(path);
            if (asset) return asset;
            var font = AssetDatabase.LoadAssetAtPath<Font>(Fonts + name + ".ttf");
            if (!font) throw new IOException($"Missing {Fonts}{name}.ttf (see docs/ASSETS.md).");
            asset = FontAsset.CreateFontAsset(font);
            asset.name = name;
            AssetDatabase.CreateAsset(asset, path);
            // The glyphs are drawn while the game runs; the asset only carries the empty atlas.
            foreach (var part in asset.atlasTextures.Cast<UnityEngine.Object>().Append(asset.material))
            {
                part.name = name + " " + part.GetType().Name;
                AssetDatabase.AddObjectToAsset(part, asset);
            }
            AssetDatabase.SaveAssets();
            return asset;
        }

        // The project setting has no public API in 6.3; it is the tick box in Project Settings > UI Toolkit.
        static void EnableAdvancedText()
        {
            const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditor.UIElements.UIToolkitProjectSettings")).FirstOrDefault(t => t != null);
            var setting = type?.GetProperty("enableAdvancedText", any);
            if (setting == null) throw new InvalidOperationException("Turn on Advanced Text in Project Settings > UI Toolkit: this editor does not let a script do it.");
            var owner = setting.GetMethod.IsStatic ? null : type.GetProperty("instance", any)?.GetValue(null);
            if (!(bool)setting.GetValue(owner)) setting.SetValue(owner, true);
        }

        // Unity's own data for word breaks and text direction; a player only has it when a panel refers to it.
        static void AssignLanguageData(PanelSettings panel) =>
            typeof(PanelSettings).GetMethod("AssignICUData", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(panel, null);

        /// <summary>The sheet with the garage's Arabic signs: a panel that draws into a texture. Returns its material.</summary>
        internal static Material SignSheet(Transform parent, string[] slots, int columns, int rows)
        {
            var texture = AssetDatabase.LoadAssetAtPath<RenderTexture>(SignTexture);
            int height = rows * 109; // 109 pixels a row keeps the plaque's aspect (SignMm)
            if (!texture)
            {
                texture = new RenderTexture(2048, height, 24) { useMipMap = true, autoGenerateMips = true, anisoLevel = 8 };
                AssetDatabase.CreateAsset(texture, SignTexture);
            }
            else if (texture.height != height)
            {
                texture.Release();
                texture.height = height;
                EditorUtility.SetDirty(texture);
            }
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(SignPanel);
            if (!panel)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, SignPanel);
            }
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Folder + "Hangar.tss");
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            panel.targetTexture = texture;
            panel.clearColor = true;
            SetUp(panel, null);

            var document = new GameObject("Arabic Signs").AddComponent<UIDocument>();
            document.transform.SetParent(parent, false);
            document.panelSettings = panel;
            document.gameObject.AddComponent<GarageSigns>().Configure(slots, columns, rows);

            var material = HangarLook.Surface("ShelfSignsAr", Color.white, .35f);
            material.SetTexture("_BaseMap", texture);
            return material;
        }
    }
}
