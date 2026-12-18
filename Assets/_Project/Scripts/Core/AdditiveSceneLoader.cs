using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlyZone.Core
{
    /// <summary>
    /// Loads a configured list of scenes additively on <see cref="Start"/> and
    /// sets the designated scene active (for lighting and newly spawned objects).
    /// </summary>
    public sealed class AdditiveSceneLoader : MonoBehaviour
    {
        [SerializeField, Tooltip("Scene names to load additively on Start. Each scene must be listed in Build Settings.")]
        private string[] _scenesToLoad = Array.Empty<string>();

        [SerializeField, Tooltip("Scene name to make active once loaded (controls lighting and default spawn scene).")]
        private string _activeSceneName = string.Empty;

        public IReadOnlyList<string> ScenesToLoad => _scenesToLoad;
        public string ActiveSceneName => _activeSceneName;

        private IEnumerator Start()
        {
            var plan = AdditiveSceneLoadPlan.Build(_scenesToLoad, _activeSceneName, IsSceneLoaded);
            bool activeSet = false;

            for (int i = 0; i < plan.ScenesToLoad.Count; i++)
            {
                string sceneName = plan.ScenesToLoad[i];
                AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
                if (operation == null)
                {
                    Debug.LogError(
                        $"[FlyZone] Failed to start additive load for scene '{sceneName}'. Ensure it is added to Build Settings.",
                        this);
                    continue;
                }

                while (!operation.isDone)
                {
                    yield return null;
                }

                if (!activeSet &&
                    !string.IsNullOrEmpty(plan.ActiveSceneName) &&
                    string.Equals(sceneName, plan.ActiveSceneName, StringComparison.OrdinalIgnoreCase))
                {
                    activeSet = TrySetActiveScene(plan.ActiveSceneName);
                }
            }

            if (!activeSet && !string.IsNullOrEmpty(plan.ActiveSceneName))
            {
                if (!TrySetActiveScene(plan.ActiveSceneName))
                {
                    Debug.LogWarning(
                        $"[FlyZone] Could not set active scene to '{plan.ActiveSceneName}' because it is not loaded.",
                        this);
                }
            }
        }

        private static bool IsSceneLoaded(string sceneName)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            return scene.IsValid() && scene.isLoaded;
        }

        private static bool TrySetActiveScene(string sceneName)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            return scene.IsValid() && scene.isLoaded && SceneManager.SetActiveScene(scene);
        }
    }
}
