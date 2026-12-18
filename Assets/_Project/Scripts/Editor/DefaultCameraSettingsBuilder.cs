using FlyZone.Drone;
using UnityEditor;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Idempotent editor builder for the default <see cref="CameraSettings"/> asset.
    /// Creates the asset only when it is missing so tuned values survive a rerun;
    /// use the Inspector's Reset to restore defaults.
    /// </summary>
    public static class DefaultCameraSettingsBuilder
    {
        public const string DefaultAssetPath = "Assets/_Project/Data/Drone/DefaultCameraSettings.asset";

        /// <summary>
        /// Creates <see cref="DefaultAssetPath"/> with default camera tunables if it does not exist.
        /// Suitable for Unity batch mode via <c>-executeMethod FlyZone.EditorTools.DefaultCameraSettingsBuilder.Build</c>.
        /// </summary>
        [MenuItem("FlyZone/Build/Default Camera Settings")]
        public static void Build()
        {
            BuildAtPath(DefaultAssetPath);
        }

        internal static CameraSettings BuildAtPath(string assetPath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<CameraSettings>(assetPath);
            if (existing != null)
            {
                Debug.Log($"[FlyZone] CameraSettings already exists at {assetPath}; left unchanged.");
                return existing;
            }

            EnsureParentFolderExists(assetPath);
            var settings = ScriptableObject.CreateInstance<CameraSettings>();
            settings.ApplyDefaults();
            AssetDatabase.CreateAsset(settings, assetPath);
            AssetDatabase.SaveAssetIfDirty(settings);
            Debug.Log($"[FlyZone] Created default CameraSettings at {assetPath}.");
            return settings;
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
