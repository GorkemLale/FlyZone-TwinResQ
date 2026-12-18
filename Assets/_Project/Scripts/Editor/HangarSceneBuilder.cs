using System;
using System.IO;
using System.Linq;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
using Unity.Cinemachine;
using FlyZone.Hangar.Stands;
using FlyZone.UI.Hangar;
using UnityEngine.UIElements;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;

namespace FlyZone.EditorTools
{
    public static class HangarSceneBuilder
    {
        const string Materials = "Assets/_Project/Art/Materials/Hangar";
        const string ScenePath = "Assets/_Project/Scenes/Hangar.unity";

        [MenuItem("FlyZone/Build/Hangar Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var parts = LoadParts();
            if (parts.Length < 12)
            {
                PartDefinitionBuilder.Build();
                parts = LoadParts();
            }

            if (!AssetDatabase.IsValidFolder(Materials))
                AssetDatabase.CreateFolder("Assets/_Project/Art/Materials", "Hangar");

            var floor = Surface("Floor", new Color(.28f, .33f, .38f));
            var wall = Surface("Wall", new Color(.62f, .68f, .72f));
            var baseMat = Surface("Plinth", new Color(.12f, .17f, .22f));
            var rim = Surface("Rim", new Color(.08f, .65f, .75f));
            // A light turntable top keeps dark parts (carbon, black plastic) readable.
            var plate = Surface("Turntable", new Color(.62f, .64f, .67f));
            var hover = Surface("Hover", new Color(1, .62f, .08f));
            var benchTop = Surface("BenchTop", new Color(.78f, .72f, .62f));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Block("Floor", new Vector3(0, -.1f, 0), new Vector3(32, .2f, 16), floor);
            Block("Back", new Vector3(0, 3, 4), new Vector3(32, 6, .2f), wall);
            foreach (int side in new[] { -1, 1 })
                Block("Side", new Vector3(side * 16, 3, 0), new Vector3(.2f, 6, 8), wall);

            var camera = new GameObject("Overview").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.orthographic = true;
            camera.orthographicSize = 3.9f;
            camera.transform.rotation = Quaternion.Euler(38, 0, 0);
            camera.transform.position = Vector3.up * .65f - camera.transform.forward * 12;
            camera.gameObject.AddComponent<StandSelection>();
            var settings = CameraSettings();
            camera.gameObject.AddComponent<CinemachineBrain>().DefaultBlend = settings.blend;
            var overview = View("Overview View", camera.transform.position,
                camera.transform.rotation, camera.orthographicSize);
            overview.Priority = 10;

            var key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(55, -30, 0);
            key.shadows = LightShadows.Soft;
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Point;
            fill.transform.position = Vector3.up * 4;
            fill.intensity = 4;
            fill.range = 10;

            var stands = new PartStand[parts.Length];
            var views = new CinemachineCamera[parts.Length];
            var positions = Layout(parts.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var stand = new GameObject(part.data.slot).AddComponent<PartStand>();
                stand.transform.position = positions[i];
                Cylinder(stand.transform, "Plinth", .4f, 1, .8f, baseMat);
                var ring = Cylinder(stand.transform, "Rim", .85f, 1.12f, .1f, rim);
                var pivot = new GameObject("Turntable").AddComponent<Turntable>();
                pivot.transform.SetParent(stand.transform, false);
                pivot.transform.localPosition = Vector3.up * .9f;
                Cylinder(pivot.transform, "Plate", .04f, 1.05f, .08f, plate);
                // A visible index mark shows rotation even for cylindrical parts.
                Primitive(pivot.transform, PrimitiveType.Cube, "Index", new Vector3(0, .085f, -.44f),
                    new Vector3(.05f, .01f, .12f), rim);
                var bounds = HangarPartModels.Build(pivot.transform, part.data, .085f);
                var rotation = Quaternion.Euler(part.data.cameraAngleDeg, 0, 0);
                // Keep the rotating, enlarged placeholder clear of the near plane.
                float radius = bounds.extents.magnitude;
                float distance = Mathf.Max(part.data.cameraDistanceM, radius + .02f);
                views[i] = View(part.data.slot + " View", bounds.center - rotation * Vector3.forward * distance,
                    rotation, Mathf.Max(.14f, radius * .95f));
                stands[i] = stand;
                stand.Configure(part, pivot, ring, hover);
            }

            var (bench, benchView) = HangarBenchBuilder.Build(parts, benchTop, baseMat, View);
            var controller = camera.gameObject.AddComponent<HangarCameraController>();
            controller.Configure(settings, overview, stands, views, benchView);
            camera.gameObject.AddComponent<BenchInput>().Configure(controller, bench);
            BuildUi(controller, bench);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Could not save {ScenePath}");
        }

        static void BuildUi(HangarCameraController controller, AssemblyBench bench)
        {
            const string ui = "Assets/_Project/Art/UI/";
            const string path = "Assets/_Project/Settings/HangarPanel.asset";
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ui + "InfoCard.uxml");
            var benchTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ui + "BenchPanel.uxml");
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ui + "Hangar.tss");
            if (!tree || !benchTree || !theme) throw new IOException("Missing hangar UI assets.");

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

            var panelDocument = new GameObject("Bench Panel").AddComponent<UIDocument>();
            panelDocument.panelSettings = panel;
            panelDocument.visualTreeAsset = benchTree;
            panelDocument.gameObject.AddComponent<BenchPanelPresenter>().Configure(bench, controller);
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

        static CinemachineCamera View(string name, Vector3 position, Quaternion rotation, float size)
        {
            var view = new GameObject(name).AddComponent<CinemachineCamera>();
            view.transform.SetPositionAndRotation(position, rotation);
            view.Lens.OrthographicSize = size;
            view.Lens.NearClipPlane = .01f;
            view.Priority = 0;
            return view;
        }

        static PartDefinition[] LoadParts() =>
            AssetDatabase.FindAssets("t:PartDefinition", new[] { "Assets/_Project/Data/Parts" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => AssetDatabase.LoadAssetAtPath<PartDefinition>(path)).ToArray();

        internal static Vector3[] Layout(int count)
        {
            int columns = (count + 1) / 2;
            var positions = new Vector3[count];
            for (int i = 0; i < count; i++)
                positions[i] = new Vector3((i % columns - (columns - 1) * .5f) * 1.65f,
                    0, i < columns ? -2 : 2);
            return positions;
        }

        static Material Surface(string name, Color color)
        {
            string path = $"{Materials}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            if (File.Exists(path)) throw new IOException($"Unexpected asset at {path}");
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void Block(string name, Vector3 position, Vector3 size, Material material)
        {
            var mesh = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            mesh.gameObject.name = name;
            mesh.transform.position = position;
            mesh.GetComponent<Renderer>().sharedMaterial = material;
        }

        static Renderer Cylinder(Transform parent, string name, float y, float diameter,
            float height, Material material) =>
            Primitive(parent, PrimitiveType.Cylinder, name, Vector3.up * y,
                new Vector3(diameter, height / 2, diameter), material);

        static Renderer Primitive(Transform parent, PrimitiveType type, string name,
            Vector3 position, Vector3 scale, Material material)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            var renderer = obj.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }
    }
}
