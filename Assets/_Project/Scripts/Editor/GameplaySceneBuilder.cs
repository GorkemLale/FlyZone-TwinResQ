using System.IO;
using FlyZone.Core;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using FlyZone.Missions;
using FlyZone.UI.Missions;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using M = FlyZone.EditorTools.TrainingFieldAssets;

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

            MissionDirector director = BuildMission(drone);
            PanelSettings panel = BuildHud(director);
            BuildPreflight(panel, drone, director);
        }

        internal const string MockDroneName = "MockDrone";
        internal const string PanelSettingsPath = "Assets/_Project/Settings/GameplayPanel.asset";
        const string HudUxmlPath = "Assets/_Project/Art/UI/MissionHud.uxml";
        const string PreflightUxmlPath = "Assets/_Project/Art/UI/Preflight.uxml";
        internal const string PreflightObjectName = "Preflight";
        const string ThemePath = "Assets/_Project/Art/UI/Hangar.tss";

        // The mission manager runs Training_01 against the flyable drone. Its "Use Mock Drone" box swaps in the
        // scripted MockDrone (a child, off by default) that flies the whole mission on its own.
        private static MissionDirector BuildMission(GameObject drone)
        {
            var manager = new GameObject("MissionManager");
            MockDrone mock = BuildMockDrone(manager.transform);
            var director = manager.AddComponent<MissionDirector>();
            director.Configure(MissionDefinitionBuilder.LoadOrBuild(), drone.GetComponent<QuadBody>(), mock);
            return director;
        }

        private static MockDrone BuildMockDrone(Transform parent)
        {
            var go = new GameObject(MockDroneName);
            go.transform.SetParent(parent, false);
            go.transform.position = TrainingFieldLayout.DroneSpawnPosition;
            var mock = go.AddComponent<MockDrone>();
            mock.Configure(TrainingFieldLayout.BuildDefaultWaypointLoop(), TrainingFieldLayout.DefaultMockDroneSpeedMps,
                TrainingFieldLayout.BuildDefaultWaypointPauses());

            // A simple orange stand-in, so it is clearly not the real drone.
            TrainingFieldPropBuilder.Box("Body", go.transform, Vector3.zero, new Vector3(0.28f, 0.08f, 0.28f), M.PadDark, collider: false);
            TrainingFieldPropBuilder.Box("ArmA", go.transform, Vector3.zero, new Vector3(0.62f, 0.03f, 0.04f), M.GateYellow, collider: false)
                .transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            TrainingFieldPropBuilder.Box("ArmB", go.transform, Vector3.zero, new Vector3(0.62f, 0.03f, 0.04f), M.GateYellow, collider: false)
                .transform.localRotation = Quaternion.Euler(0f, -45f, 0f);

            // Its own follow camera draws over the main camera while the mock flies.
            var cameraGo = new GameObject("MockCamera");
            cameraGo.transform.SetParent(go.transform, false);
            cameraGo.transform.localPosition = new Vector3(0f, 1.6f, -3.6f);
            cameraGo.transform.localRotation = Quaternion.Euler(16f, 0f, 0f);
            var camera = cameraGo.AddComponent<Camera>();
            camera.depth = 10f;
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 1000f;
            cameraGo.AddComponent<UniversalAdditionalCameraData>();

            go.SetActive(false);
            return mock;
        }

        private static PanelSettings BuildHud(MissionDirector director)
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxmlPath);
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (!tree || !theme) throw new IOException("Missing mission HUD UI assets.");

            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (!panel)
            {
                if (File.Exists(PanelSettingsPath)) throw new IOException($"Unexpected asset at {PanelSettingsPath}");
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, PanelSettingsPath);
            }
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = .5f;
            EditorUtility.SetDirty(panel);
            AssetDatabase.SaveAssetIfDirty(panel);

            var hud = new GameObject("HUD");
            var document = hud.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = tree;
            hud.AddComponent<MissionHudPresenter>().Configure(director);
            return panel;
        }

        // The pre-flight check (propellers, battery, arm) holds the drone's arm switch until it is done.
        private static void BuildPreflight(PanelSettings panel, GameObject drone, MissionDirector director)
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(PreflightUxmlPath);
            if (!tree) throw new IOException($"Missing {PreflightUxmlPath}.");

            var preflight = new GameObject(PreflightObjectName);
            var document = preflight.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = tree;
            document.sortingOrder = 1;
            preflight.AddComponent<PreflightPresenter>().Configure(drone.GetComponent<FlightInput>(), director);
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
