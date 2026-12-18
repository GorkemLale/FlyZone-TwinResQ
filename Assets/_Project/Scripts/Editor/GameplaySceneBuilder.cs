using FlyZone.Drone;
using FlyZone.Drone.Input;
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

            GameObject drone = BuildDrone();
            CinemachineBrain brain = BuildMainCamera();
            BuildCameraRig(drone, brain);

            new GameObject("MissionManager");
            new GameObject("HUD");
        }

        private static void BuildCameraRig(GameObject drone, CinemachineBrain brain)
        {
            var settings = AssetDatabase.LoadAssetAtPath<CameraSettings>(DefaultCameraSettingsBuilder.DefaultAssetPath)
                ?? DefaultCameraSettingsBuilder.BuildAtPath(DefaultCameraSettingsBuilder.DefaultAssetPath);

            var rigGo = new GameObject("CameraRig");
            rigGo.transform.position = TrainingFieldLayout.DroneSpawnPosition;
            var rig = rigGo.AddComponent<DroneCameraRig>();
            rig.Initialize(drone.transform, settings, brain);
            rigGo.AddComponent<CameraToggleBinding>().Bind(drone.GetComponent<FlightInput>(), rig);
        }

        internal const string DroneObjectName = "Drone";

        private static GameObject BuildDrone()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DronePrefabBuilder.DefaultPrefabPath)
                ?? DronePrefabBuilder.BuildAtPath(DronePrefabBuilder.DefaultPrefabPath);
            var drone = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            drone.name = DroneObjectName;
            drone.transform.position = TrainingFieldLayout.DroneSpawnPosition;
            return drone;
        }

        private static CinemachineBrain BuildMainCamera()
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

            return cameraGo.AddComponent<CinemachineBrain>();
        }
    }
}
