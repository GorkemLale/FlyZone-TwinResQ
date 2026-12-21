using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Shared constants and helpers for idempotent FlyZone scene builders.
    /// Scenes are built from scratch with <see cref="EditorSceneManager.NewScene"/>
    /// and saved so re-running a builder yields an identical result.
    /// </summary>
    public static class SceneBuilderUtility
    {
        public const string BootstrapSceneName = "Bootstrap";
        public const string TrainingFieldSceneName = "TrainingField";
        public const string GameplaySceneName = "Gameplay";

        public const string ScenesFolder = "Assets/_Project/Scenes";
        public const string BootstrapScenePath = ScenesFolder + "/" + BootstrapSceneName + ".unity";
        public const string TrainingFieldScenePath = ScenesFolder + "/" + TrainingFieldSceneName + ".unity";
        public const string GameplayScenePath = ScenesFolder + "/" + GameplaySceneName + ".unity";

        public const string HangarScenePath = ScenesFolder + "/Hangar.unity";

        // The Hangar comes first: learners build a drone, then fly it (Bootstrap loads the field and the drone).
        public static readonly string[] DefaultBuildScenePaths =
        {
            HangarScenePath,
            BootstrapScenePath,
            TrainingFieldScenePath,
            GameplayScenePath,
        };

        /// <summary>
        /// Rebuilds Bootstrap, TrainingField and Gameplay scenes and updates Build Settings.
        /// Suitable for batch mode via <c>-executeMethod FlyZone.EditorTools.SceneBuilderUtility.BuildAll</c>.
        /// </summary>
        [MenuItem("FlyZone/Build/All Scenes")]
        public static void BuildAll()
        {
            if (!ConfirmDiscardModifiedScenesIfInteractive())
            {
                return;
            }

            BootstrapSceneBuilder.BuildAtPath(BootstrapScenePath);
            TrainingFieldSceneBuilder.BuildAtPath(TrainingFieldScenePath);
            GameplaySceneBuilder.BuildAtPath(GameplayScenePath);
            HangarSceneBuilder.Build();
            UpdateBuildSettings();
            Debug.Log("[FlyZone] Built Bootstrap, TrainingField and Gameplay scenes and updated Build Settings.");
        }

        /// <summary>
        /// Replaces <see cref="EditorBuildSettings.scenes"/> with Hangar (0), Bootstrap (1),
        /// TrainingField (2) and Gameplay (3), dropping any other entries.
        /// </summary>
        public static void UpdateBuildSettings()
        {
            SetBuildSettings(DefaultBuildScenePaths);
        }

        internal static void SetBuildSettings(IReadOnlyList<string> scenePaths)
        {
            if (scenePaths == null)
            {
                throw new ArgumentNullException(nameof(scenePaths));
            }

            var entries = new EditorBuildSettingsScene[scenePaths.Count];
            for (int i = 0; i < scenePaths.Count; i++)
            {
                entries[i] = new EditorBuildSettingsScene(scenePaths[i], true);
            }

            EditorBuildSettings.scenes = entries;
        }

        internal static bool ConfirmDiscardModifiedScenesIfInteractive()
        {
            return Application.isBatchMode || EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }

        internal static Scene BuildScene(string scenePath, Action<Scene> populate)
        {
            if (string.IsNullOrWhiteSpace(scenePath))
            {
                throw new ArgumentException("Scene path must be non-empty.", nameof(scenePath));
            }

            EnsureParentFolderExists(scenePath);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            populate?.Invoke(scene);
            EditorSceneManager.MarkSceneDirty(scene);

            if (!EditorSceneManager.SaveScene(scene, scenePath))
            {
                throw new InvalidOperationException($"[FlyZone] Failed to save scene to '{scenePath}'.");
            }

            return scene;
        }

        internal static Material GetDefaultMaterial()
        {
            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline != null
                ? GraphicsSettings.currentRenderPipeline
                : GraphicsSettings.defaultRenderPipeline;

            if (pipeline != null && pipeline.defaultMaterial != null)
            {
                return pipeline.defaultMaterial;
            }

            return AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
        }

        internal static ProBuilderMesh CreateBox(
            string name,
            Transform parent,
            Vector3 localPosition,
            Vector3 size,
            Material material,
            bool addCollider = true)
        {
            ProBuilderMesh mesh = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            GameObject go = mesh.gameObject;
            go.name = name;
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            if (material != null)
            {
                mesh.SetMaterial(mesh.faces, material);
            }

            mesh.ToMesh();
            mesh.Refresh();

            if (addCollider && !go.TryGetComponent<Collider>(out _))
            {
                var collider = go.AddComponent<BoxCollider>();
                collider.size = size;
                collider.center = Vector3.zero;
            }

            return mesh;
        }

        internal static SerializedProperty FindRequiredProperty(SerializedObject serializedObject, string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException(
                    $"[FlyZone] Serialized property '{propertyName}' was not found on {serializedObject.targetObject.GetType().Name}.");
            }

            return property;
        }

        internal static void EnsureFolderFor(string assetPath) => EnsureParentFolderExists(assetPath);

        private static void EnsureParentFolderExists(string assetPath)
        {
            int lastSlash = assetPath.LastIndexOf('/');
            if (lastSlash <= 0)
            {
                return;
            }

            string folderPath = assetPath.Substring(0, lastSlash);
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
