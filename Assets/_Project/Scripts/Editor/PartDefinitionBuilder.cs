using System.IO;
using FlyZone.Core.Rules;
using FlyZone.Hangar.Parts;
using UnityEditor;
using UnityEngine;

namespace FlyZone.EditorTools
{
    public static class PartDefinitionBuilder
    {
        private const string Folder = "Assets/_Project/Data/Parts";

        [MenuItem("FlyZone/Build/Part Definitions")]
        public static void Build()
        {
            var catalog = Catalog.Parse(File.ReadAllText("data/parts/catalog.json"), gameNames: true);
            var cards = PartDefinitionMapper.Map(catalog);
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Parts");

            foreach (var card in cards)
            {
                var path = $"{Folder}/{card.slot}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<PartDefinition>(path);
                if (asset == null)
                {
                    if (File.Exists(path))
                        throw new IOException($"Cannot replace unrelated asset at {path}");
                    asset = ScriptableObject.CreateInstance<PartDefinition>();
                    asset.data = card;
                    AssetDatabase.CreateAsset(asset, path);
                }
                else
                {
                    asset.data = card;
                    EditorUtility.SetDirty(asset);
                }
                AssetDatabase.SaveAssetIfDirty(asset);
            }
        }
    }
}
