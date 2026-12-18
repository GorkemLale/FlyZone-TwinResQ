using FlyZone.Drone;
using FlyZone.Drone.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Builds the flyable ZD550-class drone prefab: physics, controller, input, pilot glue and a
    /// greybox visual. Rebuilding overwrites the prefab in place (same GUID, same structure).
    /// </summary>
    public static class DronePrefabBuilder
    {
        public const string DefaultPrefabPath = "Assets/_Project/Prefabs/Drone/ZD550.prefab";
        public const string BodyMaterialPath = "Assets/_Project/Art/Materials/Drone_Body.mat";
        public const string FrameMaterialPath = "Assets/_Project/Art/Materials/Drone_Frame.mat";
        public const string VisualName = "Visual";

        // Greybox visual proportions (m). Visual only: physics uses DroneConfig.
        static readonly Vector3 BodySize = new Vector3(0.22f, 0.09f, 0.3f);
        static readonly Vector3 ArmSize = new Vector3(0.03f, 0.025f, 0.78f);
        static readonly Vector3 PropSize = new Vector3(0.32f, 0.004f, 0.32f);
        static readonly Vector3 MotorSize = new Vector3(0.05f, 0.03f, 0.05f);
        static readonly Vector3 ColliderSize = new Vector3(0.6f, 0.12f, 0.6f);
        const float PropHeight = 0.04f;
        static readonly Color BodyColor = new Color(0.95f, 0.45f, 0.1f);
        static readonly Color FrameColor = new Color(0.12f, 0.12f, 0.14f);

        [MenuItem("FlyZone/Build/Drone Prefab")]
        public static void Build()
        {
            BuildAtPath(DefaultPrefabPath);
        }

        internal static GameObject BuildAtPath(string prefabPath)
        {
            var config = AssetDatabase.LoadAssetAtPath<DroneConfig>(DefaultDroneConfigBuilder.DefaultAssetPath)
                ?? DefaultDroneConfigBuilder.BuildAtPath(DefaultDroneConfigBuilder.DefaultAssetPath);
            if (AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsBuilder.DefaultAssetPath) == null)
                InputActionsBuilder.BuildAtPath(InputActionsBuilder.DefaultAssetPath);
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsBuilder.DefaultAssetPath);
            var calibration = AssetDatabase.LoadAssetAtPath<InputCalibration>(DefaultInputCalibrationBuilder.DefaultAssetPath)
                ?? DefaultInputCalibrationBuilder.BuildAtPath(DefaultInputCalibrationBuilder.DefaultAssetPath);

            var root = new GameObject("ZD550");
            try
            {
                var body = root.AddComponent<Rigidbody>();
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.mass = config.TotalMass;

                var collider = root.AddComponent<BoxCollider>();
                collider.size = ColliderSize;

                SetReference(root.AddComponent<QuadBody>(), "config", config);
                root.AddComponent<FlightController>();
                var input = root.AddComponent<FlightInput>();
                SetReference(input, "inputActions", actions);
                SetReference(input, "calibration", calibration);
                root.AddComponent<DronePilot>();
                root.AddComponent<FlightHelpOverlay>();

                BuildVisual(root.transform, config.ArmLength);

                EnsureFolder(prefabPath);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool success);
                if (!success) throw new System.InvalidOperationException($"Could not save prefab at {prefabPath}.");
                Debug.Log($"[FlyZone] Built drone prefab at {prefabPath}.");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void BuildVisual(Transform root, float armLength)
        {
            var bodyMat = GetOrCreateMaterial(BodyMaterialPath, BodyColor);
            var frameMat = GetOrCreateMaterial(FrameMaterialPath, FrameColor);
            var visual = new GameObject(VisualName).transform;
            visual.SetParent(root, false);

            Part("Body", PrimitiveType.Cube, visual, Vector3.zero, Quaternion.identity, BodySize, bodyMat);
            Part("Arm_FR_RL", PrimitiveType.Cube, visual, Vector3.zero, Quaternion.Euler(0f, 45f, 0f), ArmSize, frameMat);
            Part("Arm_FL_RR", PrimitiveType.Cube, visual, Vector3.zero, Quaternion.Euler(0f, -45f, 0f), ArmSize, frameMat);

            // Motor positions follow QuadForceModel: 0 FR, 1 RL, 2 FL, 3 RR.
            float o = armLength / Mathf.Sqrt(2f);
            var motors = new[]
            {
                ("FR", new Vector3(o, 0f, o)), ("RL", new Vector3(-o, 0f, -o)),
                ("FL", new Vector3(-o, 0f, o)), ("RR", new Vector3(o, 0f, -o)),
            };
            foreach (var (name, pos) in motors)
            {
                Part($"Motor_{name}", PrimitiveType.Cylinder, visual, pos + Vector3.up * (PropHeight - MotorSize.y), Quaternion.identity, MotorSize, frameMat);
                Part($"Prop_{name}", PrimitiveType.Cylinder, visual, pos + Vector3.up * PropHeight, Quaternion.identity, PropSize, frameMat);
            }
        }

        static void Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static Material GetOrCreateMaterial(string path, Color color)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            EnsureFolder(path);
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static void SetReference(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SceneBuilderUtility.FindRequiredProperty(so, field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureFolder(string assetPath)
        {
            EnsureFolderPath(System.IO.Path.GetDirectoryName(assetPath).Replace('\\', '/'));
        }

        static void EnsureFolderPath(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolderPath(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }
    }
}
