using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Editor convenience: when the editor starts on an empty untitled scene, open the Hangar (where the brief's
    /// flow starts), or TrainingField with Gameplay when the Hangar has not been built, so the Scene view shows
    /// the world and Play works straight away. Also warns when Play is pressed with no
    /// FlyZone scene open. Batch mode (builders, tests) is untouched.
    /// </summary>
    [InitializeOnLoad]
    public static class TrainingFieldStartup
    {
        public const string OpenMenuPath = "FlyZone/Open Training Field";
        private const string StartupSessionKey = "FlyZone.StartupScenesChecked";

        static TrainingFieldStartup()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            EditorApplication.delayCall += OpenOnFirstStartup;
            EditorApplication.playModeStateChanged += WarnOnEmptyPlay;
        }

        /// <summary>Opens TrainingField with Gameplay added: the same scenes Bootstrap loads in Play mode.</summary>
        [MenuItem(OpenMenuPath, priority = 1)]
        public static void OpenTrainingField()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene field = EditorSceneManager.OpenScene(SceneBuilderUtility.TrainingFieldScenePath, OpenSceneMode.Single);
            EditorSceneManager.OpenScene(SceneBuilderUtility.GameplayScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(field);
        }

        /// <summary>True when the only open scene is an unsaved, untitled one: what Unity shows on a fresh open.</summary>
        internal static bool IsEmptyUntitled(int sceneCount, string activePath, bool activeDirty)
        {
            return sceneCount == 1 && string.IsNullOrEmpty(activePath) && !activeDirty;
        }

        private static void OpenOnFirstStartup()
        {
            if (SessionState.GetBool(StartupSessionKey, false) || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            SessionState.SetBool(StartupSessionKey, true);
            Scene active = SceneManager.GetActiveScene();
            if (!IsEmptyUntitled(SceneManager.sceneCount, active.path, active.isDirty))
            {
                return;
            }

            if (HangarStartup.Exists)
            {
                HangarStartup.Open();
            }
            else if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneBuilderUtility.TrainingFieldScenePath) != null)
            {
                OpenTrainingField();
            }
        }

        private static void WarnOnEmptyPlay(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode)
            {
                return;
            }

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                string path = SceneManager.GetSceneAt(i).path;
                if (path.StartsWith(SceneBuilderUtility.ScenesFolder))
                {
                    return;
                }
            }

            // The Test Runner plays its own untitled scene; only warn when it is not running tests.
            if (Object.FindAnyObjectByType<Camera>() == null)
            {
                Debug.LogWarning($"[FlyZone] No game scene is open. Stop Play, then use {HangarStartup.OpenMenuPath} or {OpenMenuPath} and press Play again.");
            }
        }
    }
}
