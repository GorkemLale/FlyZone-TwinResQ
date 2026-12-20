using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// The Hangar's look (#73): materials, lights and post-processing. The room itself is
    /// <see cref="GarageBuilder"/>. Everything is primitives and URP built-ins; no imported assets.
    /// </summary>
    internal static class HangarLook
    {
        internal const string Materials = "Assets/_Project/Art/Materials/Hangar";
        internal const string VolumePath = "Assets/_Project/Settings/HangarVolume.asset";

        /// <summary>Creates or updates a URP Lit material, so a rebuild applies changed looks too.</summary>
        internal static Material Surface(string name, Color color, float smoothness = .3f, float metallic = 0,
            Color? emission = null)
        {
            string path = $"{Materials}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                if (File.Exists(path)) throw new IOException($"Unexpected asset at {path}");
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>As <see cref="Surface"/>, with a pattern painted in code that repeats every <paramref name="tileM"/> metres.</summary>
        internal static Material Patterned(string name, Color tint, float smoothness, float tileM, int size, System.Func<int, SurfaceMap> paint,
            float depth = 0, float metallic = 0)
        {
            var material = Surface(name, tint, smoothness, metallic);
            SurfaceMap map = null;
            SurfaceMap Map() => map ??= paint(size);
            material.SetTexture("_BaseMap", PartCanvas.Texture("Garage_" + name, () => PartCanvas.Of(size, Map().Albedo), repeat: true));
            material.mainTextureScale = Vector2.one / tileM;
            if (depth > 0)
            {
                material.SetTexture("_BumpMap", PartCanvas.Texture("Garage_" + name + "_Normal", () => PartCanvas.Of(size, Map().Normals(depth)), repeat: true, normal: true));
                material.EnableKeyword("_NORMALMAP");
            }
            return material;
        }

        /// <summary>A flat picture on its own material (signs, labels, posters).</summary>
        internal static Material Picture(string name, System.Func<PartCanvas> paint, float smoothness = .35f)
        {
            var material = Surface(name, Color.white, smoothness);
            material.SetTexture("_BaseMap", PartCanvas.Texture("Garage_" + name, paint));
            return material;
        }

        /// <summary>Warm key, cool fill and rim, a trilight ambient, a reflection probe and post-processing.</summary>
        internal static void Lighting(Camera camera)
        {
            // From above the learner's left shoulder, low enough to reach into the shelves.
            var key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(40, 24, 0);
            key.color = new Color(.93f, .97f, 1);
            key.intensity = .86f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = .58f;
            RenderSettings.sun = key; // stays the main light when the bench headlamp is brighter

            var rim = new GameObject("Rim").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.transform.rotation = Quaternion.Euler(30, 150, 0);
            rim.color = new Color(.65f, .8f, 1);
            rim.intensity = .3f;
            rim.shadows = LightShadows.None;

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.5f, .52f, .56f);
            RenderSettings.ambientEquatorColor = new Color(.36f, .36f, .37f);
            RenderSettings.ambientGroundColor = new Color(.22f, .2f, .18f);

            var probe = new GameObject("Reflections").AddComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0, 1.6f, -.6f);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = GarageBuilder.RoomSize;

            var data = camera.GetComponent<UniversalAdditionalCameraData>() ?? camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();
        }

        static VolumeProfile Profile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (!profile)
            {
                if (File.Exists(VolumePath)) throw new IOException($"Unexpected asset at {VolumePath}");
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumePath);
            }
            var tone = Get<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = Get<Bloom>(profile);
            bloom.threshold.Override(.95f);
            bloom.intensity.Override(.35f);
            bloom.scatter.Override(.6f);
            var colour = Get<ColorAdjustments>(profile);
            colour.postExposure.Override(.35f);
            colour.contrast.Override(12);
            colour.saturation.Override(12);
            var vignette = Get<Vignette>(profile);
            vignette.intensity.Override(.22f);
            vignette.smoothness.Override(.45f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            return profile;
        }

        internal static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) return component;
            component = profile.Add<T>();
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        internal static Transform Box(Transform parent, string name, Vector3 position, Vector3 size, Material material) =>
            Primitive(PrimitiveType.Cube, parent, name, position, size, material);

        internal static Transform Cyl(Transform parent, string name, Vector3 position, Vector3 scale, Material material) =>
            Primitive(PrimitiveType.Cylinder, parent, name, position, scale, material);

        internal static Transform Rod(Transform parent, string name, Vector3 from, Vector3 to, float diameter, Material material)
        {
            var t = Primitive(PrimitiveType.Cylinder, parent, name, (from + to) / 2, new Vector3(diameter, (to - from).magnitude / 2, diameter), material);
            t.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
            return t;
        }

        internal static Transform Primitive(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }
    }
}
