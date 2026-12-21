using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlyZone.Core;
using FlyZone.Hangar.Parts;
using UnityEditor;
using UnityEngine;

namespace FlyZone.EditorTools
{
    // Code-built, coloured part models for the shelves and the bench (#65). Each model is built in millimetres,
    // bottom-centred, front facing -Z (towards the stand camera), then scaled to a readable display size.
    // Envelope parts (the measured outer shape) sit directly under the model; wires, mounts and other
    // extras sit under "Accessories" so tests can check the envelope against the catalog dimensions.
    internal static partial class HangarPartModels
    {
        internal const string Folder = "Assets/_Project/Art/Materials/Hangar/Parts";
        internal const string AccessoriesName = "Accessories";
        /// The screws and nuts that hold a part, drawn where its ScrewHoles are: not there while the learner still has to put them in.
        internal const string FastenersName = "Fasteners";
        /// <summary>Where the flight controller sits on the reference frame, along its length (mm; the bench's front is -Z).</summary>
        internal const float ControllerZ = -10;
        internal const string CameraBracketName = "CameraBracket";
        /// Model key for a 4-in-1 ESC board in the stack (the bench shows it instead of four arm ESCs).
        internal const string EscStackModel = "escStack";

        /// Builds the model at the parent's scale: millimetres when the parent is
        /// scaled by 0.001 (the assembly bench builds the drone at real size this way).
        /// A clockwise propeller is the mirror image of a counter-clockwise one (seen from above).
        internal static Transform BuildRaw(Transform parent, PartDefinitionData part, bool clockwise = false)
        {
            var root = new GameObject("Model").transform;
            root.SetParent(parent, false);
            ModelFor(part, clockwise)(new Kit(root), part.dimensionsMm);
            return root;
        }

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
                if (t.name == AccessoriesName || t.name == DroneBuildView.DamperName) return true;
            return false;
        }

        /// <summary>True for a frame drawn as an FPV frame (flat plates, no landing gear) rather than the ZD550.</summary>
        internal static bool IsFpvFrame(string id) => id != null && SourceOneSpec.FrameIds.Contains(id);

        /// True when every catalog part of the slot has a model of its own at real size (no scaled stand-in).
        internal static bool HasOwnModels(string slot) => slot == "flightController" || slot == "propeller" || slot == "battery" || slot == "powerBoard";

        static Action<Kit, Dimensions> ModelFor(PartDefinitionData part, bool clockwise) => part.slot switch
        {
            "frame" when IsFpvFrame(part.id) => FpvFrame,
            "propeller" => (kit, d) => Propeller(kit, part, clockwise),
            "flightController" => (kit, d) => FlightController(kit, part),
            "frame" => (kit, d) => Frame(kit, part.id),
            "motor" => (kit, d) => Motor(kit, part),
            "esc" => (kit, d) => Esc(kit, part),
            EscStackModel => EscStack,
            "battery" => (kit, d) => Battery(kit, part),
            "camera" => (kit, d) => FpvCamera(kit, part),
            "receiver" => (kit, d) => Receiver(kit, part.id),
            "powerBoard" => (kit, d) => PowerBoard(kit, part),
            "companionComputer" => (kit, d) => CompanionComputer(kit, part),
            "gnss" => (kit, d) => Gnss(kit, part),
            "gimbalCamera" => GimbalCamera,
            "lidar" => Lidar,
            _ => (kit, d) => kit.Box("Body", new Vector3(0, 20, 0), new Vector3(60, 40, 60), M.PlasticGrey),
        };

        static float Dim(Measurement m, float fallback) => m.known ? (float)m.value : fallback;

