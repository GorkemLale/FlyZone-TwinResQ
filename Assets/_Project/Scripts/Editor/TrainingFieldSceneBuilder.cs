using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Idempotent builder for the greybox <see cref="SceneBuilderUtility.TrainingFieldScenePath"/> scene.
    /// Holds environment geometry (ProBuilder ground, landing pad, four gates) and lighting only.
    /// </summary>
    public static class TrainingFieldSceneBuilder
    {
        /// <summary>
        /// Rebuilds TrainingField.unity and updates Build Settings.
        /// Suitable for batch mode via <c>-executeMethod FlyZone.EditorTools.TrainingFieldSceneBuilder.Build</c>.
        /// </summary>
        [MenuItem("FlyZone/Build/TrainingField Scene")]
        public static void Build()
        {
            if (!SceneBuilderUtility.ConfirmDiscardModifiedScenesIfInteractive())
            {
                return;
            }

            BuildAtPath(SceneBuilderUtility.TrainingFieldScenePath);
            SceneBuilderUtility.UpdateBuildSettings();
            Debug.Log($"[FlyZone] Built {SceneBuilderUtility.TrainingFieldScenePath} and updated Build Settings.");
        }

        internal static Scene BuildAtPath(string scenePath)
        {
            return SceneBuilderUtility.BuildScene(scenePath, Populate);
        }

        private static void Populate(Scene scene)
        {
            Material defaultMaterial = SceneBuilderUtility.GetDefaultMaterial();

            BuildLighting();
            BuildEnvironment(defaultMaterial);
            BuildLandingPad(defaultMaterial);
            BuildGates(defaultMaterial);
        }

        private static void BuildLighting()
        {
            var lightingRoot = new GameObject("Lighting");

            var lightGo = new GameObject("Directional Light");
            lightGo.transform.SetParent(lightingRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 3f, 0f);
            lightGo.transform.localRotation = Quaternion.Euler(50f, -30f, 0f);

            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Color.white;
            light.intensity = 2f;
            light.shadows = LightShadows.Soft;
            light.useColorTemperature = true;
            light.colorTemperature = 5000f;

            if (!lightGo.TryGetComponent<UniversalAdditionalLightData>(out _))
            {
                lightGo.AddComponent<UniversalAdditionalLightData>();
            }

            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Skybox;
        }

        private static void BuildEnvironment(Material material)
        {
            var environmentRoot = new GameObject("Environment");
            SceneBuilderUtility.CreateBox(
                "Ground",
                environmentRoot.transform,
                TrainingFieldLayout.GroundCenterPosition,
                TrainingFieldLayout.GroundSize,
                material,
                addCollider: true);
        }

        private static void BuildLandingPad(Material material)
        {
            var padRoot = new GameObject("LandingPad");
            padRoot.transform.position = TrainingFieldLayout.LandingPadPosition;
            SceneBuilderUtility.CreateBox(
                "PadBase",
                padRoot.transform,
                TrainingFieldLayout.LandingPadCenterPosition,
                TrainingFieldLayout.LandingPadScale,
                material,
                addCollider: true);
        }

        private static void BuildGates(Material material)
        {
            var gatesRoot = new GameObject("Gates");

            float postOffsetX = (TrainingFieldLayout.GateOpeningWidth + TrainingFieldLayout.GateBeamThickness) * 0.5f;
            var postSize = new Vector3(
                TrainingFieldLayout.GateBeamThickness,
                TrainingFieldLayout.GateOpeningHeight,
                TrainingFieldLayout.GateBeamThickness);
            var crossbarSize = new Vector3(
                TrainingFieldLayout.GateOpeningWidth + TrainingFieldLayout.GateBeamThickness * 2f,
                TrainingFieldLayout.GateBeamThickness,
                TrainingFieldLayout.GateBeamThickness);
            float crossbarY = TrainingFieldLayout.GateOpeningHeight + TrainingFieldLayout.GateBeamThickness * 0.5f;

            for (int i = 0; i < TrainingFieldLayout.Gates.Length; i++)
            {
                TrainingFieldLayout.GatePose pose = TrainingFieldLayout.Gates[i];
                var gateRoot = new GameObject(pose.Name);
                gateRoot.transform.SetParent(gatesRoot.transform, false);
                gateRoot.transform.localPosition = pose.BasePosition;
                gateRoot.transform.localRotation = Quaternion.Euler(0f, pose.YawDegrees, 0f);

                SceneBuilderUtility.CreateBox(
                    "LeftPost",
                    gateRoot.transform,
                    new Vector3(-postOffsetX, TrainingFieldLayout.GateOpeningHeight * 0.5f, 0f),
                    postSize,
                    material,
                    addCollider: true);

                SceneBuilderUtility.CreateBox(
                    "RightPost",
                    gateRoot.transform,
                    new Vector3(postOffsetX, TrainingFieldLayout.GateOpeningHeight * 0.5f, 0f),
                    postSize,
                    material,
                    addCollider: true);

                SceneBuilderUtility.CreateBox(
                    "Crossbar",
                    gateRoot.transform,
                    new Vector3(0f, crossbarY, 0f),
                    crossbarSize,
                    material,
                    addCollider: true);
            }
        }
    }
}
