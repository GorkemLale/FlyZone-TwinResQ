using FlyZone.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Idempotent builder for <see cref="SceneBuilderUtility.BootstrapScenePath"/>.
    /// </summary>
    public static class BootstrapSceneBuilder
    {
        // TODO(#11): Load Hangar first once the Hangar scene exists.
        private static readonly string[] InitialScenesToLoad =
        {
            SceneBuilderUtility.TrainingFieldSceneName,
            SceneBuilderUtility.GameplaySceneName,
        };

        private const string InitialActiveSceneName = SceneBuilderUtility.TrainingFieldSceneName;

        /// <summary>
        /// Rebuilds Bootstrap.unity and updates Build Settings.
        /// Suitable for batch mode via <c>-executeMethod FlyZone.EditorTools.BootstrapSceneBuilder.Build</c>.
        /// </summary>
        [MenuItem("FlyZone/Build/Bootstrap Scene")]
        public static void Build()
        {
            if (!SceneBuilderUtility.ConfirmDiscardModifiedScenesIfInteractive())
            {
                return;
            }

            BuildAtPath(SceneBuilderUtility.BootstrapScenePath);
            SceneBuilderUtility.UpdateBuildSettings();
            Debug.Log($"[FlyZone] Built {SceneBuilderUtility.BootstrapScenePath} and updated Build Settings.");
        }

        internal static Scene BuildAtPath(string scenePath)
        {
            return SceneBuilderUtility.BuildScene(scenePath, Populate);
        }

        private static void Populate(Scene scene)
        {
            var loaderGo = new GameObject("SceneLoader");
            var loader = loaderGo.AddComponent<AdditiveSceneLoader>();

            var serialized = new SerializedObject(loader);
            SerializedProperty scenesProp = SceneBuilderUtility.FindRequiredProperty(serialized, "_scenesToLoad");
            scenesProp.arraySize = InitialScenesToLoad.Length;
            for (int i = 0; i < InitialScenesToLoad.Length; i++)
            {
                scenesProp.GetArrayElementAtIndex(i).stringValue = InitialScenesToLoad[i];
            }

            SerializedProperty activeProp = SceneBuilderUtility.FindRequiredProperty(serialized, "_activeSceneName");
            activeProp.stringValue = InitialActiveSceneName;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
