using FlyZone.Core;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Idempotent builder for <see cref="SceneBuilderUtility.GameplayScenePath"/>.
    /// Holds drone spawn, the flyable drone prefab, camera rig, mission manager and HUD
    /// placeholders. Lights and ground live in TrainingField.
    /// </summary>
    public static class GameplaySceneBuilder
    {
        /// <summary>
        /// Rebuilds Gameplay.unity and updates Build Settings.
        /// Suitable for batch mode via <c>-executeMethod FlyZone.EditorTools.GameplaySceneBuilder.Build</c>.
        /// </summary>
        [MenuItem("FlyZone/Build/Gameplay Scene")]
        public static void Build()
        {
            if (!SceneBuilderUtility.ConfirmDiscardModifiedScenesIfInteractive())
            {
                return;
            }

            BuildAtPath(SceneBuilderUtility.GameplayScenePath);
            SceneBuilderUtility.UpdateBuildSettings();
            Debug.Log($"[FlyZone] Built {SceneBuilderUtility.GameplayScenePath} and updated Build Settings.");
        }

        internal static Scene BuildAtPath(string scenePath)
        {
            return SceneBuilderUtility.BuildScene(scenePath, Populate);
        }

        private static void Populate(Scene scene)
        {
            var droneSpawn = new GameObject("DroneSpawn");
            droneSpawn.transform.position = TrainingFieldLayout.DroneSpawnPosition;

            BuildDrone();
            BuildMainCamera();

            var cameraRig = new GameObject("CameraRig");
            cameraRig.transform.position = TrainingFieldLayout.DroneSpawnPosition;

            new GameObject("MissionManager");
            new GameObject("HUD");
        }

        internal const string DroneObjectName = "Drone";

        private static void BuildDrone()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabBuilder.DefaultPrefabPath)
                ?? DronePrefabBuilder.BuildAtPath(DronePrefabBuilder.DefaultPrefabPath);
            var drone = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            drone.name = DroneObjectName;
            drone.transform.position = TrainingFieldLayout.DroneSpawnPosition;
        }

        private static void BuildMainCamera()
        {
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = TrainingFieldLayout.InitialCameraPosition;
            cameraGo.transform.LookAt(TrainingFieldLayout.GetGateOpeningCenter(TrainingFieldLayout.Gates[0]));

            var camera = cameraGo.AddComponent<Camera>();
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 1000f;

            cameraGo.AddComponent<AudioListener>();

            if (!cameraGo.TryGetComponent<UniversalAdditionalCameraData>(out _))
            {
                cameraGo.AddComponent<UniversalAdditionalCameraData>();
            }

            cameraGo.AddComponent<CinemachineBrain>();
        }
    }
}
