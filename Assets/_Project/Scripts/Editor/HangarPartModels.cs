using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Hangar.Parts;
using UnityEditor;
using UnityEngine;

namespace FlyZone.EditorTools
{
    // Code-built, coloured part models for the hangar turntables (#65). Each model is built in millimetres,
    // bottom-centred, front facing -Z (towards the stand camera), then scaled to a readable display size.
    // Envelope parts (the measured outer shape) sit directly under the model; wires, mounts and other
    // extras sit under "Accessories" so tests can check the envelope against the catalog dimensions.
    internal static partial class HangarPartModels
    {
        internal const string Folder = "Assets/_Project/Art/Materials/Hangar/Parts";
        internal const string AccessoriesName = "Accessories";
        internal const string CameraBracketName = "CameraBracket";
        /// Model key for a 4-in-1 ESC board in the stack (the bench shows it instead of four arm ESCs).
        internal const string EscStackModel = "escStack";

        // Largest extent of the part itself (wires and mounts excluded) in metres; the whole model,
        // accessories included, is then limited to MaxExtent. The plate is 1.05 m across.
        static float DisplaySize(string slot) => slot switch
        {
            "frame" => .8f,
            "propeller" => .95f,
            "camera" or "receiver" => .35f,
            _ => .5f,
        };

        const float MaxExtent = .95f;

        /// Builds the model for a part under the turntable and returns its world bounds.
        internal static Bounds Build(Transform turntable, PartDefinitionData part, float plateTop)
        {
            var root = new GameObject("Model").transform;
            root.SetParent(turntable, false);
            root.localScale = Vector3.one * .001f;
            var kit = new Kit(root);
            ModelFor(part, false)(kit, part.dimensionsMm);

            float scale = turntable.lossyScale.x;
            root.localScale *= DisplaySize(part.slot) / (Extent(WorldBounds(root, envelopeOnly: true)) / scale);
            float whole = Extent(WorldBounds(root)) / scale;
            if (whole > MaxExtent) root.localScale *= MaxExtent / whole;
            var bounds = WorldBounds(root);
            var top = turntable.TransformPoint(Vector3.up * plateTop);
            root.position += new Vector3(top.x - bounds.center.x, top.y - bounds.min.y, top.z - bounds.center.z);
            return WorldBounds(root);
        }

        /// Builds the model at the parent's scale with no display scaling: millimetres when the parent is
        /// scaled by 0.001 (the assembly bench builds the drone at real size this way).
        /// A clockwise propeller is the mirror image of a counter-clockwise one (seen from above).
        internal static Transform BuildRaw(Transform parent, PartDefinitionData part, bool clockwise = false)
        {
            var root = new GameObject("Model").transform;
            root.SetParent(parent, false);
            ModelFor(part, clockwise)(new Kit(root), part.dimensionsMm);
            return root;
        }

        static float Extent(Bounds b) => Mathf.Max(b.size.x, b.size.y, b.size.z);