        // ---- models (millimetres) ----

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
                    MotorSlots(SlotFrom, SourceOneSpec.MotorSlotTo).Append(PartMeshes.Circle(6, 12)).ToArray()), M.CarbonWeave, dir * reach, turn);
                MotorSeat(k, dir * reach, turn, SlotFrom, SourceOneSpec.MotorSlotTo);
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
            float camHeight = camTop - SourceOneSpec.DeckTop, camZ = SourceOneSpec.CameraPlateFrontZ + SourceOneSpec.CameraPlateLength / 2;
            const float slotLow = SourceOneSpec.CameraSlotLow, slotHigh = SourceOneSpec.CameraSlotHigh;
            foreach (int x in new[] { -1, 1 })
            {
                // Stood on edge: the plate's thickness runs along X, its slot takes cameras of different heights.
                k.Solid("CameraPlate", "Source One camera plate", () => PartMeshes.Plate(PartMeshes.RoundedRect(camHeight, SourceOneSpec.CameraPlateLength, 5), SourceOneSpec.CameraPlate, .2f,
                        PartMeshes.Move(PartMeshes.RoundedRect(slotHigh - slotLow + 2.2f, 2.2f, 1.09f, 5), new Vector2((slotLow + slotHigh - camHeight) / 2, SourceOneSpec.CameraScrewZ - camZ))), M.CarbonWeave,
                    new Vector3(x * (SourceOneSpec.CameraWidth + SourceOneSpec.CameraPlate) / 2 + SourceOneSpec.CameraPlate / 2,
                        SourceOneSpec.DeckTop + camHeight / 2, camZ),
                    Quaternion.Euler(0, 0, 90));
                k.Hole(CameraHole, new Vector3(x * (SourceOneSpec.CameraWidth / 2 + SourceOneSpec.CameraPlate), SourceOneSpec.DeckTop + slotLow, SourceOneSpec.CameraScrewZ),
                    Quaternion.LookRotation(Vector3.up, Vector3.right * x), slot: slotHigh - slotLow);
            }
            var acc = k.Group(AccessoriesName);
            ArmLights(k, acc, reach, SourceOneSpec.ArmTop, 2 * pad - 3, 2 * pad + 5, 2.5f);
            k.Solid("BatteryPad", "Battery pad", () => PartMeshes.Box(new Vector3(30, 1, 90), 3, .2f), M.Foam, new Vector3(0, SourceOneSpec.TopPlateTop(0), 0), slope, acc);
            k.Solid("FrontMarker", "Front marker", () => PartMeshes.Box(new Vector3(20, .4f, 4), 1, .1f), M.Orange,
                new Vector3(0, SourceOneSpec.TopPlateTop(-61), -61), slope, acc);
            foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
                k.Solid("Screw", "Screw 5", () => Screw(5), M.AnodBlack,
                    new Vector3(x * SourceOneSpec.StandoffX, SourceOneSpec.TopPlateTop(z * SourceOneSpec.StandoffZ), z * SourceOneSpec.StandoffZ), slope, acc);
        }

        // ---- building blocks ----

        sealed class Kit
        {
            readonly Transform root;
            public Kit(Transform root) => this.root = root;
            public Transform Root => root;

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

            /// Marks a hole of the model that a screw or a nut goes to (ScrewHole): +Y is the way it comes from.
            public void Hole(string name, Vector3 at, Quaternion turn, Transform parent = null, float slot = 0)
            {
                var hole = new GameObject(name).transform;
                hole.SetParent(parent ? parent : root, false);
                hole.SetLocalPositionAndRotation(at, turn);
                hole.gameObject.AddComponent<ScrewHole>().Configure(slot);
            }

            /// A generated mesh, shared by everything that asks for the same key (see PartMeshes.Get).
            public GameObject Solid(string name, string key, Func<PartMeshBuilder> generate, Material material,
                Vector3 centre = default, Quaternion? rotation = null, Transform parent = null)
            {
                var obj = new GameObject(name);
                obj.transform.SetParent(parent ? parent : root, false);
                obj.transform.localPosition = centre;
                obj.transform.localRotation = rotation ?? Quaternion.identity;
                obj.AddComponent<MeshFilter>().sharedMesh = PartMeshes.Get(key, generate);
                obj.AddComponent<MeshRenderer>().sharedMaterial = material;
                return obj;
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
            // Polyimide (Kapton) insulating tape: amber, glossy.
            public static Material Kapton => Get("HP_Kapton", new Color(.86f, .5f, .1f), 0, .85f);
            public static Material Glass => Get("HP_Glass", new Color(.02f, .03f, .05f), .2f, .95f);
            public static Material Foam => Get("HP_Foam", new Color(.08f, .08f, .08f), 0, .05f);
            public static Material DamperSilicone => Get("HP_DamperSilicone", new Color(.93f, .52f, .1f), 0, .35f);
            public static Material TapeFoam => Get("HP_TapeFoam", new Color(.78f, .79f, .8f), 0, .08f);
            public static Material TapeLiner => Get("HP_TapeLiner", new Color(.82f, .12f, .1f), 0, .7f);
            public static Material Cardboard => Get("HP_Cardboard", new Color(.68f, .5f, .32f), 0, .1f);
            public static Material Orange => Get("HP_Orange", new Color(.96f, .45f, .05f), 0, .5f);
            public static Material LedGreen => Get("HP_LedGreen", new Color(.1f, 1, .35f), 0, .8f, true);
            public static Material NylonBlue => Get("HP_NylonBlue", new Color(.05f, .42f, .78f), 0, .45f);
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
            public static Material LightFront => Get("HP_LightFront", DroneLook.Choices(LookPart.Lights)[0].Color, 0, .6f, true);
            public static Material LightRear => Get("HP_LightRear", DroneLook.RearLight, 0, .6f, true);
            public static Material LedRed => Get("HP_LedRed", new Color(1, .1f, .08f), 0, .8f, true);
            public static Material BellGunmetal => Get("HP_BellGunmetal", new Color(.21f, .22f, .24f), .72f, .68f);
            public static Material BellCharcoal => Get("HP_BellCharcoal", new Color(.14f, .155f, .18f), .62f, .48f);
            public static Material BellVeloxGreen => Get("HP_BellVeloxGreen", new Color(.24f, .64f, .36f), .75f, .72f);
            public static Material AnodBlue => Get("HP_AnodizedBlue", new Color(.08f, .38f, .76f), .78f, .68f);
            public static Material AnodGold => Get("HP_AnodizedGold", new Color(.78f, .62f, .24f), .85f, .72f);
            public static Material SteelDark => Get("HP_SteelDark", new Color(.22f, .23f, .25f), .82f, .55f);
            public static Material WireBraid => Get("HP_WireBraid", new Color(.11f, .115f, .125f), .08f, .22f);
            public static Material WireNavy => Get("HP_WireNavy", new Color(.08f, .13f, .22f), 0, .42f);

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

            /// The shine around a light: see-through, its shape in the mesh's vertex colours (LightGlow).
            public static Material LightGlow
            {
                get
                {
                    const string path = Folder + "/HP_LightGlow.mat";
                    var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (material) return material;
                    EnsureFolder(Folder);
                    material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                    DroneModelAssets.MakeTransparent(material);
                    AssetDatabase.CreateAsset(material, path);
                    return material;
                }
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
