using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlyZone.EditorTools
{
    // Opens the Hangar when the editor starts on an empty untitled scene, so Play never shows a blank view.
    // TODO(human): when this branch meets TrainingFieldStartup (#50), keep one startup that opens the
    // scene the brief's flow starts with (Hangar → Flight).
    [InitializeOnLoad]
    static class HangarStartup
    {
        internal const string HangarPath = "Assets/_Project/Scenes/Hangar.unity";

        static HangarStartup()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += OpenIfEmpty;
        }

        internal static bool IsEmptyUntitled(Scene scene) =>
            SceneManager.sceneCount == 1 && string.IsNullOrEmpty(scene.path) && !scene.isDirty;

        static void OpenIfEmpty()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (IsEmptyUntitled(SceneManager.GetActiveScene())) Open();
        }

        [MenuItem("FlyZone/Open Hangar")]
        static void Open()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(HangarPath) == null)
            {
                Debug.LogWarning($"{HangarPath} is missing: run FlyZone/Build/Hangar Scene first.");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(HangarPath);
        }
    }
}