        internal static Bounds WorldBounds(Transform root, bool envelopeOnly = false)
        {
            var renderers = root.GetComponentsInChildren<Renderer>()
                .Where(r => !envelopeOnly || !IsAccessory(r.transform, root)).ToArray();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        static bool IsAccessory(Transform t, Transform root)
        {
            for (; t && t != root; t = t.parent)
                if (t.name == AccessoriesName) return true;
            return false;
        }

        /// <summary>True for a frame drawn as an FPV frame (flat plates, no landing gear) rather than the ZD550.</summary>
        internal static bool IsFpvFrame(string id) => id != null && SourceOneSpec.FrameIds.Contains(id);

        /// True when every catalog part of the slot has a model of its own at real size (no scaled stand-in).
        internal static bool HasOwnModels(string slot) => slot == "flightController" || slot == "propeller";

        static Action<Kit, Dimensions> ModelFor(PartDefinitionData part, bool clockwise) => part.slot switch
        {
            "frame" when IsFpvFrame(part.id) => FpvFrame,
            "propeller" => (kit, d) => Propeller(kit, part, clockwise),
            "flightController" => (kit, d) => FlightController(kit, part),
            "frame" => Frame,
            "motor" => (kit, d) => Motor(kit, part),
            "esc" => (kit, d) => Esc(kit, part),
            EscStackModel => EscStack,
            "battery" => (kit, d) => Battery(kit, part),
            "camera" => (kit, d) => FpvCamera(kit, part),
            "receiver" => (kit, d) => Receiver(kit, part.id),
            "companionComputer" => (kit, d) => CompanionComputer(kit, part),
            "gnss" => (kit, d) => Gnss(kit, part),
            "gimbalCamera" => GimbalCamera,
            "lidar" => Lidar,
            _ => (kit, d) => kit.Box("Body", new Vector3(0, 20, 0), new Vector3(60, 40, 60), M.PlasticGrey),
        };

        static float Dim(Measurement m, float fallback) => m.known ? (float)m.value : fallback;

        // ---- models (millimetres) ----

        // ZD550 (catalog source): "Landing gear height: 260mm", a 16 mm carbon tube and a 330 mm crossbar. The
        // bottom plate sits on the gear, so the arms (the frame centre) are 279 mm above the skids.
        internal const float GearHeight = 260, FramePlateGap = 18, FrameCentre = GearHeight + FramePlateGap + 1;
        const float GearTube = 16, SkidLength = 330;

        // TBS Source One V5 (SourceOneSpec): true-X arms on the table, the bottom plate on them, a top plate on
        // front 30 mm and rear 22 mm standoffs (so it slopes up to the front) and camera plates at the front.
        static void FpvFrame(Kit k, Dimensions d)
        {
            const float reach = SourceOneSpec.Reach, thick = SourceOneSpec.ArmThickness, pad = SourceOneSpec.MotorPadDiameter / 2;
            const float half = SourceOneSpec.ArmWidth / 2;
            float neck = reach - Mathf.Sqrt(pad * pad - half * half);
            for (int i = 0; i < 4; i++)
            {
                var dir = SourceOneSpec.ArmDirection(i);
                var turn = Quaternion.LookRotation(dir);
                // The inner end is a right-angled point, so the four arms close the middle without overlapping.
                k.Solid("Arm", "Source One arm", () => PartMeshes.Plate(new[]
                    { new Vector2(half, half), new Vector2(half, neck), new Vector2(-half, neck), new Vector2(-half, half), Vector2.zero }, thick,
                    0, PartMeshes.Move(PartMeshes.RoundedRect(5, 30, 2.4f), new Vector2(0, 66))), M.CarbonWeave, rotation: turn);
                k.Solid("MotorMount", "Source One motor pad", () => PartMeshes.Plate(PartMeshes.Circle(pad * 2, 32), thick, 0,
                    PartMeshes.Circle(6, 12)), M.CarbonWeave, dir * reach, turn);
            }
            float stackZ = HangarBenchBuilder.FpvStackZ;
            k.Solid("BottomPlate", "Source One bottom plate", () => PartMeshes.Plate(PartMeshes.RoundedRect(SourceOneSpec.PlateWidth, SourceOneSpec.PlateLength, 8),
                SourceOneSpec.BottomPlate, .2f, Corners(15.25f, 15.25f).Select(p => PartMeshes.Circle(3.2f, 12, p + new Vector2(0, stackZ)))
                    .Append(PartMeshes.Move(PartMeshes.RoundedRect(16, 12, 3), new Vector2(0, 44))).Append(PartMeshes.Move(PartMeshes.RoundedRect(14, 10, 3), new Vector2(0, -38))).ToArray()),
                M.CarbonWeave, Vector3.up * SourceOneSpec.ArmTop);
            foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
            {
                float height = z < 0 ? SourceOneSpec.FrontStandoff : SourceOneSpec.RearStandoff;
                k.Solid("Standoff", $"Standoff {height}", () => PartMeshes.Plate(PartMeshes.Circle(SourceOneSpec.StandoffDiameter, 16), height, .4f), M.AnodRed,
                    new Vector3(x * SourceOneSpec.StandoffX, SourceOneSpec.DeckTop, z * SourceOneSpec.StandoffZ));
            }
            var slope = Quaternion.Euler(SourceOneSpec.TopPlateSlope, 0, 0);
            float topMid = (SourceOneSpec.TopPlateFrontUnderside + SourceOneSpec.TopPlateRearUnderside) / 2;
            k.Solid("TopPlate", "Source One top plate", () => PartMeshes.Plate(PartMeshes.RoundedRect(SourceOneSpec.TopPlateWidth, SourceOneSpec.TopPlateLength, 6),
                SourceOneSpec.TopPlate, .2f, new[] { -36, 0, 36 }.Select(z => PartMeshes.Move(PartMeshes.RoundedRect(18, 5, 2), new Vector2(0, z))).ToArray()),
                M.CarbonWeave, Vector3.up * topMid, slope);
            float camTop = SourceOneSpec.TopPlateTop(SourceOneSpec.CameraPlateFrontZ + SourceOneSpec.CameraPlateLength) - SourceOneSpec.TopPlate;
            float camHeight = camTop - SourceOneSpec.DeckTop;
            foreach (int x in new[] { -1, 1 })
                // Stood on edge: the plate's thickness runs along X, its slot lets the camera tilt.
                k.Solid("CameraPlate", "Source One camera plate", () => PartMeshes.Plate(PartMeshes.RoundedRect(camHeight, SourceOneSpec.CameraPlateLength, 5), SourceOneSpec.CameraPlate, .2f,
                        PartMeshes.Move(PartMeshes.RoundedRect(3, 12, 1.4f), new Vector2(4, 2))), M.CarbonWeave,
                    new Vector3(x * (SourceOneSpec.CameraWidth + SourceOneSpec.CameraPlate) / 2 + SourceOneSpec.CameraPlate / 2,
                        SourceOneSpec.DeckTop + camHeight / 2, SourceOneSpec.CameraPlateFrontZ + SourceOneSpec.CameraPlateLength / 2),
                    Quaternion.Euler(0, 0, 90));
            var acc = k.Group(AccessoriesName);
            k.Solid("BatteryPad", "Battery pad", () => PartMeshes.Box(new Vector3(30, 1, 90), 3, .2f), M.Foam, new Vector3(0, SourceOneSpec.TopPlateTop(0), 0), slope, acc);
            k.Solid("FrontMarker", "Front marker", () => PartMeshes.Box(new Vector3(20, .4f, 4), 1, .1f), M.Orange,
                new Vector3(0, SourceOneSpec.TopPlateTop(-61), -61), slope, acc);
            foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
                k.Solid("Screw", "Screw 5", () => Screw(5), M.AnodBlack,
                    new Vector3(x * SourceOneSpec.StandoffX, SourceOneSpec.TopPlateTop(z * SourceOneSpec.StandoffZ), z * SourceOneSpec.StandoffZ), slope, acc);
        }

        static void Frame(Kit k, Dimensions d)
        {
            // Plate size, arm diameter and the skids' spacing are approximations: TODO(human) check against the
            // real frame (the source gives a 150 × 150 mm centre board).
            const float centre = FrameCentre, reach = 275, plateGap = FramePlateGap;
            k.Box("TopPlate", new Vector3(0, centre + plateGap, 0), new Vector3(170, 2, 190), M.Carbon);
            k.Box("BottomPlate", new Vector3(0, centre - plateGap, 0), new Vector3(170, 2, 190), M.Carbon);
            for (int i = 0; i < 4; i++)
            {
                float a = (45 + 90 * i) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var y = Vector3.up * centre;
                k.Rod("Arm", y + dir * 70, y + dir * (reach - 20), 16, M.Carbon);
                k.Box("Hinge", y + dir * 78, new Vector3(28, 30, 34), M.AnodRed, Quaternion.LookRotation(dir));
                k.Cyl("MotorMount", y + dir * reach + Vector3.up * 9, 46, 4, M.Carbon);
                k.Box("Clamp", y + dir * (reach - 22), new Vector3(24, 22, 14), M.AnodBlack, Quaternion.LookRotation(dir));
            }
            foreach (int side in new[] { -1, 1 })
            {
                var x = Vector3.right * side;
                // Each leg runs from the bottom plate down to the top of its skid.
                foreach (int z in new[] { -1, 1 })
                    k.Rod("Leg", x * 55 + Vector3.up * (centre - plateGap) + Vector3.forward * z * 55,
                        x * 105 + Vector3.up * GearTube + Vector3.forward * z * 55, GearTube, M.Carbon);
                var skid = x * 105 + Vector3.up * (GearTube / 2);
                k.Rod("Skid", skid - Vector3.forward * (SkidLength / 2), skid + Vector3.forward * (SkidLength / 2), GearTube, M.Carbon);
                foreach (int end in new[] { -1, 1 })
                    k.Cyl("SkidFoam", skid + Vector3.forward * end * (SkidLength / 2 - 10), GearTube + 4, 18, M.Foam, Quaternion.Euler(90, 0, 0));
            }
            var acc = k.Group(AccessoriesName);
            k.Box("FrontMarker", new Vector3(0, centre + plateGap + 2, -80), new Vector3(40, 1, 10), M.Orange, parent: acc);
        }

        // ---- building blocks ----

        sealed class Kit
        {
            readonly Transform root;
            public Kit(Transform root) => this.root = root;

            public Transform Group(string name, Quaternion? rotation = null, Transform parent = null)
            {
                var group = new GameObject(name).transform;
                group.SetParent(parent ? parent : root, false);
                group.localRotation = rotation ?? Quaternion.identity;
                return group;
            }

            public void Box(string name, Vector3 centre, Vector3 size, Material material,
                Quaternion? rotation = null, Transform parent = null) =>
                Make(PrimitiveType.Cube, name, centre, size, rotation, material, parent);

            public void Cyl(string name, Vector3 centre, float diameter, float height, Material material,
                Quaternion? rotation = null, Transform parent = null) =>
                Make(PrimitiveType.Cylinder, name, centre, new Vector3(diameter, height / 2, diameter), rotation, material, parent);

            public void Ball(string name, Vector3 centre, Vector3 size, Material material, Transform parent = null) =>
                Make(PrimitiveType.Sphere, name, centre, size, null, material, parent);

            public void Rod(string name, Vector3 from, Vector3 to, float diameter, Material material, Transform parent = null) =>
                Make(PrimitiveType.Cylinder, name, (from + to) / 2,
                    new Vector3(diameter, Vector3.Distance(from, to) / 2, diameter),
                    Quaternion.FromToRotation(Vector3.up, to - from), material, parent);

            /// A generated mesh, shared by everything that asks for the same key (see PartMeshes.Get).
            public void Solid(string name, string key, Func<PartMeshBuilder> generate, Material material,
                Vector3 centre = default, Quaternion? rotation = null, Transform parent = null)
            {
                var obj = new GameObject(name);
                obj.transform.SetParent(parent ? parent : root, false);
                obj.transform.localPosition = centre;
                obj.transform.localRotation = rotation ?? Quaternion.identity;
                obj.AddComponent<MeshFilter>().sharedMesh = PartMeshes.Get(key, generate);
                obj.AddComponent<MeshRenderer>().sharedMaterial = material;
            }

            void Make(PrimitiveType type, string name, Vector3 centre, Vector3 scale, Quaternion? rotation,
                Material material, Transform parent)
            {
                var obj = GameObject.CreatePrimitive(type);
                UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
                obj.name = name;
                obj.transform.SetParent(parent ? parent : root, false);
                obj.transform.localPosition = centre;
                obj.transform.localRotation = rotation ?? Quaternion.identity;
                obj.transform.localScale = scale;
                obj.GetComponent<Renderer>().sharedMaterial = material;
            }
        }

        // Materials, created only if missing so hand tuning survives a rebuild.
        static class M
        {
            public static Material Carbon => Get("HP_Carbon", new Color(.07f, .07f, .08f), .3f, .75f);
            public static Material AnodBlack => Get("HP_AnodizedBlack", new Color(.11f, .11f, .12f), .7f, .55f);
            public static Material AnodRed => Get("HP_AnodizedRed", new Color(.72f, .07f, .06f), .7f, .6f);
            public static Material Aluminium => Get("HP_Aluminium", new Color(.76f, .77f, .79f), .9f, .7f);
            public static Material Copper => Get("HP_Copper", new Color(.76f, .43f, .2f), .9f, .6f);
            public static Material Gold => Get("HP_Gold", new Color(.86f, .66f, .26f), .9f, .7f);
            public static Material Shadow => Get("HP_Shadow", new Color(.02f, .02f, .02f), 0, .2f);
            public static Material WireBlack => Get("HP_WireBlack", new Color(.04f, .04f, .04f), 0, .45f);
            public static Material WireRed => Get("HP_WireRed", new Color(.75f, .05f, .05f), 0, .45f);
            public static Material PcbGreen => Get("HP_PcbGreen", new Color(.05f, .33f, .15f), 0, .65f);
            public static Material PcbBlack => Get("HP_PcbBlack", new Color(.06f, .06f, .07f), 0, .6f);
            public static Material Wrap => Get("HP_BatteryWrap", new Color(.17f, .19f, .23f), 0, .5f);
            public static Material LabelBlue => Get("HP_LabelBlue", new Color(.07f, .32f, .74f), 0, .55f);
            public static Material Strap => Get("HP_Strap", new Color(.62f, .06f, .06f), 0, .15f);
            public static Material Xt90 => Get("HP_Xt90Yellow", new Color(.95f, .78f, .08f), 0, .5f);
            public static Material ShrinkBlack => Get("HP_ShrinkBlack", new Color(.08f, .08f, .09f), 0, .55f);
            public static Material ShrinkBlue => Get("HP_ShrinkBlue", new Color(.16f, .38f, .78f), 0, .6f);
            public static Material PlasticDark => Get("HP_PlasticDark", new Color(.15f, .16f, .18f), 0, .35f);
            public static Material PlasticGraphite => Get("HP_PlasticGraphite", new Color(.24f, .25f, .27f), .1f, .4f);
            public static Material PlasticGrey => Get("HP_PlasticGrey", new Color(.46f, .48f, .5f), 0, .35f);
            public static Material PlasticWhite => Get("HP_PlasticWhite", new Color(.92f, .92f, .9f), 0, .4f);
            public static Material Glass => Get("HP_Glass", new Color(.02f, .03f, .05f), .2f, .95f);
            public static Material Foam => Get("HP_Foam", new Color(.08f, .08f, .08f), 0, .05f);
            public static Material Orange => Get("HP_Orange", new Color(.96f, .45f, .05f), 0, .5f);
            public static Material LedGreen => Get("HP_LedGreen", new Color(.1f, 1, .35f), 0, .8f, true);
            public static Material BellBlack => Get("HP_BellBlack", new Color(.1f, .102f, .11f), .55f, .62f);
            public static Material Steel => Get("HP_Steel", new Color(.42f, .43f, .45f), .8f, .5f);
            public static Material WireWhite => Get("HP_WireWhite", new Color(.85f, .85f, .83f), 0, .45f);
            public static Material WireYellow => Get("HP_WireYellow", new Color(.9f, .72f, .1f), 0, .45f);
            public static Material LensGlass => Get("HP_LensGlass", new Color(.14f, .13f, .42f), .25f, .97f);
            public static Material LedBlue => Get("HP_LedBlue", new Color(.15f, .4f, 1), 0, .8f, true);
            public static Material Connector => Get("HP_Connector", new Color(.87f, .81f, .64f), 0, .4f);
            public static Material Chip => Get("HP_Chip", new Color(.055f, .055f, .06f), 0, .45f);
            public static Material Ceramic => Get("HP_Ceramic", new Color(.55f, .42f, .28f), 0, .4f);
            public static Material PropDark => Get("HP_PropDark", new Color(.13f, .135f, .145f), 0, .45f);
            public static Material PropPale => Get("HP_PropPale", new Color(.5f, .53f, .57f), 0, .6f);
            public static Material LedRed => Get("HP_LedRed", new Color(1, .1f, .08f), 0, .8f, true);

            /// Woven carbon plate, for generated meshes (their texture coordinates are in millimetres).
            public static Material CarbonWeave => Textured("HP_CarbonWeave", new Color(.13f, .132f, .14f), .15f, .62f,
                () => PartCanvas.Texture("CarbonWeave", () => PartCanvas.Weave(false), repeat: true),
                () => PartCanvas.Texture("CarbonWeave_Normal", () => PartCanvas.Weave(true), repeat: true, normal: true));

            /// A case or board whose top face is painted in code.
            public static Material Printed(string name, Func<PartCanvas> paint) =>
                Textured("HP_Print_" + name, Color.white, 0, .42f, () => PartCanvas.Texture(name, paint));

            static Material Textured(string name, Color tint, float metallic, float smoothness, Func<Texture2D> albedo, Func<Texture2D> normal = null)
            {
                var material = Get(name, tint, metallic, smoothness);
                var map = albedo(); // asked for every time, so that a full build repaints it
                var bump = normal?.Invoke();
                if (material.GetTexture("_BaseMap") != map) material.SetTexture("_BaseMap", map);
                if (bump != null && material.GetTexture("_BumpMap") != bump)
                {
                    material.SetTexture("_BumpMap", bump);
                    material.SetFloat("_BumpScale", .45f);
                    material.EnableKeyword("_NORMALMAP");
                }
                return material;
            }

            static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

            static Material Get(string name, Color color, float metallic, float smoothness, bool emissive = false)
            {
                if (Cache.TryGetValue(name, out var cached) && cached) return cached;
                string path = $"{Folder}/{name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material)
                {
                    if (File.Exists(path)) throw new IOException($"Unexpected asset at {path}");
                    EnsureFolder(Folder);
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
                    material.SetFloat("_Metallic", metallic);
                    material.SetFloat("_Smoothness", smoothness);
                    if (emissive)
                    {
                        material.EnableKeyword("_EMISSION");
                        material.SetColor("_EmissionColor", color * 2);
                        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    }
                    AssetDatabase.CreateAsset(material, path);
                }
                return Cache[name] = material;
            }

            static void EnsureFolder(string path)
            {
                if (AssetDatabase.IsValidFolder(path)) return;
                int slash = path.LastIndexOf('/');
                EnsureFolder(path.Substring(0, slash));
                AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
            }
        }
    }
}
