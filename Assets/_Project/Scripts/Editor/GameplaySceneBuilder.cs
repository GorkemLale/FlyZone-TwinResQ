using System.IO;
using FlyZone.Core;
using FlyZone.Drone;
using FlyZone.Drone.Input;
using FlyZone.Missions;
using FlyZone.UI;
using FlyZone.UI.Flight;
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
            BuildSettings(panel, drone);
            BuildStickHud(panel, drone);
            BuildFlightHelp(panel, drone);
            BuildSearchHud(panel, director);
            BuildWindsock(drone);
        }

        internal const string WindsockName = "Windsock";
        internal const float WindsockMastHeightM = 3.5f;
        const float WindsockLengthM = 1.8f;
        const int WindsockBands = 5;

        internal const float WindsockMastRadiusM = 0.03f;
        internal const float WindsockRingRadiusM = 0.225f;
        // The arm holds the ring this far from the mast axis, so the sock never touches the mast.
        internal const float WindsockArmM = 0.34f;
        internal const string WindsockSwivelName = "Swivel";

        /// <summary>
        /// A mast with an orange and white sock that shows the wind acting on the drone. As on an airfield frame, a
        /// swivel at the mast top carries an arm with a rigid ring hanging from it; the sock is a chain of tapering
        /// bands, each on its own joint, so it can curl like fabric.
        /// </summary>
        internal static GameObject BuildWindsock(GameObject drone)
        {
            var root = new GameObject(WindsockName);
            root.transform.position = TrainingFieldLayout.WindsockPosition;

            TrainingFieldPropBuilder.Cylinder("Mast", root.transform, new Vector3(0f, WindsockMastHeightM * 0.5f, 0f),
                new Vector3(WindsockMastRadiusM * 2f, WindsockMastHeightM * 0.5f, WindsockMastRadiusM * 2f), M.Metal);
            TrainingFieldPropBuilder.Cylinder("Base", root.transform, new Vector3(0f, 0.05f, 0f),
                new Vector3(0.4f, 0.05f, 0.4f), M.Concrete);

            var swivel = new GameObject(WindsockSwivelName).transform;
            swivel.SetParent(root.transform, false);
            swivel.localPosition = new Vector3(0f, WindsockMastHeightM, 0f);
            TrainingFieldPropBuilder.Cylinder("Cap", swivel, new Vector3(0f, 0.03f, 0f), new Vector3(0.09f, 0.04f, 0.09f), M.MetalDark, collider: false);
            TrainingFieldPropBuilder.Cylinder("Arm", swivel, new Vector3(0f, 0.02f, WindsockArmM * 0.5f),
                    new Vector3(0.035f, WindsockArmM * 0.5f, 0.035f), M.MetalDark, collider: false)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // The ring hangs from the arm's end: its top touches the arm, its plane faces downwind.
            var mouth = new Vector3(0f, 0.02f - WindsockRingRadiusM, WindsockArmM);
            // An open hoop of short bars, so the sock's mouth stays open (a flat cylinder would cap it like a lid).
            var ring = new GameObject("Ring").transform;
            ring.SetParent(swivel, false);
            ring.localPosition = mouth;
            const int hoopBars = 16;
            float bar = 2f * Mathf.PI * WindsockRingRadiusM / hoopBars * 1.08f;
            for (int i = 0; i < hoopBars; i++)
            {
                float angle = i * 360f / hoopBars;
                Vector3 at = Quaternion.Euler(0f, 0f, angle) * new Vector3(WindsockRingRadiusM, 0f, 0f);
                TrainingFieldPropBuilder.Box($"Hoop{i + 1}", ring, at, new Vector3(0.016f, bar, 0.02f), M.MetalDark, collider: false)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            }

            // Five tapering bands, orange and white like an airfield sock, each on a joint at the end of the last.
            float band = WindsockLengthM / WindsockBands;
            var joints = new Transform[WindsockBands];
            var bands = new Transform[WindsockBands];
            Transform parent = swivel;
            for (int i = 0; i < WindsockBands; i++)
            {
                var joint = new GameObject($"Joint{i + 1}").transform;
                joint.SetParent(parent, false);
                joint.localPosition = i == 0 ? mouth : new Vector3(0f, 0f, band);
                float diameter = Mathf.Lerp(WindsockRingRadiusM * 2f, 0.22f, (i + 0.5f) / WindsockBands);
                var segment = TrainingFieldPropBuilder.Cylinder($"Band{i + 1}", joint, new Vector3(0f, 0f, band * 0.5f),
                    new Vector3(diameter, band * 0.5f, diameter), i % 2 == 0 ? M.SafetyOrange : M.PaintWhite, collider: false);
                segment.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                joints[i] = joint;
                bands[i] = segment.transform;
                parent = joint;
            }

            var windsock = root.AddComponent<Windsock>();
            windsock.Configure(drone != null ? drone.GetComponent<QuadBody>() : null, swivel, joints, bands, band);
            windsock.Pose(windsock.LimpDroop, windsock.LimpLength); // the scene opens with the sock hanging limp
            return root;
        }

        internal const string MockDroneName = "MockDrone";
        internal const string PanelSettingsPath = "Assets/_Project/Settings/GameplayPanel.asset";
        const string HudUxmlPath = "Assets/_Project/Art/UI/MissionHud.uxml";
        const string PreflightUxmlPath = "Assets/_Project/Art/UI/Preflight.uxml";
        const string SettingsUxmlPath = "Assets/_Project/Art/UI/Settings.uxml";
        const string FlightHelpUxmlPath = "Assets/_Project/Art/UI/FlightHelp.uxml";
        const string StickHudUxmlPath = "Assets/_Project/Art/UI/StickHud.uxml";
        const string SearchHudUxmlPath = "Assets/_Project/Art/UI/SearchHud.uxml";
        internal const string SearchHudObjectName = "SearchHud";
        internal const string StickHudObjectName = "StickHud";
        internal const string FlightHelpObjectName = "FlightHelp";
        internal const string SettingsObjectName = "Settings";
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
            director.ConfigureSearch(MissionDefinitionBuilder.LoadOrBuildSearch(), SearchMissionBuilder.Build(manager.transform));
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
            FieldLook.SetUpCamera(camera);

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
            var fxPlayer = hud.AddComponent<SoundFxPlayer>();
            hud.AddComponent<UiSoundHooks>().ConfigureGameplay(fxPlayer, director);
            GameTextBuilder.SetUp(panel, hud);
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

        /// <summary>The settings menu (Esc), on the shared panel above the HUD and the pre-flight check.</summary>
        private static void BuildSettings(PanelSettings panel, GameObject drone)
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(SettingsUxmlPath);
            if (!tree) throw new IOException($"Missing {SettingsUxmlPath}.");

            var settings = new GameObject(SettingsObjectName);
            var document = settings.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = tree;
            document.sortingOrder = 2;
            settings.AddComponent<SettingsPresenter>().Configure(drone.GetComponent<FlightInput>());
        }

        // The drone's camera picture in the search mission; hidden in the others.
        private static void BuildSearchHud(PanelSettings panel, MissionDirector director)
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(SearchHudUxmlPath);
            if (!tree) throw new IOException($"Missing {SearchHudUxmlPath}.");

            var search = new GameObject(SearchHudObjectName);
            var document = search.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = tree;
            search.AddComponent<SearchHudPresenter>().Configure(director);
        }

        // The status and the keys, top left.
        private static void BuildFlightHelp(PanelSettings panel, GameObject drone)
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(FlightHelpUxmlPath);
            if (!tree) throw new IOException($"Missing {FlightHelpUxmlPath}.");

            var document = new GameObject(FlightHelpObjectName).AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = tree;
            var help = drone.GetComponent<FlightHelpOverlay>();
            help.Configure(document);
            PrefabUtility.RecordPrefabInstancePropertyModifications(help);
        }

        private static void BuildStickHud(PanelSettings panel, GameObject drone)
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(StickHudUxmlPath);
            if (!tree) throw new IOException($"Missing {StickHudUxmlPath}.");

            var sticks = new GameObject(StickHudObjectName);
            var document = sticks.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = tree;
            sticks.AddComponent<StickHudPresenter>().Configure(drone.GetComponent<DronePilot>());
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

            FieldLook.SetUpCamera(camera);

            return cameraGo.AddComponent<CinemachineBrain>();
        }
    }
}
