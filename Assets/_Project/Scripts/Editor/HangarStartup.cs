using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Menu item that opens the Hangar. The editor opens it on startup too: see
    /// <see cref="TrainingFieldStartup"/>, which owns the one startup hook (Hangar first, as in the brief's flow).
    /// </summary>
    static class HangarStartup
    {
        internal const string HangarPath = "Assets/_Project/Scenes/Hangar.unity";
        public const string OpenMenuPath = "FlyZone/Open Hangar";

        internal static bool Exists => AssetDatabase.LoadAssetAtPath<SceneAsset>(HangarPath) != null;

        [MenuItem(OpenMenuPath, priority = 0)]
        internal static void Open()
        {
            if (!Exists)
            {
                Debug.LogWarning($"{HangarPath} is missing: run FlyZone/Build/Hangar Scene first.");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(HangarPath);
        }
    }
}
