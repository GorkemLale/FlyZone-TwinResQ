using FlyZone.Drone.Input;
using UnityEditor;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Idempotent editor builder for the default <see cref="InputCalibration"/> asset.
    /// It creates the asset only when missing so that calibration values tuned by a human
    /// survive a rerun; use the Inspector's Reset to restore defaults.
    /// </summary>
    public static class DefaultInputCalibrationBuilder
    {
        public const string DefaultAssetPath = "Assets/_Project/Data/Drone/DefaultInputCalibration.asset";

        /// <summary>
        /// Creates <see cref="DefaultAssetPath"/> with default calibration if it does not exist.
        /// Suitable for Unity batch mode via
        /// <c>-executeMethod FlyZone.EditorTools.DefaultInputCalibrationBuilder.Build</c>.
        /// </summary>
        [MenuItem("FlyZone/Build/Default Input Calibration")]
        public static void Build()
        {
            BuildAtPath(DefaultAssetPath);
        }

        internal static InputCalibration BuildAtPath(string assetPath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<InputCalibration>(assetPath);
            if (existing != null)
            {
                Debug.Log($"[FlyZone] InputCalibration already exists at {assetPath}; left unchanged.");
                return existing;
            }

            EnsureParentFolderExists(assetPath);
            var calibration = ScriptableObject.CreateInstance<InputCalibration>();
            calibration.ApplyDefaults();
            AssetDatabase.CreateAsset(calibration, assetPath);
            AssetDatabase.SaveAssetIfDirty(calibration);
            Debug.Log($"[FlyZone] Created default InputCalibration at {assetPath}.");
            return calibration;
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
