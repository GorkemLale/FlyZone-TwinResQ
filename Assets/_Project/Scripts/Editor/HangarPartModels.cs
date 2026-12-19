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
    internal static class HangarPartModels
    {
        internal const string Folder = "Assets/_Project/Art/Materials/Hangar/Parts";
        internal const string AccessoriesName = "Accessories";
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
            ModelFor(part)(kit, part.dimensionsMm);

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
        internal static Transform BuildRaw(Transform parent, PartDefinitionData part)
        {
            var root = new GameObject("Model").transform;
            root.SetParent(parent, false);
            ModelFor(part)(new Kit(root), part.dimensionsMm);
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

        static Action<Kit, Dimensions> ModelFor(PartDefinitionData part) =>
            part.slot == "frame" && IsFpvFrame(part.id) ? FpvFrame : Model(part.slot);

        static Action<Kit, Dimensions> Model(string slot) => slot switch
        {
            "frame" => Frame,
            "motor" => Motor,
            "esc" => Esc,
            EscStackModel => EscStack,
            "propeller" => Propeller,
            "battery" => Battery,
            "flightController" => FlightController,
            "camera" => FpvCamera,
            "receiver" => Receiver,
            "companionComputer" => CompanionComputer,
            "gnss" => Gnss,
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
            const float reach = SourceOneSpec.Reach, thick = SourceOneSpec.ArmThickness;
            for (int i = 0; i < 4; i++)
            {
                var dir = SourceOneSpec.ArmDirection(i);
                float inner = 20, outer = reach + SourceOneSpec.ArmTipBeyondMotor;
                k.Box("Arm", dir * (inner + outer) / 2 + Vector3.up * thick / 2,
                    new Vector3(SourceOneSpec.ArmWidth, thick, outer - inner), M.Carbon, Quaternion.LookRotation(dir));
                k.Cyl("MotorMount", dir * reach + Vector3.up * thick / 2, SourceOneSpec.MotorPadDiameter, thick, M.Carbon);
            }
            k.Box("BottomPlate", Vector3.up * (SourceOneSpec.ArmTop + SourceOneSpec.BottomPlate / 2),
                new Vector3(SourceOneSpec.PlateWidth, SourceOneSpec.BottomPlate, SourceOneSpec.PlateLength), M.Carbon);
            foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
            {
                float height = z < 0 ? SourceOneSpec.FrontStandoff : SourceOneSpec.RearStandoff;
                var foot = new Vector3(x * SourceOneSpec.StandoffX, SourceOneSpec.DeckTop, z * SourceOneSpec.StandoffZ);
                k.Rod("Standoff", foot, foot + Vector3.up * height, SourceOneSpec.StandoffDiameter, M.Aluminium);
            }
            float topMid = (SourceOneSpec.TopPlateFrontUnderside + SourceOneSpec.TopPlateRearUnderside) / 2 + SourceOneSpec.TopPlate / 2;
            k.Box("TopPlate", Vector3.up * topMid, new Vector3(SourceOneSpec.TopPlateWidth, SourceOneSpec.TopPlate, SourceOneSpec.TopPlateLength),
                M.Carbon, Quaternion.Euler(SourceOneSpec.TopPlateSlope, 0, 0));
            float camTop = SourceOneSpec.TopPlateTop(SourceOneSpec.CameraPlateFrontZ + SourceOneSpec.CameraPlateLength) - SourceOneSpec.TopPlate;
            float camHeight = camTop - SourceOneSpec.DeckTop;
            foreach (int x in new[] { -1, 1 })
                k.Box("CameraPlate", new Vector3(x * (SourceOneSpec.CameraWidth + SourceOneSpec.CameraPlate) / 2,
                        SourceOneSpec.DeckTop + camHeight / 2, SourceOneSpec.CameraPlateFrontZ + SourceOneSpec.CameraPlateLength / 2),
                    new Vector3(SourceOneSpec.CameraPlate, camHeight, SourceOneSpec.CameraPlateLength), M.Carbon);
            var acc = k.Group(AccessoriesName);
            k.Box("BatteryPad", new Vector3(0, SourceOneSpec.TopPlateTop(0) + .5f, 0), new Vector3(30, 1, 90), M.Foam,
                Quaternion.Euler(SourceOneSpec.TopPlateSlope, 0, 0), acc);
            k.Box("FrontMarker", new Vector3(0, SourceOneSpec.TopPlateTop(-58) + 1, -58), new Vector3(24, 1, 8), M.Orange,
                Quaternion.Euler(SourceOneSpec.TopPlateSlope, 0, 0), acc);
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

        static void Motor(Kit k, Dimensions d)
        {
            // T-Motor MN3508: Ø41.8 × 26.5 mm (catalog). Internal split of base, windings and bell is visual.
            float dia = Dim(d.length, 41.8f), h = Dim(d.height, 26.5f);
            k.Cyl("Base", new Vector3(0, 2.5f, 0), dia, 5, M.Aluminium);
            k.Cyl("Windings", new Vector3(0, 8.5f, 0), dia * .86f, 7, M.Copper);
            k.Cyl("Bell", new Vector3(0, 12 + (h - 13.5f) / 2, 0), dia, h - 13.5f, M.AnodBlack);
            k.Cyl("Stripe", new Vector3(0, 15, 0), dia + .4f, 1.2f, M.AnodRed);
            k.Cyl("Cap", new Vector3(0, h - .75f, 0), dia * .48f, 1.5f, M.Aluminium);
            for (int i = 0; i < 8; i++)
            {
                var rot = Quaternion.Euler(0, i * 45, 0);
                k.Box("Vent", new Vector3(0, h - 7, 0) + rot * Vector3.forward * (dia / 2 - .3f), new Vector3(4, 7, 1), M.Shadow, rot);
            }
            var acc = k.Group(AccessoriesName);
            k.Cyl("Shaft", new Vector3(0, h + 2, 0), 4, 4, M.Aluminium, parent: acc);
            var wires = new[] { M.WireBlack, M.WireBlack, M.WireBlack };
            for (int i = 0; i < 3; i++)
            {
                var from = new Vector3(dia / 2 - 2, 3, (i - 1) * 5);
                var to = new Vector3(dia / 2 + 45, 1.5f, (i - 1) * 7);
                k.Rod("Wire", from, to, 2.2f, wires[i], acc);
                k.Rod("Bullet", to, to + Vector3.right * 9, 3.2f, M.Gold, acc);
            }
        }

        static void Esc(Kit k, Dimensions d)
        {
            // T-Motor AIR 40A. TODO(human): no catalog dimensions; 52 × 26 × 9 mm is an approximation.
            float l = Dim(d.length, 52), w = Dim(d.width, 26), h = Dim(d.height, 9);
            k.Box("Body", new Vector3(0, h / 2, 0), new Vector3(l, h, w), M.ShrinkBlack);
            var acc = k.Group(AccessoriesName);
            k.Box("Label", new Vector3(0, h + .2f, 0), new Vector3(l * .6f, .4f, w * .6f), M.LabelBlue, parent: acc);
            k.Box("Heatsink", new Vector3(-l * .15f, h + .9f, 0), new Vector3(l * .3f, 1.4f, w * .7f), M.Aluminium, parent: acc);
            for (int i = 0; i < 3; i++)
                k.Rod("MotorWire", new Vector3(l / 2, h / 2, (i - 1) * 6), new Vector3(l / 2 + 40, h / 2 - 2, (i - 1) * 8), 2.4f, M.WireBlack, acc);
            k.Rod("PowerRed", new Vector3(-l / 2, h / 2, 4), new Vector3(-l / 2 - 45, h / 2 - 2, 8), 3, M.WireRed, acc);
            k.Rod("PowerBlack", new Vector3(-l / 2, h / 2, -4), new Vector3(-l / 2 - 45, h / 2 - 2, -8), 3, M.WireBlack, acc);
            k.Rod("Signal", new Vector3(-l / 2, h / 2, 0), new Vector3(-l / 2 - 30, h / 2 + 2, 0), 1.2f, M.PlasticWhite, acc);
            k.Box("ServoPlug", new Vector3(-l / 2 - 33, h / 2 + 2, 0), new Vector3(6, 3, 8), M.PlasticDark, parent: acc);
        }

        static void EscStack(Kit k, Dimensions d)
        {
            // SpeedyBee BLS 50A 4-in-1: 30.5 mm mounting pattern (from its name). TODO(human): the board
            // outline is not in the catalog; 41 × 41 × 6 mm is an approximation around that pattern.
            float l = Dim(d.length, 41), w = Dim(d.width, 41), h = Dim(d.height, 6);
            k.Box("Board", new Vector3(0, 1, 0), new Vector3(l, 2, w), M.PcbBlack);
            k.Box("Chips", new Vector3(0, 3.5f, 0), new Vector3(l * .7f, 3, w * .7f), M.PlasticDark);
            var acc = k.Group(AccessoriesName);
            foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
            {
                k.Cyl("Grommet", new Vector3(x * 15.25f, h / 2, z * 15.25f), 6, h, M.PlasticDark, parent: acc);
                // Three motor pads at each corner, wires leaving diagonally towards that arm.
                var corner = new Vector3(x, 0, z).normalized;
                k.Rod("MotorWires", corner * (l * .45f) + Vector3.up * 2.5f, corner * (l * .45f + 18) + Vector3.up * 2.5f, 3, M.WireBlack, acc);
            }
            k.Cyl("Capacitor", new Vector3(0, 5, -w / 2 - 6), 10, 8, M.ShrinkBlue, Quaternion.Euler(90, 0, 0), acc); // lying on the plate
            k.Rod("PowerRed", new Vector3(3, 2.5f, -w / 2), new Vector3(3, 2.5f, -w / 2 - 25), 3, M.WireRed, acc);
            k.Rod("PowerBlack", new Vector3(-3, 2.5f, -w / 2), new Vector3(-3, 2.5f, -w / 2 - 25), 3, M.WireBlack, acc);
        }

        static void Propeller(Kit k, Dimensions d)
        {
            // T-Motor P14×4.8 carbon: 355.6 mm diameter (catalog spec). Chord and twist are approximations.
            const float radius = 355.6f / 2, hub = 14;
            k.Cyl("Hub", new Vector3(0, 4.5f, 0), hub * 2, 9, M.Carbon);
            k.Cyl("Bore", new Vector3(0, 4.6f, 0), 9, 9.2f, M.Aluminium);
            const int sections = 6;
            for (int side = 0; side < 2; side++)
            {
                var blade = k.Group("Blade", Quaternion.Euler(0, side * 180, 0));
                for (int i = 0; i < sections; i++)
                {
                    float t0 = (float)i / sections, t1 = (float)(i + 1) / sections;
                    float r = Mathf.Lerp(hub - 2, radius, (t0 + t1) / 2), len = (radius - hub + 2) / sections + .5f;
                    float chord = Mathf.Lerp(32, 13, (t0 + t1) / 2), pitch = Mathf.Lerp(24, 7, (t0 + t1) / 2);
                    k.Box("Section", new Vector3(r, 4.5f, 0), new Vector3(len, 2.6f, chord), M.Carbon,
                        Quaternion.Euler(pitch, 0, 0), blade);
                }
                if (side == 0)
                    k.Box("Logo", new Vector3(radius * .55f, 6.2f, 0), new Vector3(26, .3f, 8), M.PlasticWhite,
                        Quaternion.Euler(14, 0, 0), blade);
            }
        }

        static void Battery(Kit k, Dimensions d)
        {
            // Tattu 6S 10000 mAh: 186 × 70 × 63 mm (catalog).
            float l = Dim(d.length, 186), w = Dim(d.width, 70), h = Dim(d.height, 63);
            k.Box("Body", new Vector3(0, h / 2, 0), new Vector3(l, h, w), M.Wrap);
            var acc = k.Group(AccessoriesName);
            k.Box("Label", new Vector3(-6, h * .55f, -w / 2 - .3f), new Vector3(l * .7f, h * .55f, .6f), M.LabelBlue, parent: acc);
            k.Box("LabelBand", new Vector3(-6, h * .38f, -w / 2 - .5f), new Vector3(l * .7f, h * .1f, .6f), M.PlasticWhite, parent: acc);
            k.Box("TopLabel", new Vector3(0, h + .3f, 0), new Vector3(l * .5f, .6f, w * .55f), M.PlasticWhite, parent: acc);
            foreach (int s in new[] { -1, 1 })
                k.Box("Strap", new Vector3(s * l * .27f, h / 2, 0), new Vector3(20, h + 3, w + 3), M.Strap, parent: acc);
            k.Rod("LeadRed", new Vector3(l / 2, h * .7f, 8), new Vector3(l / 2 + 55, h * .6f, 10), 7, M.WireRed, acc);
            k.Rod("LeadBlack", new Vector3(l / 2, h * .7f, -8), new Vector3(l / 2 + 55, h * .6f, -6), 7, M.WireBlack, acc);
            k.Box("XT90", new Vector3(l / 2 + 66, h * .6f, 2), new Vector3(22, 10, 21), M.Xt90, parent: acc);
            k.Rod("Balance", new Vector3(l / 2, h * .35f, 20), new Vector3(l / 2 + 35, h * .2f, 28), 4, M.PlasticWhite, acc);
            k.Box("BalancePlug", new Vector3(l / 2 + 41, h * .2f, 28), new Vector3(10, 6, 22), M.PlasticWhite, parent: acc);
        }

        static void FlightController(Kit k, Dimensions d)
        {
            // Pixhawk 6C: 84.8 × 44 × 12.4 mm (catalog). Length runs along the flight direction.
            float l = Dim(d.length, 84.8f), w = Dim(d.width, 44), h = Dim(d.height, 12.4f);
            k.Box("Body", new Vector3(0, (h - .6f) / 2, 0), new Vector3(w, h - .6f, l), M.PlasticDark);
            k.Box("TopCover", new Vector3(0, h - .3f, 0), new Vector3(w - 3, .6f, l - 4), M.PlasticGrey);
            var acc = k.Group(AccessoriesName);
            k.Box("ArrowShaft", new Vector3(0, h + .1f, 6), new Vector3(4, .4f, 26), M.PlasticWhite, parent: acc);
            k.Box("ArrowHeadL", new Vector3(-4, h + .1f, 20), new Vector3(3.5f, .4f, 13), M.PlasticWhite, Quaternion.Euler(0, 40, 0), acc);
            k.Box("ArrowHeadR", new Vector3(4, h + .1f, 20), new Vector3(3.5f, .4f, 13), M.PlasticWhite, Quaternion.Euler(0, -40, 0), acc);
            for (int i = 0; i < 5; i++)
            {
                float x = -w / 2 + 6 + i * (w - 12) / 4;
                k.Box("PortFront", new Vector3(x, h * .45f, -l / 2 - .8f), new Vector3(6, 3.5f, 2), M.PlasticWhite, parent: acc);
                k.Box("PortBack", new Vector3(x, h * .45f, l / 2 + .8f), new Vector3(6, 3.5f, 2), M.PlasticWhite, parent: acc);
            }
            k.Box("Led", new Vector3(w / 2 - 6, h + .1f, -l / 2 + 8), new Vector3(3, .4f, 3), M.LedGreen, parent: acc);
            foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                k.Cyl("Screw", new Vector3(c.x * (w / 2 - 3), h + .1f, c.y * (l / 2 - 3)), 2.5f, .4f, M.Aluminium, parent: acc);
        }

        static void FpvCamera(Kit k, Dimensions d)
        {
            // RunCam Phoenix 2 class, 19 mm micro camera. TODO(human): no catalog dimensions; 19 × 19 × 20 mm.
            float s = Dim(d.width, 19);
            k.Box("Body", new Vector3(0, s / 2 + 2, 2), new Vector3(s, s, 16), M.PlasticDark);
            k.Cyl("Lens", new Vector3(0, s / 2 + 2, -10), 14, 9, M.AnodBlack, Quaternion.Euler(90, 0, 0));
            k.Cyl("Glass", new Vector3(0, s / 2 + 2, -14.6f), 10, .6f, M.Glass, Quaternion.Euler(90, 0, 0));
            var acc = k.Group(AccessoriesName);
            foreach (int side in new[] { -1, 1 })
            {
                k.Box("Bracket", new Vector3(side * (s / 2 + 1), s / 2, 2), new Vector3(2, s + 4, 20), M.Orange, parent: acc);
                k.Cyl("Screw", new Vector3(side * (s / 2 + 2.2f), s / 2 + 2, 2), 3, 1, M.Aluminium, Quaternion.Euler(0, 0, 90), acc);
            }
            k.Rod("Cable", new Vector3(0, s / 2, 10), new Vector3(0, 4, 40), 2.5f, M.WireBlack, acc);
            k.Box("Plug", new Vector3(0, 4, 43), new Vector3(8, 3, 5), M.PlasticWhite, parent: acc);
        }

        static void Receiver(Kit k, Dimensions d)
        {
            // RadioMaster RP1-class ExpressLRS receiver. TODO(human): no catalog dimensions; 18 × 11 × 4 mm.
            k.Box("Body", new Vector3(0, 2, 0), new Vector3(18, 4, 11), M.ShrinkBlue);
            var acc = k.Group(AccessoriesName);
            k.Box("Led", new Vector3(-5, 4.2f, -2), new Vector3(1.6f, .4f, 1.6f), M.LedGreen, parent: acc);
            k.Rod("Coax", new Vector3(9, 2, 0), new Vector3(40, 2, 0), 1.2f, M.WireBlack, acc);
            k.Rod("Dipole", new Vector3(40, 2, -16), new Vector3(40, 2, 16), 2.4f, M.PlasticWhite, acc);
            k.Rod("Leads", new Vector3(-9, 2, 0), new Vector3(-24, 2, 3), 1.6f, M.WireRed, acc);
            k.Box("Plug", new Vector3(-26, 2, 3), new Vector3(4, 3, 7), M.PlasticWhite, parent: acc);
        }

        static void CompanionComputer(Kit k, Dimensions d)
        {
            // Raspberry Pi 5 layout. TODO(human): the catalog has no dimensions; 85 × 56 mm is the common
            // board size and the port heights are approximations.
            float l = Dim(d.length, 85), w = Dim(d.width, 56);
            k.Box("Board", new Vector3(0, .8f, 0), new Vector3(l, 1.6f, w), M.PcbGreen);
            k.Box("Ethernet", new Vector3(l / 2 - 8, 8.4f, -w / 2 + 12), new Vector3(21, 13.5f, 16), M.Aluminium);
            k.Box("Usb3", new Vector3(l / 2 - 8.5f, 9.6f, -w / 2 + 29), new Vector3(17.5f, 16, 13), M.Aluminium);
            k.Box("Usb2", new Vector3(l / 2 - 8.5f, 9.6f, -w / 2 + 47), new Vector3(17.5f, 16, 13), M.Aluminium);
            var acc = k.Group(AccessoriesName);
            k.Box("Usb3Insert", new Vector3(l / 2 + .3f, 9.6f, -w / 2 + 29), new Vector3(1, 12, 9), M.LabelBlue, parent: acc);
            k.Box("Soc", new Vector3(-6, 2.3f, 4), new Vector3(15, 1.4f, 15), M.Aluminium, parent: acc);
            k.Box("Ram", new Vector3(14, 2.1f, 6), new Vector3(10, 1, 12), M.PcbBlack, parent: acc);
            k.Box("Header", new Vector3(-6, 4.1f, w / 2 - 4), new Vector3(51, 5, 5), M.PcbBlack, parent: acc);
            k.Box("Pins", new Vector3(-6, 7.1f, w / 2 - 4), new Vector3(50, 1, 3.6f), M.Gold, parent: acc);
            for (int i = 0; i < 2; i++)
                k.Box("MicroHdmi", new Vector3(-l / 2 + 26 + i * 13.5f, 3, -w / 2 + 3), new Vector3(7, 3.4f, 7.5f), M.Aluminium, parent: acc);
            k.Box("UsbC", new Vector3(-l / 2 + 11, 2.6f, -w / 2 + 3), new Vector3(9, 3.2f, 7.5f), M.Aluminium, parent: acc);
            k.Box("LedPower", new Vector3(-l / 2 + 4, 2, w / 2 - 12), new Vector3(1.6f, .8f, 1.2f), M.LedRed, parent: acc);
            k.Box("LedActivity", new Vector3(-l / 2 + 4, 2, w / 2 - 16), new Vector3(1.6f, .8f, 1.2f), M.LedGreen, parent: acc);
            foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                k.Cyl("MountHole", new Vector3(c.x * (l / 2 - 3.5f) - (c.x > 0 ? 20 : 0), 1.7f, c.y * (w / 2 - 3.5f)), 6, .2f, M.Gold, parent: acc);
        }

        static void Gnss(Kit k, Dimensions d)
        {
            // Holybro M10 GPS V2: Ø51 × 18.5 mm puck (catalog) on a folding mast (accessory, not measured).
            float dia = Dim(d.length, 51), h = Dim(d.height, 18.5f);
            const float mast = 110;
            k.Cyl("Puck", new Vector3(0, mast + h / 2, 0), dia, h - 1, M.PlasticDark);
            k.Cyl("Top", new Vector3(0, mast + h - .5f, 0), dia - 4, 1, M.PlasticGrey);
            var acc = k.Group(AccessoriesName);
            k.Box("Arrow", new Vector3(0, mast + h + .1f, 4), new Vector3(4, .4f, 18), M.PlasticWhite, parent: acc);
            k.Box("ArrowHeadL", new Vector3(-3, mast + h + .1f, 13), new Vector3(3, .4f, 9), M.PlasticWhite, Quaternion.Euler(0, 40, 0), acc);
            k.Box("ArrowHeadR", new Vector3(3, mast + h + .1f, 13), new Vector3(3, .4f, 9), M.PlasticWhite, Quaternion.Euler(0, -40, 0), acc);
            k.Box("Led", new Vector3(0, mast + h / 2, -dia / 2 - .2f), new Vector3(6, 3, .6f), M.LedGreen, parent: acc);
            k.Cyl("Holder", new Vector3(0, mast - 1.5f, 0), dia * .7f, 3, M.PlasticDark, parent: acc);
            k.Cyl("Mast", new Vector3(0, mast / 2 + 4, 0), 10, mast - 6, M.Carbon, parent: acc);
            k.Box("Hinge", new Vector3(0, 30, 0), new Vector3(16, 14, 16), M.AnodRed, parent: acc);
            k.Box("Base", new Vector3(0, 2, 0), new Vector3(40, 4, 30), M.Aluminium, parent: acc);
            k.Rod("Cable", new Vector3(0, mast - 3, 6), new Vector3(10, 4, 20), 2, M.WireBlack, acc);
        }

        static void GimbalCamera(Kit k, Dimensions d)
        {
            // SIYI A8 mini: 55 × 55 × 70 mm (catalog), mounted upside down under the airframe. Bigger gimbals
            // (ZR10, ZR30) get a bigger camera and yoke in the same envelope. Proportions are visual, not measured.
            float w = Dim(d.width, 55), h = Dim(d.height, 70);
            // Camera ball: as big as the width and height allow (a 40 mm ball on the A8 mini); the yoke arm
            // beside it and a yaw column above take the rest of the height.
            float camR = Mathf.Max(12, Mathf.Min(w * .4f, (h - 30) / 2));
            float armT = Mathf.Max(9, camR * .45f), depth = Mathf.Max(16, camR * .8f);
            camR = Mathf.Min(camR, (w - 2 - armT) / 2);
            // Ball and arm side by side, centred under the plate.
            float camX = -armT / 2, armX = camX + camR + armT / 2, camY = camR;
            float yawH = Mathf.Max(12, (h - 2 * camR) * .35f), yawD = Mathf.Max(30, camR * 1.2f);
            float topH = Mathf.Max(6, armT * .66f), armTop = h - 4 - yawH;
            k.Box("MountPlate", new Vector3(0, h - 2, 0), new Vector3(w, 4, w), M.PlasticDark);
            k.Cyl("YawMotor", new Vector3(0, h - 4 - yawH / 2, 0), yawD, yawH, M.PlasticGrey);
            k.Box("ArmTop", new Vector3(armX / 2, armTop - topH / 2, 0), new Vector3(armX + armT, topH, depth), M.PlasticGrey);
            k.Box("Arm", new Vector3(armX, (camY + armTop) / 2, 0), new Vector3(armT, armTop - camY, depth), M.PlasticGrey);
            k.Cyl("PitchMotor", new Vector3(armX - armT / 2, camY, 0), Mathf.Max(24, camR * 1.2f), armT, M.PlasticGrey, Quaternion.Euler(0, 0, 90));
            k.Ball("Camera", new Vector3(camX, camY, 0), Vector3.one * (camR * 2), M.PlasticDark);
            float lens = camR * .9f, lensL = Mathf.Max(7, camR * .35f);
            k.Cyl("Lens", new Vector3(camX, camY, -camR), lens, lensL, M.AnodBlack, Quaternion.Euler(90, 0, 0));
            var acc = k.Group(AccessoriesName);
            k.Cyl("Glass", new Vector3(camX, camY, -camR - lensL / 2 - .2f), lens * .72f, .6f, M.Glass, Quaternion.Euler(90, 0, 0), acc);
            foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                k.Ball("Damper", new Vector3(c.x * (w / 2 - 6), h + 3, c.y * (w / 2 - 6)), new Vector3(8, 7, 8), M.Foam, acc);
        }

        static void Lidar(Kit k, Dimensions d)
        {
            // Unitree 4D LiDAR L2: 75 × 75 × 65 mm (catalog). TODO(human): colours approximated from photos.
            float w = Dim(d.width, 75), h = Dim(d.height, 65);
            if (h < 40) { Rangefinder(k, d); return; }
            k.Box("Housing", new Vector3(0, 19, 0), new Vector3(w, 38, w), M.PlasticGraphite);
            k.Box("Bevel", new Vector3(0, 36.5f, 0), new Vector3(w - 6, 3, w - 6), M.PlasticGraphite);
            k.Ball("Window", new Vector3(0, 38, 0), new Vector3(w * .86f, (h - 38) * 2, w * .86f), M.Glass);
            k.Cyl("Ring", new Vector3(0, 38.6f, 0), w * .9f, 1.2f, M.Orange);
            var acc = k.Group(AccessoriesName);
            k.Box("Badge", new Vector3(0, 20, -w / 2 - .3f), new Vector3(22, 5, .6f), M.PlasticWhite, parent: acc);
            k.Cyl("Connector", new Vector3(0, 12, w / 2 + 4), 9, 8, M.Aluminium, Quaternion.Euler(90, 0, 0), acc);
            k.Rod("Cable", new Vector3(0, 12, w / 2 + 8), new Vector3(0, 4, w / 2 + 45), 5, M.WireBlack, acc);
        }

        // A single-point LiDAR rangefinder (TFmini-style): a small box with two lenses on its front (-Z).
        static void Rangefinder(Kit k, Dimensions d)
        {
            float l = Dim(d.length, 42), w = Dim(d.width, 15), h = Dim(d.height, 16);
            k.Box("Body", new Vector3(0, h / 2, 0), new Vector3(l, h, w), M.PlasticGraphite);
            foreach (int s in new[] { -1, 1 })
            {
                k.Cyl("Lens", new Vector3(s * l * .22f, h / 2, -w / 2 - .6f), h * .72f, 1.2f, M.Glass, Quaternion.Euler(90, 0, 0));
                k.Box("Tab", new Vector3(s * (l / 2 + 3), 1, 0), new Vector3(6, 2, w), M.PlasticGraphite);
            }
            var acc = k.Group(AccessoriesName);
            k.Rod("Cable", new Vector3(0, h / 2, w / 2), new Vector3(0, 3, w / 2 + 30), 4, M.WireBlack, acc);
        }

        /// Four standoffs and a carbon plate that lift a LiDAR clear of the flight controller (mm, under parent).
        internal static void Riser(Transform parent, float height)
        {
            var k = new Kit(parent);
            k.Box("RiserPlate", new Vector3(0, -1.5f, 0), new Vector3(80, 3, 80), M.Carbon);
            foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                k.Cyl("Standoff", new Vector3(c.x * 34, -height / 2, c.y * 34), 6, height - 3, M.Aluminium);
        }

        // ---- building blocks ----

        sealed class Kit
        {
            readonly Transform root;
            public Kit(Transform root) => this.root = root;

            public Transform Group(string name, Quaternion? rotation = null)
            {
                var group = new GameObject(name).transform;
                group.SetParent(root, false);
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
            public static Material LedRed => Get("HP_LedRed", new Color(1, .1f, .08f), 0, .8f, true);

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
