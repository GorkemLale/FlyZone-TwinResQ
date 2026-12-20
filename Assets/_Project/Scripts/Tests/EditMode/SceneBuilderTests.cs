using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FlyZone.Core;
using FlyZone.EditorTools;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FlyZone.Tests.EditMode
{
    public class AdditiveSceneLoadPlanTests
    {
        [Test]
        public void Build_PreservesOrderTrimsAndSkipsBlankDuplicatesAndLoadedScenes()
        {
            var requested = new[]
            {
                null,
                "",
                "   ",
                " TrainingField ",
                "Gameplay",
                "trainingfield",
                "AlreadyLoaded",
                "GAMEPLAY",
            };

            var loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "AlreadyLoaded" };
            var plan = AdditiveSceneLoadPlan.Build(requested, " TrainingField ", loaded.Contains);

            Assert.That(plan.ScenesToLoad, Is.EqualTo(new[] { "TrainingField", "Gameplay" }));
            Assert.That(plan.ActiveSceneName, Is.EqualTo("TrainingField"));
        }

        [Test]
        public void Build_HandlesNullInputsAndBlankActiveScene()
        {
            var plan = AdditiveSceneLoadPlan.Build(null, "   ", null);

            Assert.That(plan.ScenesToLoad, Is.Empty);
            Assert.That(plan.ActiveSceneName, Is.Null);
        }
    }

    public class TrainingFieldLayoutTests
    {
        [Test]
        public void Ground_IsAtLeast100mSquareWithTopAtZero()
        {
            Assert.That(TrainingFieldLayout.GroundWidth, Is.GreaterThanOrEqualTo(100f));
            Assert.That(TrainingFieldLayout.GroundLength, Is.GreaterThanOrEqualTo(100f));

            float topY = TrainingFieldLayout.GroundCenterPosition.y + TrainingFieldLayout.GroundThickness * 0.5f;
            Assert.That(topY, Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void Gates_FourGatesWithTwoMetreOpeningInsideGroundBounds()
        {
            Assert.That(TrainingFieldLayout.Gates.Length, Is.EqualTo(4));
            Assert.That(TrainingFieldLayout.GateOpeningWidth, Is.EqualTo(2.0f).Within(0.2f));

            float halfWidth = TrainingFieldLayout.GroundWidth * 0.5f;
            float halfLength = TrainingFieldLayout.GroundLength * 0.5f;
            foreach (TrainingFieldLayout.GatePose gate in TrainingFieldLayout.Gates)
            {
                Assert.That(Mathf.Abs(gate.BasePosition.x), Is.LessThan(halfWidth));
                Assert.That(Mathf.Abs(gate.BasePosition.z), Is.LessThan(halfLength));
                Assert.That(gate.BasePosition.y, Is.EqualTo(0f).Within(0.0001f));
            }
        }

        [Test]
        public void SpawnAndWaypoints_StartAtPadPassThroughAllGatesAndLandAtPad()
        {
            Assert.That(TrainingFieldLayout.DroneSpawnPosition.x,
                Is.EqualTo(TrainingFieldLayout.LandingPadPosition.x).Within(0.0001f));
            Assert.That(TrainingFieldLayout.DroneSpawnPosition.z,
                Is.EqualTo(TrainingFieldLayout.LandingPadPosition.z).Within(0.0001f));
            Assert.That(TrainingFieldLayout.DroneSpawnPosition.y,
                Is.GreaterThan(TrainingFieldLayout.LandingPadHeight));

            Vector3[] waypoints = TrainingFieldLayout.BuildDefaultWaypointLoop();
            Assert.That(waypoints.Length, Is.GreaterThanOrEqualTo(TrainingFieldLayout.Gates.Length + 2));
            Assert.That(waypoints[0], Is.EqualTo(TrainingFieldLayout.DroneSpawnPosition));

            foreach (TrainingFieldLayout.GatePose gate in TrainingFieldLayout.Gates)
            {
                Vector3 center = TrainingFieldLayout.GetGateOpeningCenter(gate);
                Assert.That(waypoints, Has.Member(center), $"Waypoint loop should pass through {gate.Name} centre.");
            }

            Vector3 finalWaypoint = waypoints[waypoints.Length - 1];
            Assert.That(finalWaypoint.x, Is.EqualTo(TrainingFieldLayout.LandingPadPosition.x).Within(0.0001f));
            Assert.That(finalWaypoint.z, Is.EqualTo(TrainingFieldLayout.LandingPadPosition.z).Within(0.0001f));
            Assert.That(finalWaypoint.y, Is.LessThanOrEqualTo(0.05f));
        }
    }

    public class SceneBuilderTests
    {
        private string _tempFolder;
        private string _previousScenePath;
        private EditorBuildSettingsScene[] _previousBuildScenes;
        private bool _buildSettingsModified;

        [SetUp]
        public void SetUp()
        {
            _previousScenePath = SceneManager.GetActiveScene().path;
            _previousBuildScenes = EditorBuildSettings.scenes;
            _buildSettingsModified = false;
            _tempFolder = AssetDatabase.GenerateUniqueAssetPath(
                SceneBuilderUtility.ScenesFolder + "/_BuilderTest");
        }

        [TearDown]
        public void TearDown()
        {
            if (_buildSettingsModified && _previousBuildScenes != null)
            {
                EditorBuildSettings.scenes = _previousBuildScenes;
            }

            string activePath = SceneManager.GetActiveScene().path;
            if (!string.IsNullOrEmpty(_tempFolder) &&
                activePath.StartsWith(_tempFolder, StringComparison.Ordinal))
            {
                if (!string.IsNullOrEmpty(_previousScenePath) &&
                    !_previousScenePath.StartsWith(_tempFolder, StringComparison.Ordinal) &&
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(_previousScenePath) != null)
                {
                    EditorSceneManager.OpenScene(_previousScenePath, OpenSceneMode.Single);
                }
                else
                {
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                }
            }

            if (!string.IsNullOrEmpty(_tempFolder) && AssetDatabase.IsValidFolder(_tempFolder))
            {
                AssetDatabase.DeleteAsset(_tempFolder);
            }
        }

        [Test]
        public void BootstrapBuilder_IsIdempotentAndContainsOnlyConfiguredLoader()
        {
            string scenePath = _tempFolder + "/Bootstrap.unity";

            Scene first = BootstrapSceneBuilder.BuildAtPath(scenePath);
            string[] firstRoots = GetRootNames(first);
            string[] firstHierarchy = GetHierarchyPaths(first);

            Scene second = BootstrapSceneBuilder.BuildAtPath(scenePath);
            Assert.That(GetRootNames(second), Is.EqualTo(firstRoots));
            Assert.That(GetHierarchyPaths(second), Is.EqualTo(firstHierarchy));

            Scene reopened = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            GameObject[] roots = reopened.GetRootGameObjects();
            Assert.That(roots.Length, Is.EqualTo(1));
            Assert.That(roots[0].name, Is.EqualTo("SceneLoader"));

            var loader = roots[0].GetComponent<AdditiveSceneLoader>();
            Assert.That(loader, Is.Not.Null);
            Assert.That(loader.ScenesToLoad, Is.EqualTo(new[]
            {
                SceneBuilderUtility.TrainingFieldSceneName,
                SceneBuilderUtility.GameplaySceneName,
            }));
            Assert.That(loader.ActiveSceneName, Is.EqualTo(SceneBuilderUtility.TrainingFieldSceneName));
            Assert.That(FindComponentsInScene<Camera>(reopened), Is.Empty);
            Assert.That(FindComponentsInScene<Light>(reopened), Is.Empty);
        }

        [Test]
        public void TrainingFieldBuilder_IsIdempotentAndBuildsGreyboxEnvironment()
        {
            string scenePath = _tempFolder + "/TrainingField.unity";

            Scene first = TrainingFieldSceneBuilder.BuildAtPath(scenePath);
            string[] firstRoots = GetRootNames(first);
            string[] firstHierarchy = GetHierarchyPaths(first);

            Scene second = TrainingFieldSceneBuilder.BuildAtPath(scenePath);
            Assert.That(GetRootNames(second), Is.EqualTo(firstRoots));
            Assert.That(GetHierarchyPaths(second), Is.EqualTo(firstHierarchy));

            Scene reopened = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Assert.That(GetRootNames(reopened), Is.EquivalentTo(new[]
            {
                "Lighting",
                "Environment",
                "LandingPad",
                "Gates",
                "GroundMarkings",
                "Perimeter",
                "BaseCamp",
                "TrainingAids",
                "ResponseVillage",
                "ContainerYard",
                "Trees",
            }));

            Light[] lights = FindComponentsInScene<Light>(reopened);
            Assert.That(lights.Length, Is.EqualTo(1));
            Assert.That(lights[0].type, Is.EqualTo(LightType.Directional));
            Assert.That(FindComponentsInScene<Camera>(reopened), Is.Empty);

            // One global post-processing volume with the field profile, next to the sun (#108).
            var volumes = FindComponentsInScene<UnityEngine.Rendering.Volume>(reopened);
            Assert.That(volumes.Length, Is.EqualTo(1));
            Assert.That(volumes[0].isGlobal, Is.True);
            Assert.That(volumes[0].sharedProfile, Is.EqualTo(AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(FieldLook.VolumePath)));
            Assert.That(volumes[0].transform.parent.name, Is.EqualTo(TrainingFieldSceneBuilder.LightingRoot));

            GameObject environment = FindRoot(reopened, "Environment");
            Transform ground = environment.transform.Find("Ground");
            Assert.That(ground, Is.Not.Null);
            Assert.That(ground.GetComponent<ProBuilderMesh>(), Is.Not.Null);

            var groundFilter = ground.GetComponent<MeshFilter>();
            Assert.That(groundFilter, Is.Not.Null);
            Assert.That(groundFilter.sharedMesh, Is.Not.Null);
            Bounds localBounds = groundFilter.sharedMesh.bounds;
            Assert.That(localBounds.size.x, Is.GreaterThanOrEqualTo(100f));
            Assert.That(localBounds.size.z, Is.GreaterThanOrEqualTo(100f));
            float groundTopY = ground.position.y + localBounds.max.y;
            Assert.That(groundTopY, Is.EqualTo(0f).Within(0.001f));
            Assert.That(ground.GetComponent<Collider>(), Is.Not.Null);

            GameObject gates = FindRoot(reopened, "Gates");
            Assert.That(gates.transform.childCount, Is.EqualTo(4));
            for (int i = 0; i < gates.transform.childCount; i++)
            {
                Transform gate = gates.transform.GetChild(i);
                Assert.That(gate.Find("LeftPost"), Is.Not.Null);
                Assert.That(gate.Find("RightPost"), Is.Not.Null);
                Assert.That(gate.Find("Crossbar"), Is.Not.Null);

                var trigger = gate.GetComponent<FlyZone.Missions.GateTrigger>();
                Assert.That(trigger, Is.Not.Null, "Each gate reports passes to the mission.");
                Assert.That(trigger.Index, Is.EqualTo(i));
                Assert.That(trigger.OpeningSize, Is.EqualTo(new Vector2(TrainingFieldLayout.GateOpeningWidth, TrainingFieldLayout.GateOpeningHeight)));
                Assert.That(gate.Find("NextMarker").gameObject.activeSelf, Is.False, "The next-gate marker starts hidden.");
            }

            GameObject landingPad = FindRoot(reopened, "LandingPad");
            Assert.That(landingPad.transform.Find("PadBase"), Is.Not.Null);

            // Pad, ground and gates must be told apart at a glance: different materials, one per gate.
            Material groundMaterial = ground.GetComponent<MeshRenderer>().sharedMaterial;
            Material padMaterial = landingPad.transform.Find("PadBase").GetComponent<MeshRenderer>().sharedMaterial;
            Assert.That(groundMaterial, Is.Not.Null);
            Assert.That(padMaterial, Is.Not.EqualTo(groundMaterial));
            var gateMaterials = new HashSet<Material>();
            for (int i = 0; i < gates.transform.childCount; i++)
            {
                Material gateMaterial = gates.transform.GetChild(i).Find("LeftPost").GetComponent<MeshRenderer>().sharedMaterial;
                Assert.That(gateMaterial, Is.Not.EqualTo(groundMaterial));
                Assert.That(gateMaterial, Is.Not.EqualTo(padMaterial));
                gateMaterials.Add(gateMaterial);
            }

            Assert.That(gateMaterials.Count, Is.EqualTo(4), "Each gate has its own colour.");
            Assert.That(AssetDatabase.GetAssetPath(groundMaterial), Does.StartWith(TrainingFieldAssets.MaterialFolder));

            AssertMetricUvs(reopened);
            AssertTreesAndTufts(reopened);

            Assert.That(RenderSettings.fog, Is.True);
            Assert.That(RenderSettings.skybox, Is.Not.Null);
            Assert.That(FindRoot(reopened, "Trees").transform.childCount, Is.GreaterThanOrEqualTo(100));
            Assert.That(GameObjectUtility.GetStaticEditorFlags(ground.gameObject) & StaticEditorFlags.BatchingStatic,
                Is.EqualTo(StaticEditorFlags.BatchingStatic));

            foreach (string group in TrainingFieldDressing.PropGroups)
            {
                Transform groupRoot = FindRoot(reopened, group).transform;
                foreach (PropSpec spec in TrainingFieldDressing.Props.Where(p => p.Group == group))
                {
                    Assert.That(groupRoot.Find(spec.Name), Is.Not.Null, $"{group}/{spec.Name} missing.");
                }
            }
        }

        /// <summary>Detailed looks, unchanged physics: simple colliders on the trees and none on the grass.</summary>
        private static void AssertTreesAndTufts(Scene scene)
        {
            foreach (Transform tree in FindRoot(scene, "Trees").transform)
            {
                Assert.That(tree.Find("Trunk").GetComponent<CapsuleCollider>(), Is.Not.Null);
                var crown = tree.Find("Crown").GetComponent<MeshCollider>();
                Assert.That(crown.convex, Is.True);
                Assert.That(crown.sharedMesh.triangles.Length / 3, Is.LessThanOrEqualTo(80), "Trees must not collide with their leaves.");
                Assert.That(crown.GetComponent<MeshRenderer>().sharedMaterials.Length, Is.EqualTo(2));
            }

            Transform tufts = FindRoot(scene, "Environment").transform.Find(GrassTufts.RootName);
            int expected = GrassTufts.Cells().Count + GrassTufts.Fringes().Count + GrassTufts.Clumps().Count;
            Assert.That(tufts.childCount, Is.EqualTo(expected));
            Assert.That(tufts.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(tufts.GetComponentsInChildren<MeshRenderer>(true).All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off), Is.True);
            foreach (Transform tuft in tufts)
            {
                LOD[] lods = tuft.GetComponent<LODGroup>().GetLODs();
                Assert.That(lods[lods.Length - 1].screenRelativeTransitionHeight, Is.GreaterThan(0f), "Tufts disappear with distance.");
                Assert.That(GameObjectUtility.GetStaticEditorFlags(tuft.gameObject) & StaticEditorFlags.BatchingStatic, Is.EqualTo((StaticEditorFlags)0),
                    "Static batching would store every blade again for every cell.");
            }
        }

        /// <summary>One UV unit is one metre: each triangle covers the same area in UV space as in the scene.</summary>
        private static void AssertMetricUvs(Scene scene)
        {
            int checkedCount = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!TrainingFieldAssets.NeedsMetricUv(renderer.sharedMaterial))
                    {
                        continue;
                    }

                    checkedCount++;
                    Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    Vector3[] p = mesh.vertices.Select(renderer.transform.TransformPoint).ToArray();
                    Vector2[] uv = mesh.uv;
                    int[] t = mesh.triangles;
                    float world = 0f;
                    float mapped = 0f;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        world += Vector3.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]).magnitude;
                        Vector2 a = uv[t[i + 1]] - uv[t[i]];
                        Vector2 b = uv[t[i + 2]] - uv[t[i]];
                        mapped += Mathf.Abs(a.x * b.y - a.y * b.x);
                    }

                    Assert.That(mapped, Is.EqualTo(world).Within(world * 0.03f), $"{renderer.name} does not unwrap in metres.");
                    Assert.That(mesh.tangents.Length, Is.EqualTo(mesh.vertexCount), $"{renderer.name} has no tangents for its normal map.");
                }
            }

            Assert.That(checkedCount, Is.GreaterThan(40));
        }

        [Test]
        public void GameplayBuilder_IsIdempotentAndContainsExpectedPlaceholders()
        {
            string scenePath = _tempFolder + "/Gameplay.unity";

            Scene first = GameplaySceneBuilder.BuildAtPath(scenePath);
            string[] firstRoots = GetRootNames(first);
            string[] firstHierarchy = GetHierarchyPaths(first);

            Scene second = GameplaySceneBuilder.BuildAtPath(scenePath);
            Assert.That(GetRootNames(second), Is.EqualTo(firstRoots));
            Assert.That(GetHierarchyPaths(second), Is.EqualTo(firstHierarchy));

            Scene reopened = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Assert.That(GetRootNames(reopened), Is.EquivalentTo(new[]
            {
                "DroneSpawn",
                "Drone",
                "Main Camera",
                "CameraRig",
                "MissionManager",
                "HUD",
                GameplaySceneBuilder.PreflightObjectName,
                GameplaySceneBuilder.WindsockName,
                GameplaySceneBuilder.SettingsObjectName,
                GameplaySceneBuilder.StickHudObjectName,
                GameplaySceneBuilder.FlightHelpObjectName,
                GameplaySceneBuilder.SearchHudObjectName,
            }));

            GameObject droneSpawn = FindRoot(reopened, "DroneSpawn");
            Assert.That(droneSpawn.transform.position, Is.EqualTo(TrainingFieldLayout.DroneSpawnPosition));

            GameObject droneGo = FindRoot(reopened, "Drone");
            Assert.That(droneGo.GetComponent<FlyZone.Drone.DronePilot>(), Is.Not.Null);
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(droneGo), Is.Not.Null, "The drone must be a prefab instance.");
            Assert.That(droneGo.transform.position, Is.EqualTo(TrainingFieldLayout.DroneSpawnPosition));

            Assert.That(new SerializedObject(droneGo.GetComponent<FlyZone.Drone.FlightHelpOverlay>()).FindProperty("document").objectReferenceValue,
                Is.EqualTo(FindRoot(reopened, GameplaySceneBuilder.FlightHelpObjectName).GetComponent<UnityEngine.UIElements.UIDocument>()),
                "the drone in the scene fills the help panel");
            Assert.That(FindRoot(reopened, "HUD").GetComponent<FlyZone.UI.PanelLanguage>(), Is.Not.Null, "the flight panels turn for Arabic");

            GameObject rigGo = FindRoot(reopened, "CameraRig");
            var rig = rigGo.GetComponent<FlyZone.Drone.DroneCameraRig>();
            Assert.That(rig, Is.Not.Null);
            Assert.That(rig.Target, Is.EqualTo(droneGo.transform));
            Assert.That(rig.Settings, Is.Not.Null);
            var binding = new SerializedObject(rigGo.GetComponent<FlyZone.Drone.CameraToggleBinding>());
            Assert.That(binding.FindProperty("input").objectReferenceValue, Is.Not.Null);
            Assert.That(binding.FindProperty("rig").objectReferenceValue, Is.EqualTo(rig));

            GameObject cameraGo = FindRoot(reopened, "Main Camera");
            Assert.That(cameraGo.tag, Is.EqualTo("MainCamera"));
            Assert.That(cameraGo.GetComponent<Camera>(), Is.Not.Null);
            Assert.That(cameraGo.GetComponent<AudioListener>(), Is.Not.Null);
            Assert.That(cameraGo.GetComponent<CinemachineBrain>(), Is.Not.Null);
            // Every Gameplay camera shows the field's post-processing with SMAA (#108).
            foreach (var cam in FindComponentsInScene<Camera>(reopened))
            {
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                Assert.That(data, Is.Not.Null, cam.name);
                Assert.That(data.renderPostProcessing, Is.True, cam.name);
                Assert.That(data.antialiasing, Is.EqualTo(AntialiasingMode.SubpixelMorphologicalAntiAliasing), cam.name);
            }

            GameObject managerGo = FindRoot(reopened, "MissionManager");
            var director = new SerializedObject(managerGo.GetComponent<FlyZone.Missions.MissionDirector>());
            Assert.That(director.FindProperty("definition").objectReferenceValue,
                Is.EqualTo(AssetDatabase.LoadAssetAtPath<FlyZone.Missions.MissionDefinition>(MissionDefinitionBuilder.Training01Path)));
            Assert.That(director.FindProperty("drone").objectReferenceValue, Is.EqualTo(droneGo.GetComponent<FlyZone.Drone.QuadBody>()));
            Assert.That(director.FindProperty("useMockDrone").boolValue, Is.False, "The learner flies by default.");
            Transform mock = managerGo.transform.Find(GameplaySceneBuilder.MockDroneName);
            Assert.That(mock.gameObject.activeSelf, Is.False);
            Assert.That(director.FindProperty("mockDrone").objectReferenceValue, Is.EqualTo(mock.GetComponent<MockDrone>()));

            GameObject hudGo = FindRoot(reopened, "HUD");
            var document = hudGo.GetComponent<UnityEngine.UIElements.UIDocument>();
            Assert.That(document.visualTreeAsset, Is.Not.Null);
            Assert.That(document.panelSettings, Is.Not.Null);
            Assert.That(new SerializedObject(hudGo.GetComponent<FlyZone.UI.Missions.MissionHudPresenter>())
                .FindProperty("director").objectReferenceValue, Is.EqualTo(managerGo.GetComponent<FlyZone.Missions.MissionDirector>()));

            // The pre-flight check shares the HUD panel and holds the drone's own arm switch.
            GameObject preflightGo = FindRoot(reopened, GameplaySceneBuilder.PreflightObjectName);
            var preflightDocument = preflightGo.GetComponent<UnityEngine.UIElements.UIDocument>();
            Assert.That(preflightDocument.visualTreeAsset, Is.Not.Null);
            Assert.That(preflightDocument.panelSettings, Is.EqualTo(document.panelSettings));
            var preflight = new SerializedObject(preflightGo.GetComponent<FlyZone.UI.Missions.PreflightPresenter>());
            Assert.That(preflight.FindProperty("drone").objectReferenceValue,
                Is.EqualTo(droneGo.GetComponent<FlyZone.Drone.Input.FlightInput>()));
            Assert.That(preflight.FindProperty("director").objectReferenceValue,
                Is.EqualTo(managerGo.GetComponent<FlyZone.Missions.MissionDirector>()));

            // The settings menu shares the HUD panel, above it, and holds the drone's arm switch while paused.
            GameObject settingsGo = FindRoot(reopened, GameplaySceneBuilder.SettingsObjectName);
            var settingsDocument = settingsGo.GetComponent<UnityEngine.UIElements.UIDocument>();
            Assert.That(settingsDocument.visualTreeAsset, Is.Not.Null);
            Assert.That(settingsDocument.panelSettings, Is.EqualTo(document.panelSettings));
            Assert.That(settingsDocument.sortingOrder, Is.GreaterThan(preflightDocument.sortingOrder));
            Assert.That(new SerializedObject(settingsGo.GetComponent<FlyZone.UI.Missions.SettingsPresenter>()).FindProperty("drone").objectReferenceValue,
                Is.EqualTo(droneGo.GetComponent<FlyZone.Drone.Input.FlightInput>()));

            // The on-screen sticks share the HUD panel and read the drone's pilot.
            GameObject sticksGo = FindRoot(reopened, GameplaySceneBuilder.StickHudObjectName);
            var sticksDocument = sticksGo.GetComponent<UnityEngine.UIElements.UIDocument>();
            Assert.That(sticksDocument.visualTreeAsset, Is.Not.Null);
            Assert.That(sticksDocument.panelSettings, Is.EqualTo(document.panelSettings));
            Assert.That(sticksDocument.sortingOrder, Is.LessThan(preflightDocument.sortingOrder), "the check and the menu draw over the sticks");
            Assert.That(new SerializedObject(sticksGo.GetComponent<FlyZone.UI.Flight.StickHudPresenter>()).FindProperty("drone").objectReferenceValue,
                Is.EqualTo(droneGo.GetComponent<FlyZone.Drone.DronePilot>()));

            // The windsock shows the flyable drone's wind.
            GameObject windsockGo = FindRoot(reopened, GameplaySceneBuilder.WindsockName);
            var windsock = new SerializedObject(windsockGo.GetComponent<FlyZone.Drone.Windsock>());
            Assert.That(windsock.FindProperty("source").objectReferenceValue, Is.EqualTo(droneGo.GetComponent<FlyZone.Drone.QuadBody>()));
            Assert.That(windsock.FindProperty("swivel").objectReferenceValue, Is.EqualTo(windsockGo.transform.Find(GameplaySceneBuilder.WindsockSwivelName)));
            Assert.That(windsock.FindProperty("joints").arraySize, Is.EqualTo(5));
            Assert.That(windsock.FindProperty("bands").arraySize, Is.EqualTo(5));
            Assert.That(windsockGo.transform.position, Is.EqualTo(TrainingFieldLayout.WindsockPosition));

            Assert.That(FindComponentsInScene<Light>(reopened), Is.Empty);
        }

        [Test]
        public void BuildSettings_DefaultOrderIsHangarBootstrapTrainingFieldGameplay()
        {
            Assert.That(SceneBuilderUtility.DefaultBuildScenePaths, Is.EqualTo(new[]
            {
                SceneBuilderUtility.HangarScenePath,
                SceneBuilderUtility.BootstrapScenePath,
                SceneBuilderUtility.TrainingFieldScenePath,
                SceneBuilderUtility.GameplayScenePath,
            }));
        }

        [Test]
        public void BuildSettings_SetBuildSettingsReplacesExistingEntriesInOrder()
        {
            string bootstrapPath = _tempFolder + "/Bootstrap.unity";
            string trainingFieldPath = _tempFolder + "/TrainingField.unity";
            string gameplayPath = _tempFolder + "/Gameplay.unity";

            BootstrapSceneBuilder.BuildAtPath(bootstrapPath);
            TrainingFieldSceneBuilder.BuildAtPath(trainingFieldPath);
            GameplaySceneBuilder.BuildAtPath(gameplayPath);

            _buildSettingsModified = true;
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", true),
            };

            string[] expected = { bootstrapPath, trainingFieldPath, gameplayPath };
            SceneBuilderUtility.SetBuildSettings(expected);

            EditorBuildSettingsScene[] actual = EditorBuildSettings.scenes;
            Assert.That(actual.Select(s => s.path).ToArray(), Is.EqualTo(expected));
            Assert.That(actual.All(s => s.enabled), Is.True);
        }

        [Test]
        public void AdditiveSceneLoader_EverySerializedFieldHasTooltip()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (FieldInfo field in typeof(AdditiveSceneLoader).GetFields(flags))
            {
                bool isSerialized = field.IsDefined(typeof(SerializeField), false)
                    || (field.IsPublic && !field.IsDefined(typeof(NonSerializedAttribute), false));
                if (!isSerialized)
                {
                    continue;
                }

                var tooltip = (TooltipAttribute)Attribute.GetCustomAttribute(field, typeof(TooltipAttribute));
                Assert.That(tooltip, Is.Not.Null, $"AdditiveSceneLoader.{field.Name} is missing [Tooltip].");
                Assert.That(tooltip.tooltip, Is.Not.Null.And.Not.Empty);
            }
        }

        private static string[] GetRootNames(Scene scene)
        {
            return scene.GetRootGameObjects().Select(go => go.name).ToArray();
        }

        private static string[] GetHierarchyPaths(Scene scene)
        {
            var paths = new List<string>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                CollectPaths(root.transform, string.Empty, paths);
            }

            return paths.ToArray();
        }

        private static void CollectPaths(Transform current, string prefix, List<string> paths)
        {
            string path = string.IsNullOrEmpty(prefix) ? current.name : prefix + "/" + current.name;
            paths.Add(path);
            for (int i = 0; i < current.childCount; i++)
            {
                CollectPaths(current.GetChild(i), path, paths);
            }
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            GameObject found = scene.GetRootGameObjects().FirstOrDefault(go => go.name == name);
            Assert.That(found, Is.Not.Null, $"Missing root GameObject '{name}' in scene '{scene.name}'.");
            return found;
        }

        private static T[] FindComponentsInScene<T>(Scene scene) where T : Component
        {
            var results = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                results.AddRange(root.GetComponentsInChildren<T>(true));
            }

            return results.ToArray();
        }
    }
}
