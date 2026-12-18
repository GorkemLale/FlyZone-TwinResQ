using FlyZone.Drone;
using UnityEditor;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Idempotent editor builder for the default ZD550-class <see cref="DroneConfig"/> asset.
    /// It creates the asset only when it is missing. An existing asset is left untouched so that
    /// values tuned in Play mode survive a rerun; use the Inspector's Reset to restore defaults.
    /// </summary>
    public static class DefaultDroneConfigBuilder
    {
        public const string DefaultAssetPath = "Assets/_Project/Data/Drone/ZD550_Default.asset";

        /// <summary>
        /// Creates <see cref="DefaultAssetPath"/> with ZD550-class defaults if it does not exist.
        /// Suitable for Unity batch mode via <c>-executeMethod FlyZone.EditorTools.DefaultDroneConfigBuilder.Build</c>.
        /// </summary>
        [MenuItem("FlyZone/Build/Default Drone Config")]
        public static void Build()
        {
            BuildAtPath(DefaultAssetPath);
        }

        internal static DroneConfig BuildAtPath(string assetPath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<DroneConfig>(assetPath);
            if (existing != null)
            {
                Debug.Log($"[FlyZone] DroneConfig already exists at {assetPath}; left unchanged.");
                return existing;
            }

            EnsureParentFolderExists(assetPath);
            var config = ScriptableObject.CreateInstance<DroneConfig>();
            config.ApplyDefaults();
            AssetDatabase.CreateAsset(config, assetPath);
            AssetDatabase.SaveAssetIfDirty(config);
            Debug.Log($"[FlyZone] Created default DroneConfig at {assetPath}.");
            return config;
        }

        private static void EnsureParentFolderExists(string assetPath)
        {
            int lastSlash = assetPath.LastIndexOf('/');
            if (lastSlash <= 0)
            {
                return;
            }

            string folderPath = assetPath.Substring(0, lastSlash);
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
