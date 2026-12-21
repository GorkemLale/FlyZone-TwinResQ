using System;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
using Unity.Cinemachine;
using FlyZone.Hangar.Stands;
using FlyZone.UI;
using FlyZone.UI.Hangar;
using FlyZone.UI.Missions;
using UnityEngine.UIElements;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FlyZone.EditorTools
{
    public static class HangarSceneBuilder
    {
        const string Materials = "Assets/_Project/Art/Materials/Hangar";
        internal const string ScenePath = "Assets/_Project/Scenes/Hangar.unity";

        [MenuItem("FlyZone/Build/Hangar Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            // The part cards follow the catalog: a new slot or spec reaches them here (idempotent, keeps the assets).
            PartDefinitionBuilder.Build();
            var parts = LoadParts();

            if (!AssetDatabase.IsValidFolder(Materials))
                AssetDatabase.CreateFolder("Assets/_Project/Art/Materials", "Hangar");

            PartMeshes.BeginBuild();
            PartCanvas.BeginBuild();
            var hover = HangarLook.Surface("Hover", new Color(1, .62f, .08f), .5f, 0, new Color(2.2f, 1.1f, .1f));
            // Browsed (arrow keys) in the order a drone is built.
            parts = parts.OrderBy(p => Array.IndexOf(AssemblyGuide.Order, p.data.slot)).ToArray();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Overview").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.2f, .19f, .18f);
            camera.nearClipPlane = .01f;
            camera.fieldOfView = OverviewAngle;
            camera.transform.SetPositionAndRotation(OverviewAt, OverviewTurn);
            camera.gameObject.AddComponent<StandSelection>();
            var settings = CameraSettings();
            camera.gameObject.AddComponent<CinemachineBrain>().DefaultBlend = settings.blend;
            var overview = View("Overview View", OverviewAt, OverviewTurn, OverviewAngle);
            overview.Priority = 10;

            HangarLook.Lighting(camera);
            GarageBuilder.Room();

            var (bench, benchView, benchFocus) = HangarBenchBuilder.Build(parts, View);
            HangarBenchBuilder.SaveDronePrefab(bench);
            GarageBuilder.Bench(bench.transform, HangarBenchBuilder.TableHeight);
            var (stands, places) = GarageBuilder.Shelves(parts, bench, hover);
            var views = places.Select((place, i) => ShelfView(parts[i].data.slot + " View", place)).ToArray();
            var controller = camera.gameObject.AddComponent<HangarCameraController>();
            controller.Configure(settings, overview, stands, views, benchView);
            camera.gameObject.AddComponent<BenchInput>().Configure(controller, bench);
            camera.gameObject.AddComponent<AudioListener>();
            var noises = new GameObject("Workshop Sound", typeof(AudioSource)).AddComponent<WorkshopSound>();
            noises.GetComponent<AudioSource>().playOnAwake = false;
            var fxPlayer = noises.gameObject.AddComponent<SoundFxPlayer>();
            var workshop = camera.gameObject.AddComponent<MountingWorkshop>();
            var headlamp = new GameObject("Workshop Headlamp").AddComponent<Light>();
            headlamp.type = LightType.Spot;
            headlamp.spotAngle = 100;
            headlamp.innerSpotAngle = 70;
            headlamp.color = new Color(1, .96f, .9f);
            headlamp.shadows = LightShadows.None;
            headlamp.enabled = false;
            workshop.Configure(controller, bench, benchFocus, benchView, settings, HangarPartModels.Workshop(bench.transform), noises, headlamp);
            noises.Configure(workshop, bench, controller, fxPlayer);
            var startView = View("Start View", OverviewAt, OverviewTurn, 40);
            var stage = startView.gameObject.AddComponent<StartStage>();
            stage.Configure(startView, bench, bench.transform.position + Vector3.up * (HangarBenchBuilder.TableHeight + .2f));
            BuildUi(controller, bench, workshop, stage, fxPlayer);
            PartMeshes.EndBuild();
            PartCanvas.EndBuild();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Could not save {ScenePath}");
        }

        static void BuildUi(HangarCameraController controller, AssemblyBench bench, MountingWorkshop workshop, StartStage stage, SoundFxPlayer fxPlayer)
        {
            const string ui = "Assets/_Project/Art/UI/";
            const string path = "Assets/_Project/Settings/HangarPanel.asset";
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ui + "InfoCard.uxml");
            var benchTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ui + "BenchPanel.uxml");
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ui + "Hangar.tss");
            var mountingTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ui + "Mounting.uxml");
            if (!tree || !benchTree || !mountingTree || !theme) throw new IOException("Missing hangar UI assets.");

            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (!panel)
            {
                if (File.Exists(path)) throw new IOException($"Unexpected asset at {path}");
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, path);
            }
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = .5f;
            EditorUtility.SetDirty(panel);
            AssetDatabase.SaveAssetIfDirty(panel);

            var document = new GameObject("Part Info").AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = tree;
            document.gameObject.AddComponent<InfoCardPresenter>().Configure(controller, bench);
            document.gameObject.AddComponent<UiSoundHooks>().ConfigureHangar(fxPlayer, bench, controller, workshop);
            GameTextBuilder.SetUp(panel, document.gameObject);

            var panelDocument = new GameObject("Bench Panel").AddComponent<UIDocument>();
            panelDocument.panelSettings = panel;
            panelDocument.visualTreeAsset = benchTree;
            var benchPanel = panelDocument.gameObject.AddComponent<BenchPanelPresenter>();
            benchPanel.Configure(bench, controller, workshop);

            var mounting = new GameObject("Mounting Card").AddComponent<UIDocument>();
            mounting.panelSettings = panel;
            mounting.visualTreeAsset = mountingTree;
            mounting.gameObject.AddComponent<MountingPresenter>().Configure(workshop);

            var settings = Screen<SettingsPresenter>("Settings", ui + "Settings.uxml", panel, 10);
            settings.Configure(null);
            var start = Screen<StartScreenPresenter>("Start Screen", ui + "StartScreen.uxml", panel, 5);
            // The quiz (#201) opens from the start screen, over it; the settings still open over both.
            var quizStage = new GameObject("Quiz Stage").AddComponent<QuizStage>();
            quizStage.Configure(UnityEngine.Object.FindFirstObjectByType<PartsWall>());
            var quiz = Screen<QuizPresenter>("Quiz", ui + "Quiz.uxml", panel, 8);
            quiz.Configure(bench, quizStage);
            start.Configure(stage, bench, settings, quiz);
            benchPanel.ConfigureMenus(settings, start);
        }

        static T Screen<T>(string name, string uxml, PanelSettings panel, int order) where T : Component
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxml);
            if (!tree) throw new IOException($"Missing {uxml}.");
            var document = new GameObject(name).AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = tree;
            document.sortingOrder = order;
            return document.gameObject.AddComponent<T>();
        }

        static HangarCameraSettings CameraSettings()
        {
            const string folder = "Assets/_Project/Settings";
            const string path = folder + "/HangarCameraSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<HangarCameraSettings>(path);
            if (settings) return settings;
            if (File.Exists(path)) throw new IOException($"Unexpected asset at {path}");
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/_Project", "Settings");
            settings = ScriptableObject.CreateInstance<HangarCameraSettings>();
            AssetDatabase.CreateAsset(settings, path);
            return settings;
        }

        // Seated at the workbench (#176): eye height ~1.15 m above the floor, ~0.6 m behind the bench's front edge.
        internal static readonly Vector3 OverviewAt = new Vector3(0, 1.15f, GarageBuilder.BenchFrontZ - .6f);
        internal static readonly Quaternion OverviewTurn = Quaternion.identity;
        internal const float OverviewAngle = 58;

        static CinemachineCamera View(string name, Vector3 position, Quaternion rotation, float fieldOfView)
        {
            var view = new GameObject(name).AddComponent<CinemachineCamera>();
            view.transform.SetPositionAndRotation(position, rotation);
            view.Lens.FieldOfView = fieldOfView;
            view.Lens.NearClipPlane = .01f;
            view.Priority = 0;
            return view;
        }

        static CinemachineCamera ShelfView(string name, Bounds place)
        {
            var (at, turn, angle) = GarageBuilder.ViewOf(place);
            return View(name, at, turn, angle);
        }

        static PartDefinition[] LoadParts() =>
            AssetDatabase.FindAssets("t:PartDefinition", new[] { "Assets/_Project/Data/Parts" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => AssetDatabase.LoadAssetAtPath<PartDefinition>(path)).ToArray();
    }
}
