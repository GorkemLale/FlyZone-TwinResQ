using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using FlyZone.Hangar.Bench;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Renders the bench drone up close so a person or an agent can check how every part sits (#77):
    /// for each inspection build, orthographic side/front/top views of the drone alone and two close-ups
    /// of each installed part, put together on one contact sheet, plus a text report of each mount's box.
    /// Output: Logs/BenchInspect/. The Hangar scene is opened, used and closed again without saving.
    /// Batch: Unity -batchmode -projectPath . -executeMethod FlyZone.EditorTools.BenchInspector.Run
    /// (not -nographics: it renders). BENCH_BUILDS="tag|slot=id;slot=id||tag|..." replaces the default builds.
    /// </summary>
    public static class BenchInspector
    {
        internal const string OutputFolder = "Logs/BenchInspect";
        const int Layer = 31, TileW = 480, TileH = 360, Columns = 4;

        static readonly string Core = "esc=tmotor-air-40a;flightController=holybro-pixhawk-6c;powerBoard=holybro-pm07;receiver=radiomaster-rp1-v2;camera=caddx-ratel-2";

        /// <summary>One build per frame with parts that suit it, plus the heaviest mission build.</summary>
        internal static readonly (string tag, string slots)[] DefaultBuilds =
        {
            ("zd550-mission", "frame=readytosky-zd550;motor=tmotor-mn3508-kv380;propeller=tmotor-p14x4-8-cf;battery=tattu-10000mah-6s-25c;" + Core +
                ";gnss=holybro-m10-gps-v2;companionComputer=modalai-voxl-2;gimbalCamera=siyi-zr30;lidar=unitree-l2"),
            ("x500", "frame=holybro-x500-v2;motor=tmotor-air2216-ii-kv920;propeller=apc-10x4-5-mr;battery=tattu-5200mah-4s-35c;" + Core +
                ";gnss=holybro-micro-m10-gps;gimbalCamera=siyi-a8-mini;lidar=benewake-tfmini-s"),
            ("s500", "frame=holybro-s500-v2;motor=tmotor-mn3508-kv700;propeller=apc-12x4-5-mr;battery=flywoo-explorer-4500mah-6s-liion;" + Core +
                ";gnss=holybro-m9n-gps-v2;companionComputer=raspberry-pi-5"),
            ("tarot650", "frame=tarot-iron-man-650-tl65b01;motor=tmotor-mn4014-kv400;propeller=tmotor-p16x5-4-cf;battery=tattu-10000mah-6s-25c;" + Core +
                ";gnss=holybro-m10-gps-v2;gimbalCamera=siyi-zr10;lidar=livox-mid-360"),
            ("source5", "frame=tbs-source-one-v5;motor=tmotor-velox-v2207-v3-kv1950;propeller=hqprop-ethix-s5-5x4x3;battery=tattu-rline-v3-1300mah-6s-120c;" +
                "esc=speedybee-bls-50a-4in1;flightController=speedybee-f7-v3;receiver=tbs-crossfire-nano-rx;camera=caddx-ant"),
        };

        [MenuItem("FlyZone/Inspect/Bench Close-ups")]
        public static void Inspect()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var previous = EditorSceneManager.GetActiveScene().path;
            try
            {
                var folder = Render(Builds());
                EditorUtility.RevealInFinder(folder);
            }
            finally
            {
                // Throw away the installs made for the pictures.
                EditorSceneManager.OpenScene(string.IsNullOrEmpty(previous) ? HangarSceneBuilder.ScenePath : previous);
            }
        }

        /// <summary>Batch entry point: renders, then quits.</summary>
        public static void Run()
        {
            try
            {
                Debug.Log($"[FlyZone] Bench close-ups written to {Render(Builds())}");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static IEnumerable<(string tag, string slots)> Builds()
        {
            var custom = Environment.GetEnvironmentVariable("BENCH_BUILDS");
            if (string.IsNullOrEmpty(custom)) return DefaultBuilds;
            return custom.Split(new[] { "||" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(spec => spec.Split('|')).Select(p => (p[0], p[1]));
        }

        static string Render(IEnumerable<(string tag, string slots)> builds)
        {
            EditorSceneManager.OpenScene(HangarSceneBuilder.ScenePath);
            var bench = Object.FindFirstObjectByType<AssemblyBench>();
            if (bench == null) throw new InvalidOperationException("The Hangar scene has no AssemblyBench. Run FlyZone/Build/Hangar Scene.");
            var drone = bench.transform.Find("Drone");
            foreach (var t in drone.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;

            Directory.CreateDirectory(OutputFolder);
            var cameraObject = new GameObject("InspectorCamera") { hideFlags = HideFlags.HideAndDontSave };
            var headlight = new GameObject("InspectorLight") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.cullingMask = 1 << Layer;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.62f, .66f, .71f);
                camera.fieldOfView = 30;
                camera.nearClipPlane = .002f;
                cameraObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
                headlight.type = LightType.Directional;
                headlight.intensity = .7f;
                headlight.cullingMask = 1 << Layer;

                foreach (var (tag, slots) in builds)
                {
                    foreach (var slot in bench.Build.Slots.Keys.ToArray()) bench.Remove(slot);
                    foreach (var pair in slots.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var kv = pair.Split('=');
                        if (!bench.Install(kv[0], kv[1])) Debug.LogWarning($"[FlyZone] {tag}: could not install {kv[1]} as {kv[0]}.");
                    }
                    var tiles = Shots(camera, headlight.transform, drone);
                    File.WriteAllText(Path.Combine(OutputFolder, tag + ".txt"), Report(tag, bench, drone) +
                        $"Sheet tiles, left to right, top to bottom ({Columns} a row): {string.Join(", ", tiles.Select(t => t.name))}\n");
                    File.WriteAllBytes(Path.Combine(OutputFolder, tag + ".png"), Sheet(tiles).EncodeToPNG());
                    foreach (var t in tiles) Object.DestroyImmediate(t.image);
                }
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(headlight.gameObject);
            }
            return Path.GetFullPath(OutputFolder);
        }

        // Each installed mount's box in drone millimetres, and the drone's resting state.
        static string Report(string tag, AssemblyBench bench, Transform drone)
        {
            var text = new StringBuilder($"{tag}: rests on {bench.RestingSlot ?? "its skids"}, lifted {bench.LiftMm:0.0} mm\n");
            foreach (Transform mount in drone)
            {
                if (!TryBounds(mount, out var b)) continue;
                var min = drone.InverseTransformPoint(b.min);
                var max = drone.InverseTransformPoint(b.max);
                text.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "{0,-34} x {1,7:0.0} .. {2,7:0.0}   y {3,7:0.0} .. {4,7:0.0}   z {5,7:0.0} .. {6,7:0.0}",
                    mount.name, min.x, max.x, min.y, max.y, min.z, max.z));
            }
            return text.ToString();
        }

        static List<(string name, Texture2D image)> Shots(Camera camera, Transform light, Transform drone)
        {
            var shots = new List<(string, Texture2D)>();
            TryBounds(drone, out var all);
            float height = all.extents.y * 1.25f + .01f, width = Mathf.Max(all.extents.x, all.extents.z) * 1.1f;
            float aspect = (float)TileW / TileH, ortho = Mathf.Max(height, width / aspect);
            shots.Add(("side", Shot(camera, light, all.center, Vector3.right, 3, ortho)));
            shots.Add(("front", Shot(camera, light, all.center, Vector3.back, 3, ortho)));
            shots.Add(("top", Shot(camera, light, all.center, Vector3.up + Vector3.forward * .001f, 3, width)));
            shots.Add(("three-quarter", Shot(camera, light, all.center, new Vector3(-.7f, .45f, -1), all.extents.magnitude * 3.4f)));

            var seen = new HashSet<string>();
            foreach (Transform mount in drone)
            {
                var slot = mount.name.Split('_')[1];
                if (slot == "frame" || !TryBounds(mount, out var b) || !seen.Add(slot)) continue;
                // Close enough to see the contact with what holds the part, from outside and from the side.
                float distance = Mathf.Max(b.extents.magnitude * 3.2f, .09f);
                var outward = new Vector3(b.center.x - all.center.x, 0, b.center.z - all.center.z);
                var side = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.back;
                var across = Vector3.Cross(Vector3.up, side);
                shots.Add((slot, Shot(camera, light, b.center, side + Vector3.up * .45f + across * .5f, distance)));
                shots.Add((slot + " side", Shot(camera, light, b.center, across + Vector3.up * .08f, distance)));
            }
            return shots;
        }

        static Texture2D Shot(Camera camera, Transform light, Vector3 centre, Vector3 direction, float distance, float orthographicSize = 0)
        {
            camera.orthographic = orthographicSize > 0;
            camera.orthographicSize = orthographicSize;
            camera.transform.position = centre + direction.normalized * distance;
            camera.transform.LookAt(centre);
            light.rotation = Quaternion.LookRotation(-direction.normalized + Vector3.down * .4f);
            var target = RenderTexture.GetTemporary(TileW, TileH, 24, RenderTextureFormat.ARGB32);
            target.antiAliasing = 4;
            camera.targetTexture = target;
            camera.Render();
            var active = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(TileW, TileH, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, TileW, TileH), 0, 0);
            image.Apply();
            RenderTexture.active = active;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            return image;
        }

        static Texture2D Sheet(List<(string name, Texture2D image)> tiles)
        {
            int rows = (tiles.Count + Columns - 1) / Columns;
            var sheet = new Texture2D(TileW * Columns, TileH * rows, TextureFormat.RGB24, false);
            var fill = Enumerable.Repeat(new Color32(30, 34, 40, 255), sheet.width * sheet.height).ToArray();
            sheet.SetPixels32(fill);
            for (int i = 0; i < tiles.Count; i++)
            {
                int x = i % Columns * TileW, y = (rows - 1 - i / Columns) * TileH; // first tile top-left
                sheet.SetPixels32(x, y, TileW, TileH, tiles[i].image.GetPixels32());
            }
            sheet.Apply();
            return sheet;
        }

        static bool TryBounds(Transform root, out Bounds bounds)
        {
            bounds = default;
            var renderers = root.GetComponentsInChildren<Renderer>().Where(r => r.gameObject.activeInHierarchy).ToArray();
            if (renderers.Length == 0) return false;
            bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return true;
        }
    }
}
