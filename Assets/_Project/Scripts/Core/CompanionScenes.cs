using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlyZone.Core
{
    /// <summary>
    /// The game needs TrainingField (environment) and Gameplay (drone, cameras) together; Bootstrap normally
    /// loads both. When Play is pressed in the editor with only one of them open, the other is loaded too,
    /// so the drone never spawns into nothing and the field is never empty.
    /// </summary>
    public static class CompanionScenes
    {
        public const string BootstrapSceneName = "Bootstrap";
        public const string TrainingFieldSceneName = "TrainingField";
        public const string GameplaySceneName = "Gameplay";
        public const string HangarSceneName = "Hangar";

        /// <summary>Leaves the flight for the Hangar, which shows the build that was flown. False if the Hangar is not in the build.</summary>
        public static bool ReturnToHangar()
        {
            if (!Application.CanStreamedLevelBeLoaded(HangarSceneName)) return false;
            SceneManager.LoadScene(HangarSceneName);
            return true;
        }

        /// <summary>The scene to add, or null when nothing is missing (or Bootstrap is in charge).</summary>
        public static string Missing(bool trainingFieldLoaded, bool gameplayLoaded, bool bootstrapLoaded)
        {
            if (bootstrapLoaded || trainingFieldLoaded == gameplayLoaded)
            {
                return null;
            }

            return trainingFieldLoaded ? GameplaySceneName : TrainingFieldSceneName;
        }

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LoadMissingCompanion()
        {
            string missing = Missing(
                SceneManager.GetSceneByName(TrainingFieldSceneName).isLoaded,
                SceneManager.GetSceneByName(GameplaySceneName).isLoaded,
                SceneManager.GetSceneByName(BootstrapSceneName).isLoaded);
            if (missing == null)
            {
                return;
            }

            Debug.Log($"[FlyZone] Play started without {missing}; loading it additively.");
            SceneManager.sceneLoaded += MakeFieldActive;
            SceneManager.LoadScene(missing, LoadSceneMode.Additive);
        }

        // Lighting, sky and fog come from the active scene, which must be TrainingField.
        private static void MakeFieldActive(Scene scene, LoadSceneMode mode)
        {
            Scene field = SceneManager.GetSceneByName(TrainingFieldSceneName);
            if (field.isLoaded)
            {
                SceneManager.sceneLoaded -= MakeFieldActive;
                SceneManager.SetActiveScene(field);
            }
        }
#endif
    }
}
