using FlyZone.Missions;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using M = FlyZone.EditorTools.TrainingFieldAssets;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Idempotent builder for the <see cref="SceneBuilderUtility.TrainingFieldScenePath"/> scene: an outdoor
    /// training ground with the pad and four-gate loop from <see cref="TrainingFieldLayout"/>, plus the zones,
    /// props, perimeter, trees and horizon from <see cref="TrainingFieldDressing"/>. Environment and lighting only;
    /// the drone and cameras live in Gameplay.
    /// </summary>
    public static class TrainingFieldSceneBuilder
    {
        public const string LightingRoot = "Lighting";
        public const string EnvironmentRoot = "Environment";
        public const string LandingPadRoot = "LandingPad";
        public const string GatesRoot = "Gates";
        public const string GroundMarkingsRoot = "GroundMarkings";
        public const string PerimeterRoot = "Perimeter";
        public const string TreesRoot = "Trees";

        public static readonly Color FogColor = new Color(0.74f, 0.80f, 0.86f, 1f);
        public const float FogStart = 90f;
        public const float FogEnd = 420f;
        public const int MownStripeCount = 9;
        public const int TreeVariants = 3;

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
            M.BeginBuild();
            var props = new TrainingFieldPropBuilder(
                M.GetMesh("TF_Cone", () => WithTangents(LowPolyMeshes.Cone(12))),
                M.GetMesh("TF_Prism", () => WithTangents(LowPolyMeshes.Prism())),
                M.GetMesh("TF_Rock", () => WithTangents(LowPolyMeshes.Rock(seed: 11, jitter: 0.18f))));

            BuildLighting();
            Transform environment = BuildEnvironment(props);
            BuildLandingPad();
            BuildGates();
            BuildGroundMarkings();
            BuildPerimeter();
            BuildProps(props);
            BuildTrees(props);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != LightingRoot)
                {
                    ApplyMetricUvs(root);
                    // Trees repeat a few detailed meshes: batching would store a copy of them per tree.
                    if (root.name != TreesRoot)
                    {
                        MarkStatic(root.transform);
                    }
                }
            }

            // Added last: the tufts must not be static-batched either, for the same reason.
            GrassTufts.Build(environment);
        }

        private static void BuildLighting()
        {
            var lightingRoot = new GameObject(LightingRoot);

            var lightGo = new GameObject("Directional Light");
            lightGo.transform.SetParent(lightingRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 3f, 0f);
            lightGo.transform.localRotation = Quaternion.Euler(42f, -35f, 0f);

            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Color.white;
            light.intensity = 1.7f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.85f;
            light.useColorTemperature = true;
            light.colorTemperature = 5600f;

            if (!lightGo.TryGetComponent<UniversalAdditionalLightData>(out _))
            {
                lightGo.AddComponent<UniversalAdditionalLightData>();
            }

            RenderSettings.sun = light;
            RenderSettings.skybox = M.GetSkybox();

            // Trilight ambient needs no light bake, so the scene looks right straight after a rebuild.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.68f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.55f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.28f, 0.24f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;

            FieldLook.AddVolume(lightingRoot.transform);
        }

        private static Transform BuildEnvironment(TrainingFieldPropBuilder props)
        {
            var environmentRoot = new GameObject(EnvironmentRoot);
            SceneBuilderUtility.CreateBox(
                "Ground",
                environmentRoot.transform,
                TrainingFieldLayout.GroundCenterPosition,
                TrainingFieldLayout.GroundSize,
                M.Get(M.Grass),
                addCollider: true);

            // Wide, slightly lower plain under the horizon so the field never ends at a cliff.
            TrainingFieldPropBuilder.Box("GroundFar", environmentRoot.transform, new Vector3(0f, -0.1f, 0f),
                new Vector3(2000f, 0.1f, 2000f), M.GrassFar);

            var hillsRoot = new GameObject("Hills").transform;
            hillsRoot.SetParent(environmentRoot.transform, false);
            HillSpec[] hills = TrainingFieldDressing.BuildHills();
            for (int i = 0; i < hills.Length; i++)
            {
                TrainingFieldPropBuilder.Shape($"Hill_{i:00}", props.Rock, hillsRoot, hills[i].Position,
                    Quaternion.Euler(0f, hills[i].YawDegrees, 0f), hills[i].Scale, M.Hill, collider: false);
            }

            return environmentRoot.transform;
        }

        private static void BuildLandingPad()
        {
            var padRoot = new GameObject(LandingPadRoot);
            padRoot.transform.position = TrainingFieldLayout.LandingPadPosition;
            Transform pad = padRoot.transform;

            SceneBuilderUtility.CreateBox(
                "PadBase",
                pad,
                TrainingFieldLayout.LandingPadCenterPosition,
                TrainingFieldLayout.LandingPadScale,
                M.Get(M.PadDark),
                addCollider: true);

            float apron = TrainingFieldDressing.ApronSize;
            float apronTop = TrainingFieldDressing.ApronTopY;
            TrainingFieldPropBuilder.Box("Apron", pad, new Vector3(0f, apronTop * 0.5f, 0f),
                new Vector3(apron, apronTop, apron), M.Concrete, collider: false);

            // H and border painted on the pad top, thin enough that a 5-inch drone lying on its arms does not sink in.
            const float paint = 0.002f;
            float y = TrainingFieldLayout.LandingPadHeight + paint * 0.5f;
            float size = TrainingFieldLayout.LandingPadSize;
            TrainingFieldPropBuilder.Box("Marking_H_Left", pad, new Vector3(-0.38f, y, 0f), new Vector3(0.18f, paint, 1.1f), M.PaintWhite, collider: false);
            TrainingFieldPropBuilder.Box("Marking_H_Right", pad, new Vector3(0.38f, y, 0f), new Vector3(0.18f, paint, 1.1f), M.PaintWhite, collider: false);
            TrainingFieldPropBuilder.Box("Marking_H_Bar", pad, new Vector3(0f, y, 0f), new Vector3(0.58f, paint, 0.18f), M.PaintWhite, collider: false);
            float edge = size * 0.5f - 0.06f;
            TrainingFieldPropBuilder.Box("Border_S", pad, new Vector3(0f, y, -edge), new Vector3(size - 0.04f, paint, 0.1f), M.PaintYellow, collider: false);
            TrainingFieldPropBuilder.Box("Border_N", pad, new Vector3(0f, y, edge), new Vector3(size - 0.04f, paint, 0.1f), M.PaintYellow, collider: false);
            TrainingFieldPropBuilder.Box("Border_W", pad, new Vector3(-edge, y, 0f), new Vector3(0.1f, paint, size - 0.04f), M.PaintYellow, collider: false);
            TrainingFieldPropBuilder.Box("Border_E", pad, new Vector3(edge, y, 0f), new Vector3(0.1f, paint, size - 0.04f), M.PaintYellow, collider: false);
        }

        private static void BuildGates()
        {
            var gatesRoot = new GameObject(GatesRoot);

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
                Material material = M.Get(M.GateMaterials[i % M.GateMaterials.Length]);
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

                // A yellow diamond above the crossbar marks the next gate to fly through (the mission turns it on).
                GameObject marker = TrainingFieldPropBuilder.Box("NextMarker", gateRoot.transform,
                    new Vector3(0f, crossbarY + 0.8f, 0f), new Vector3(0.55f, 0.55f, 0.08f), M.PaintYellow, collider: false);
                marker.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                marker.SetActive(false);
                gateRoot.AddComponent<GateTrigger>().Configure(i,
                    new Vector2(TrainingFieldLayout.GateOpeningWidth, TrainingFieldLayout.GateOpeningHeight), marker);

                TrainingFieldPropBuilder.Box("LeftFoot", gateRoot.transform, new Vector3(-postOffsetX, 0.05f, 0f),
                    new Vector3(0.6f, 0.1f, 0.6f), M.GateFoot, collider: false);
                TrainingFieldPropBuilder.Box("RightFoot", gateRoot.transform, new Vector3(postOffsetX, 0.05f, 0f),
                    new Vector3(0.6f, 0.1f, 0.6f), M.GateFoot, collider: false);
            }
        }

        private static void BuildGroundMarkings()
        {
            var root = new GameObject(GroundMarkingsRoot).transform;
            float top = TrainingFieldDressing.PatchTopY;
            foreach (GroundPatch patch in TrainingFieldDressing.GroundPatches)
            {
                if (patch.Surface != GroundSurface.Mown)
                {
                    TrainingFieldPropBuilder.Box(patch.Name, root, new Vector3(patch.Center.x, top * 0.5f, patch.Center.y),
                        new Vector3(patch.Size.x, top, patch.Size.y), SurfaceMaterial(patch.Surface), collider: false);
                    continue;
                }

                // Mown grass in alternating stripes along x: gives speed and drift cues from the air.
                var mown = new GameObject(patch.Name).transform;
                mown.SetParent(root, false);
                int stripes = MownStripeCount;
                float width = patch.Size.x / stripes;
                for (int i = 0; i < stripes; i++)
                {
                    float x = patch.Center.x - patch.Size.x * 0.5f + width * (i + 0.5f);
                    TrainingFieldPropBuilder.Box($"Stripe_{i:00}", mown, new Vector3(x, top * 0.5f, patch.Center.y),
                        new Vector3(width, top, patch.Size.y), i % 2 == 0 ? M.GrassMown : M.GrassMownDark, collider: false);
                }
            }
        }

        private static string SurfaceMaterial(GroundSurface surface)
        {
            switch (surface)
            {
                case GroundSurface.Concrete: return M.Concrete;
                case GroundSurface.Gravel: return M.Gravel;
                default: return M.Dirt;
            }
        }

        private static void BuildPerimeter()
        {
            var root = new GameObject(PerimeterRoot).transform;
            float postH = TrainingFieldDressing.PerimeterPostHeight;
            Vector2[] posts = TrainingFieldDressing.BuildPerimeterPosts();
            for (int i = 0; i < posts.Length; i++)
            {
                TrainingFieldPropBuilder.Cylinder($"Post_{i:000}", root, new Vector3(posts[i].x, postH * 0.5f, posts[i].y),
                    new Vector3(0.08f, postH * 0.5f, 0.08f), M.PaintWhite);
            }

            var ropes = TrainingFieldDressing.BuildPerimeterRopes();
            for (int i = 0; i < ropes.Length; i++)
            {
                Vector2 a = ropes[i].Start;
                Vector2 b = ropes[i].End;
                Vector2 mid = (a + b) * 0.5f;
                bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.y - a.y);
                float length = (b - a).magnitude;
                Vector3 size = alongX ? new Vector3(length, 0.04f, 0.04f) : new Vector3(0.04f, 0.04f, length);
                TrainingFieldPropBuilder.Box($"Rope_{i}", root, new Vector3(mid.x, TrainingFieldDressing.PerimeterRopeHeight, mid.y),
                    size, M.SafetyOrange, collider: false);
            }
        }

        private static void BuildProps(TrainingFieldPropBuilder props)
        {
            foreach (string group in TrainingFieldDressing.PropGroups)
            {
                var root = new GameObject(group).transform;
                foreach (PropSpec spec in TrainingFieldDressing.Props)
                {
                    if (spec.Group == group)
                    {
                        props.Build(spec, root);
                    }
                }
            }
        }

        private static void BuildTrees(TrainingFieldPropBuilder props)
        {
            var root = new GameObject(TreesRoot).transform;
            TreeSpec[] trees = TrainingFieldDressing.BuildTrees();
            Mesh trunkMesh = M.GetMesh("TF_Trunk", FoliageMeshes.Trunk);
            Mesh[] broadleaves = Variants("TF_Broadleaf", 1141, FoliageMeshes.BroadleafCrown);
            Mesh[] pines = Variants("TF_Pine", 1145, FoliageMeshes.PineCrown);
            for (int i = 0; i < trees.Length; i++)
            {
                TreeSpec tree = trees[i];
                var t = new GameObject($"Tree_{i:000}").transform;
                t.SetParent(root, false);
                t.localPosition = new Vector3(tree.Position.x, 0f, tree.Position.y);
                t.localRotation = Quaternion.Euler(0f, tree.YawDegrees, 0f);

                float h = tree.Height;
                float r = tree.CanopyRadius;
                float trunk = h * (tree.IsPine ? 0.3f : 0.45f);
                GameObject trunkGo = TrainingFieldPropBuilder.Cylinder("Trunk", t, new Vector3(0f, trunk * 0.5f, 0f),
                    new Vector3(0.28f, trunk * 0.5f, 0.28f), M.Bark);
                trunkGo.GetComponent<MeshFilter>().sharedMesh = trunkMesh;

                // The crowns are detailed, but flight only ever meets the simple convex shapes they replaced.
                GameObject crown;
                if (tree.IsPine)
                {
                    crown = TrainingFieldPropBuilder.Shape("Crown", pines[i % pines.Length], t, new Vector3(0f, h * 0.22f, 0f), Quaternion.identity,
                        new Vector3(r * 2f, h * 0.78f, r * 2f), M.FoliageDark, collider: true, props.Cone);
                }
                else
                {
                    crown = TrainingFieldPropBuilder.Shape("Crown", broadleaves[i % broadleaves.Length], t, new Vector3(0f, trunk + r * 0.7f, 0f), Quaternion.identity,
                        new Vector3(r * 2.2f, r * 1.8f, r * 2.2f), M.Foliage, collider: true, props.Rock);
                }

                crown.GetComponent<MeshRenderer>().sharedMaterials = new[]
                {
                    M.Get(tree.IsPine ? M.FoliageDark : M.Foliage),
                    M.Get(tree.IsPine ? M.PineCard : M.LeafCard),
                };
            }
        }

        private static Mesh[] Variants(string name, int firstSeed, System.Func<int, Mesh> generate)
        {
            var meshes = new Mesh[TreeVariants];
            for (int i = 0; i < meshes.Length; i++)
            {
                int seed = firstSeed + i;
                meshes[i] = M.GetMesh($"{name}_{i}", () => generate(seed));
            }

            return meshes;
        }

        /// <summary>Normal maps need tangents; the generated unit meshes do not carry any.</summary>
        private static Mesh WithTangents(Mesh mesh)
        {
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void ApplyMetricUvs(GameObject root)
        {
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                // ProBuilder boxes are built at full size and already unwrap in metres.
                if (M.NeedsMetricUv(renderer.sharedMaterial) && !renderer.TryGetComponent<ProBuilderMesh>(out _))
                {
                    MetricUv.Apply(renderer.GetComponent<MeshFilter>());
                }
            }
        }

        private static void MarkStatic(Transform t)
        {
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            for (int i = 0; i < t.childCount; i++)
            {
                MarkStatic(t.GetChild(i));
            }
        }
    }
}
