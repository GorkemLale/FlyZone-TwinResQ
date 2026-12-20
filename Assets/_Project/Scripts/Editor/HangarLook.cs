using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// The Hangar's look (#73): materials, room dressing, lights, post-processing and the workshop props on the
    /// bench. Everything is primitives and URP built-ins; no imported assets.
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

        /// <summary>Wall ribs, a teal band, a rolling door, a light strip, floor seams and a safety line round the bench.</summary>
        internal static void Room()
        {
            var root = new GameObject("Dressing").transform;
            var rib = Surface("WallRib", new Color(.55f, .6f, .64f), .35f, .3f);
            var band = Surface("WallBand", new Color(.06f, .55f, .63f), .4f);
            var door = Surface("Door", new Color(.33f, .37f, .42f), .45f, .5f);
            var seam = Surface("FloorSeam", new Color(.16f, .19f, .22f), .2f);
            var paint = Surface("SafetyYellow", new Color(.95f, .72f, .1f), .35f);
            var strip = Surface("LightStrip", Color.white, .5f, 0, new Color(2.2f, 2.1f, 1.9f));

            const float wallZ = 3.89f;
            for (float x = -15.6f; x <= 15.6f; x += .8f)
                Box(root, "Rib", new Vector3(x, 2.8f, wallZ), new Vector3(.08f, 5.6f, .06f), rib);
            Box(root, "Band", new Vector3(0, 1.05f, wallZ - .04f), new Vector3(32, .32f, .02f), band);
            Box(root, "LightStrip", new Vector3(0, 3.35f, wallZ - .05f), new Vector3(30, .07f, .04f), strip);

            // Rolling door behind the bench: frame and horizontal slats.
            var doorRoot = new GameObject("RollingDoor").transform;
            doorRoot.SetParent(root, false);
            foreach (int s in new[] { -1, 1 })
                Box(doorRoot, "Post", new Vector3(s * 3.6f, 2.3f, wallZ - .08f), new Vector3(.25f, 4.6f, .14f), door);
            Box(doorRoot, "Header", new Vector3(0, 4.7f, wallZ - .08f), new Vector3(7.45f, .3f, .14f), door);
            for (float y = .15f; y < 4.5f; y += .3f)
                Box(doorRoot, "Slat", new Vector3(0, y, wallZ - .1f), new Vector3(7, .22f, .03f), door);

            for (float x = -14; x <= 14; x += 2)
                Box(root, "Seam", new Vector3(x, .001f, 0), new Vector3(.02f, .002f, 16), seam);
            for (float z = -6; z <= 2; z += 2)
                Box(root, "Seam", new Vector3(0, .001f, z), new Vector3(32, .002f, .02f), seam);

            // Safety line round the bench (table 1.3 × 0.9 m).
            const float w = 2.1f, d = 1.6f, t = .06f;
            Box(root, "SafetyLine", new Vector3(0, .002f, -d / 2), new Vector3(w, .003f, t), paint);
            Box(root, "SafetyLine", new Vector3(0, .002f, d / 2), new Vector3(w, .003f, t), paint);
            Box(root, "SafetyLine", new Vector3(-w / 2, .002f, 0), new Vector3(t, .003f, d), paint);
            Box(root, "SafetyLine", new Vector3(w / 2, .002f, 0), new Vector3(t, .003f, d), paint);
        }

        /// <summary>Warm key, cool fill and rim, a trilight ambient, a reflection probe and post-processing.</summary>
        internal static void Lighting(Camera camera)
        {
            var key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(50, -35, 0);
            key.color = new Color(1, .95f, .88f);
            key.intensity = 1.15f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = .75f;
            RenderSettings.sun = key; // stays the main light when the bench headlamp is brighter

            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Point;
            fill.transform.position = new Vector3(0, 4, -1);
            fill.color = new Color(.78f, .86f, 1);
            fill.intensity = 3;
            fill.range = 12;

            var rim = new GameObject("Rim").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.transform.rotation = Quaternion.Euler(30, 150, 0);
            rim.color = new Color(.65f, .8f, 1);
            rim.intensity = .35f;
            rim.shadows = LightShadows.None;

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.55f, .6f, .68f);
            RenderSettings.ambientEquatorColor = new Color(.38f, .41f, .45f);
            RenderSettings.ambientGroundColor = new Color(.2f, .21f, .23f);

            var probe = new GameObject("Reflections").AddComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0, 1.5f, 0);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(32, 6, 8);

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

        /// <summary>Workshop props on the bench: a cutting mat with a grid, a desk lamp with a spot light, a tray and a screwdriver.</summary>
        internal static void BenchProps(Transform bench, float tableHeight)
        {
            var mat = Surface("CuttingMat", new Color(.09f, .3f, .22f), .25f);
            var grid = Surface("CuttingMatGrid", new Color(.45f, .7f, .55f), .25f);
            var lampMetal = Surface("LampMetal", new Color(.18f, .2f, .23f), .55f, .7f);
            var lampShade = Surface("LampShade", new Color(.95f, .55f, .1f), .5f, .2f);
            var bulb = Surface("LampBulb", Color.white, .5f, 0, new Color(3, 2.6f, 2));
            var tray = Surface("Tray", new Color(.1f, .45f, .7f), .4f);
            var handle = Surface("Handle", new Color(.85f, .2f, .15f), .45f);
            var steel = Surface("Steel", new Color(.7f, .72f, .75f), .7f, .9f);

            var root = new GameObject("Props").transform;
            root.SetParent(bench, false);
            float top = tableHeight;
            Box(root, "CuttingMat", new Vector3(0, top + .001f, 0), new Vector3(.9f, .002f, .62f), mat);
            for (float x = -.4f; x <= .401f; x += .1f)
                Box(root, "GridLine", new Vector3(x, top + .0021f, 0), new Vector3(.003f, .0005f, .62f), grid);
            for (float z = -.3f; z <= .301f; z += .1f)
                Box(root, "GridLine", new Vector3(0, top + .0021f, z), new Vector3(.9f, .0005f, .003f), grid);

            // Desk lamp at the back-left corner, shining on the drone.
            var lamp = new GameObject("DeskLamp").transform;
            lamp.SetParent(root, false);
            lamp.localPosition = new Vector3(-.58f, top, .38f);
            Cyl(lamp, "Base", new Vector3(0, .01f, 0), new Vector3(.12f, .01f, .12f), lampMetal);
            Rod(lamp, "Arm", new Vector3(0, .02f, 0), new Vector3(.04f, .36f, -.03f), .016f, lampMetal);
            Rod(lamp, "Arm", new Vector3(.04f, .36f, -.03f), new Vector3(.12f, .44f, -.1f), .016f, lampMetal);
            var head = new GameObject("Head").transform;
            head.SetParent(lamp, false);
            head.localPosition = new Vector3(.13f, .43f, -.11f);
            var target = new Vector3(0, top + .2f, 0);
            head.rotation = Quaternion.LookRotation(target - (bench.position + lamp.localPosition + head.localPosition)) * Quaternion.Euler(90, 0, 0);
            Cyl(head, "Shade", new Vector3(0, .025f, 0), new Vector3(.09f, .035f, .09f), lampShade);
            Cyl(head, "Bulb", new Vector3(0, -.011f, 0), new Vector3(.06f, .005f, .06f), bulb);
            var spot = new GameObject("LampLight").AddComponent<Light>();
            spot.transform.SetParent(head, false);
            spot.transform.localPosition = new Vector3(0, -.03f, 0);
            spot.transform.localRotation = Quaternion.Euler(90, 0, 0);
            spot.type = LightType.Spot;
            spot.color = new Color(1, .9f, .76f);
            spot.intensity = 3;
            spot.range = 2.5f;
            spot.spotAngle = 75;
            spot.shadows = LightShadows.Soft;

            Box(root, "Tray", new Vector3(.55f, top + .015f, -.33f), new Vector3(.16f, .03f, .11f), tray);
            Box(root, "Screwdriver", new Vector3(.5f, top + .01f, .36f), new Vector3(.11f, .02f, .02f), handle);
            Rod(root, "Shaft", new Vector3(.555f, top + .01f, .36f), new Vector3(.635f, top + .01f, .36f), .005f, steel);
        }

        static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material) =>
            Primitive(PrimitiveType.Cube, parent, name, position, size, material);

        static void Cyl(Transform parent, string name, Vector3 position, Vector3 scale, Material material) =>
            Primitive(PrimitiveType.Cylinder, parent, name, position, scale, material);

        static Transform Rod(Transform parent, string name, Vector3 from, Vector3 to, float diameter, Material material)
        {
            var t = Primitive(PrimitiveType.Cylinder, parent, name, (from + to) / 2, new Vector3(diameter, (to - from).magnitude / 2, diameter), material);
            t.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
            return t;
        }

        static Transform Primitive(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale, Material material)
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
