using System;
using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using UnityEngine;

namespace FlyZone.EditorTools
{
    // Frames with landing gear (#119), in millimetres: zero at the bottom of the skids, front at -Z. The arm directions,
    // 11 mm from the arm's centre up to the motor pad and 8 mm down to the ESC are the same on all of them, so the parts of
    // a build find their places (DroneBuildView). The 5-inch frame is in HangarPartModels.cs.
    internal static partial class HangarPartModels
    {
        /// <summary>Where a frame's plates and arms are, and how big it is.</summary>
        internal sealed class FrameSpec
        {
            public float Reach, GearHeight, Gap, Plate, Half;   // motor radius, gear up to the bottom plate, plate gap, plate thickness, half plate width
            public float Deck = 1;                              // how far parts spread on the plates, against the ZD550
            public float ArmY => GearHeight + Plate + Gap / 2;
            public float TopY => GearHeight + 2 * Plate + Gap;
            public FrameLevels Levels => new FrameLevels { arm = ArmY, top = TopY, inner = GearHeight + Plate, hang = GearHeight - RailDrop, deck = Deck };
        }

        // Payload rails under the bottom plate: the battery, gimbal and companion computer hang on them.
        const float RailDiameter = 10, RailDrop = 12, MotorPadTop = 11, TubeDiameter = 16;
        /// The two payload rails under a frame: how far each is from the middle and how far they reach to the front and rear.
        internal const float RailX = 30, RailHalfLength = 125;

        static readonly Dictionary<string, FrameSpec> FrameSpecs = new Dictionary<string, FrameSpec>
        {
            // https://xyzhobby.com/product/zd550-full-carbon-fiber-quadcopter-frame/: 150 × 150 mm centre board, 1.5 mm
            // thick, about 36 mm between the boards, 16 mm tubes, 260 mm landing gear with a 330 mm crossbar.
            ["readytosky-zd550"] = new FrameSpec { Reach = 275, GearHeight = 260, Gap = 36, Plate = 1.5f, Half = 75 },
            // https://docs.holybro.com/drone-development-kit/px4-development-kit-x500v2: 144 × 144 mm plates, 2 mm thick, 28 mm
            // gap, 215 mm landing gear, 16 mm arm tubes, 16 and 10 mm gear tubes, two Ø10 × 250 mm rails.
            ["holybro-x500-v2"] = new FrameSpec { Reach = 250, GearHeight = 215, Gap = 28, Plate = 2, Half = 72 },
            // TODO(human): Holybro publishes no drawing of the S500 V2 we could read. Only its 480 mm wheelbase is sourced
            // (catalog); everything else is drawn by eye.
            ["holybro-s500-v2"] = new FrameSpec { Reach = 240, GearHeight = 205, Gap = 30, Plate = 1.6f, Half = 74 },
            // TODO(human): only the 650 mm wheelbase and the folding carbon arms are sourced (catalog); sizes are by eye.
            ["tarot-iron-man-650-tl65b01"] = new FrameSpec { Reach = 325, GearHeight = 280, Gap = 32, Plate = 1.5f, Half = 98, Deck = 1.2f },
        };

        internal static FrameSpec SpecOf(string frameId) => FrameSpecs.TryGetValue(frameId ?? "", out var spec) ? spec : null;

        static void Frame(Kit k, string id)
        {
            var spec = SpecOf(id) ?? FrameSpecs[HangarBenchBuilder.StartFrameId];
            switch (id)
            {
                case "holybro-x500-v2": X500(k, spec); break;
                case "holybro-s500-v2": S500(k, spec); break;
                case "tarot-iron-man-650-tl65b01": IronMan(k, spec); break;
                default: Zd550(k, spec); break;
            }
            var acc = k.Group(AccessoriesName);
            Rails(k, spec, acc);
            // On a wide pad the ring lies on it; round a round cup it closes about the cup's top edge.
            var (inner, below) = id switch { "holybro-x500-v2" => (40f, 4f), "holybro-s500-v2" => (42f, 4f), _ => (48f, 0f) };
            ArmLights(k, acc, spec.Reach, spec.ArmY + MotorPadTop - below, inner, inner + 10, 4);
            k.Solid("FrontMarker", "Frame front marker", () => PartMeshes.Box(Mm(34, .6f, 6), 1.5f, .2f), M.Orange, Mm(0, spec.TopY, -spec.Half + 6), parent: acc);
        }

        // ---- shared pieces ----

        internal const string FrontLightName = "FrontLight", RearLightName = "RearLight";

        /// A glowing ring around each motor's foot (#120): the front pair in the learner's colour, the rear pair red.
        static void ArmLights(Kit k, Transform parent, float reach, float y, float inner, float outer, float height)
        {
            for (int i = 0; i < 4; i++)
            {
                var dir = ArmDirection(i);
                bool front = dir.z < 0;
                var ring = k.Solid(front ? FrontLightName : RearLightName, $"Light ring {inner}x{outer}x{height}", () => PartMeshes.Plate(PartMeshes.Circle(outer, 48), height, height * .3f, PartMeshes.Circle(inner, 48)),
                    front ? M.LightFront : M.LightRear, dir * reach + Vector3.up * y, parent: parent);
                ring.AddComponent<LightGlow>().Configure(M.LightGlow, front);
            }
        }

        /// The pieces of a frame that take the learner's colour: what its maker made in a colour, and the arm joints.
        internal static bool TakesFrameColour(Renderer r) => r.name == "Hinge" || new[] { M.Orange, M.AnodRed, M.NylonBlue, M.PlasticWhite }.Contains(r.sharedMaterial);

        // Motors have their four holes on circles of 16 to 25 mm (MotorHoles), so a motor pad has four slots that take them
        // all, diagonally to the arm. A head of 5.5 mm covers the 3.4 mm slot.
        internal const string MotorHole = "Hole_motor", CameraHole = "Hole_camera";
        const float SlotFrom = 7.5f, SlotTo = 13, SlotWidth = 3.4f;

        static Vector2 Diagonal(int i) => new Vector2(Mathf.Cos((45 + 90 * i) * Mathf.Deg2Rad), Mathf.Sin((45 + 90 * i) * Mathf.Deg2Rad));

        static Vector2[][] MotorSlots(float from = SlotFrom, float to = SlotTo) => Enumerable.Range(0, 4).Select(i =>
        {
            var d = Diagonal(i);
            return PartMeshes.Move(PartMeshes.RoundedRect(SlotWidth, to - from + SlotWidth, SlotWidth * .49f, 5), d * (from + to) / 2, Mathf.Atan2(-d.x, d.y) * Mathf.Rad2Deg);
        }).ToArray();

        /// Marks a motor pad's slots on the side the screws come from: its underside.
        static void MotorSeat(Kit k, Vector3 underside, Quaternion turn, float from = SlotFrom, float to = SlotTo)
        {
            for (int i = 0; i < 4; i++)
            {
                var outwards = turn * Mm(Diagonal(i).x, 0, Diagonal(i).y);
                k.Hole(MotorHole, underside + outwards * from, Quaternion.LookRotation(outwards, Vector3.down), slot: to - from);
            }
        }

        static Vector3 ArmDirection(int i) => Quaternion.Euler(0, 45 + 90 * i, 0) * Vector3.forward;

        /// A tube between two points, its length along the model's Y and its sides kept level.
        static void Tube(Kit k, string name, Vector3 from, Vector3 to, float diameter, Material material, Transform parent = null)
        {
            float length = Mathf.Round(Vector3.Distance(from, to) * 10) / 10;
            k.Solid(name, $"Tube {diameter}x{length}", () => PartMeshes.Plate(PartMeshes.Circle(diameter, 20), length, .4f), material, from,
                Quaternion.LookRotation(to - from) * Quaternion.Euler(90, 0, 0), parent);
        }

        static Vector2[] Octagon(float half, float chamfer)
        {
            float s = half - chamfer;
            return new[]
            {
                new Vector2(half, -s), new Vector2(half, s), new Vector2(s, half), new Vector2(-s, half),
                new Vector2(-half, s), new Vector2(-half, -s), new Vector2(-s, -half), new Vector2(s, -half),
            };
        }

        static void Plates(Kit k, string frame, FrameSpec s, Vector2[] outline, Material material, params Vector2[][] holes)
        {
            k.Solid("BottomPlate", frame + " plate", () => PartMeshes.Plate(outline, s.Plate, .2f, holes), material, Vector3.up * s.GearHeight);
            // The top plate also has the four holes a flight controller's vibration damper is screwed to (#194).
            float controller = ControllerZ * s.Deck;
            var damper = DamperScrews.Select(p => PartMeshes.Circle(3.4f, 14, new Vector2(p.x, p.y + controller))).ToArray();
            k.Solid("TopPlate", frame + " top plate", () => PartMeshes.Plate(outline, s.Plate, .2f, holes.Concat(damper).ToArray()), material, Vector3.up * (s.TopY - s.Plate));
        }

        static Vector2[] Slot(float x, float z, float width, float length, float turn = 0) =>
            PartMeshes.Move(PartMeshes.RoundedRect(width, length, Mathf.Min(width, length) * .45f, 3), new Vector2(x, z), turn);

        static void Rails(Kit k, FrameSpec s, Transform parent)
        {
            float y = s.GearHeight - RailDrop + RailDiameter / 2;
            foreach (int x in new[] { -1, 1 })
            {
                Tube(k, "Rail", Mm(x * RailX, y, -RailHalfLength), Mm(x * RailX, y, RailHalfLength), RailDiameter, M.CarbonWeave, parent);
                foreach (int z in new[] { -1, 1 })
                    k.Solid("RailClip", "Rail clip", () => PartMeshes.Box(Mm(15, 12, 8), 2, .6f), M.PlasticDark, Mm(x * RailX, s.GearHeight - 12, z * 58), parent: parent);
            }
        }

        // A skid with foam grips and red rings, resting on the ground.
        static void Skid(Kit k, float x, float diameter, float length)
        {
            float y = diameter / 2, grip = length * .34f;
            Tube(k, "Skid", Mm(x, y, -length / 2), Mm(x, y, length / 2), diameter, M.CarbonWeave);
            foreach (int end in new[] { -1, 1 })
            {
                float centre = end * (length / 2 - 10 - grip / 2);
                Tube(k, "SkidFoam", Mm(x, y, centre - grip / 2), Mm(x, y, centre + grip / 2), diameter + 5, M.Foam);
                for (int i = 0; i < 5; i++)
                {
                    float z = centre + (i - 2) * grip / 5;
                    Tube(k, "FoamRing", Mm(x, y, z - .8f), Mm(x, y, z + .8f), diameter + 5.6f, M.AnodRed);
                }
                k.Solid("SkidCap", $"Skid cap {diameter}", () => PartMeshes.Lathe(16, new Vector2(diameter * .56f, -4), new Vector2(diameter * .56f, 1), new Vector2(diameter * .4f, 2)), M.PlasticDark,
                    Mm(x, y, end * length / 2), Quaternion.Euler(end * 90, 0, 0));
            }
        }

        // Two legs on each side. TODO(human): the real ZD550 and X500 have one leg per side and a battery that lies along the
        // frame; here it lies across, between two legs, so that a gimbal and a companion computer fit before and behind it.
        static void Legs(Kit k, FrameSpec s, float diameter, float skid, float topX, float topZ, float footX, float footZ, Material joint)
        {
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    var top = Mm(x * topX, s.GearHeight, z * topZ);
                    var foot = Mm(x * footX, skid, z * footZ);
                    Tube(k, "Leg", foot, top, diameter, M.CarbonWeave);
                    k.Solid("LegMount", $"Leg mount {diameter}", () => PartMeshes.Box(Mm(diameter + 8, 10, diameter + 8), 3, .8f), joint, top + Mm(x * .6f, -10, 0));
                    k.Solid("LegTee", $"Leg tee {diameter}", () => PartMeshes.Box(Mm(diameter + 6, 18, diameter + 8), 3, .8f), joint, foot + Mm(0, -6, 0));
                }
        }

        static void PadScrews(Kit k, FrameSpec s, Transform parent, float x, float z)
        {
            for (int i = 0; i < 4; i++)
            {
                var turn = Quaternion.LookRotation(ArmDirection(i));
                foreach (var p in Corners(x, z))
                    k.Solid("PadScrew", "Screw 3.6", () => Screw(3.6f), M.Steel, ArmDirection(i) * s.Reach + turn * Mm(p.x, 0, p.y) + Vector3.up * (s.ArmY + MotorPadTop), parent: parent);
            }
        }

        // ---- Readytosky ZD550: all carbon, folding arms in cut-out black cages ----

        static void Zd550(Kit k, FrameSpec s)
        {
            Plates(k, "ZD550", s, Octagon(s.Half, 16), M.CarbonWeave, Slot(-48, 0, 5, 60), Slot(48, 0, 5, 60), Slot(0, -58, 60, 5), Slot(0, 58, 60, 5),
                Slot(-36, 0, 5, 44), Slot(36, 0, 5, 44));
            var acc = k.Group("Joints");
            PartMeshBuilder Pad() => PartMeshes.Plate(PartMeshes.RoundedRect(44, 54, 14, 5), 2, .3f, MotorSlots().Append(PartMeshes.Circle(8, 16)).ToArray());
            for (int i = 0; i < 4; i++)
            {
                var dir = ArmDirection(i);
                var turn = Quaternion.LookRotation(dir);
                var y = Vector3.up * s.ArmY;
                Tube(k, "Arm", y + dir * 74, y + dir * (s.Reach - 15), TubeDiameter, M.CarbonWeave);
                // The cage fills the gap between the plates, which are screwed to it.
                k.Solid("Hinge", $"ZD550 hinge {s.Gap}", () => Cage(32, s.Gap, 40), M.AnodBlack, y + dir * 96 - Vector3.up * (s.Gap / 2), turn);
                Tube(k, "HingePin", y + dir * 108 + turn * Mm(-19, 10, 0), y + dir * 108 + turn * Mm(19, 10, 0), 4, M.Steel, acc);
                // Motor carrier: two carbon plates with posts between them.
                k.Solid("MotorMount", "ZD550 motor pad", Pad, M.CarbonWeave,
                    dir * s.Reach + Vector3.up * (s.ArmY + MotorPadTop - 2), turn);
                k.Solid("MountUnderside", "ZD550 motor pad", Pad, M.CarbonWeave, dir * s.Reach + Vector3.up * (s.ArmY - 12), turn);
                MotorSeat(k, dir * s.Reach + Vector3.up * (s.ArmY - 12), turn);
                foreach (var p in Corners(16, 20))
                    k.Solid("MountPost", "ZD550 mount post", () => PartMeshes.Box(Mm(5, 19, 7), 1, .3f), M.AnodBlack, dir * s.Reach + turn * Mm(p.x, 0, p.y) + Vector3.up * (s.ArmY - 10), turn);
                // The arm's end is clamped between the carrier's plates.
                k.Solid("MountClamp", "ZD550 arm clamp", () => PartMeshes.Plate(PartMeshes.RoundedRect(26, 20, 3), 8, .4f, PartMeshes.Circle(TubeDiameter + .5f, 28)), M.AnodBlack,
                    dir * (s.Reach - 23) + y, turn * Quaternion.Euler(90, 0, 0));
            }
            Legs(k, s, TubeDiameter, TubeDiameter, 57, 46, 112, 52, M.AnodBlack);
            foreach (int x in new[] { -1, 1 }) Skid(k, x * 112, TubeDiameter, 330);
            PadScrews(k, s, acc, 16, 20);
            CornerScrews(k, s, acc, 62);
        }

        // An open box: two cut-out side plates joined by a floor and a roof.
        static PartMeshBuilder Cage(float width, float height, float length)
        {
            var b = new PartMeshBuilder();
            var side = PartMeshes.Plate(PartMeshes.RoundedRect(height, length, 3), 3, .4f, Slot(0, -length * .22f, height * .5f, length * .24f), Slot(0, length * .2f, height * .5f, length * .24f));
            foreach (int x in new[] { -1, 1 }) b.Append(side, Mm(x * (width / 2 - 1.5f) + 1.5f, height / 2, 0), Quaternion.Euler(0, 0, 90));
            foreach (float y in new[] { 1.5f, height - 4.5f })
                b.Append(PartMeshes.Box(Mm(width - 5, 3, length * .3f), 1, .3f), Mm(0, y, -length * .3f));
            b.Append(PartMeshes.Box(Mm(width - 5, 3, length * .2f), 1, .3f), Mm(0, 1.5f, length * .36f));
            return b;
        }

        static void CornerScrews(Kit k, FrameSpec s, Transform parent, float radius)
        {
            for (int i = 0; i < 4; i++)
                foreach (int side in new[] { -1, 1 })
                    k.Solid("PlateScrew", "Screw 5.2", () => Screw(5.2f), M.Steel, ArmDirection(i) * radius + Quaternion.LookRotation(ArmDirection(i)) * Mm(side * 12, 0, 0) + Vector3.up * s.TopY, parent: parent);
        }

        // ---- Holybro X500 V2: octagonal plates, blue nylon arm connectors and motor mounts ----

        static void X500(Kit k, FrameSpec s)
        {
            Plates(k, "X500", s, Octagon(s.Half, 30), M.CarbonWeave, Slot(-58, 0, 5, 26), Slot(58, 0, 5, 26), Slot(0, -60, 30, 5), Slot(0, 60, 30, 5));
            var acc = k.Group("Joints");
            for (int i = 0; i < 4; i++)
            {
                var dir = ArmDirection(i);
                var turn = Quaternion.LookRotation(dir);
                var y = Vector3.up * s.ArmY;
                Tube(k, "Arm", y + dir * 62, y + dir * (s.Reach - 12), TubeDiameter, M.CarbonWeave);
                k.Solid("Connector", "X500 connector", () =>
                {
                    var b = PartMeshes.Box(Mm(34, s.Gap, 22), 4, 1);
                    b.Append(PartMeshes.Plate(PartMeshes.Circle(23, 24), 26, 1), Mm(0, s.Gap / 2, 8), Quaternion.Euler(90, 0, 0));
                    return b;
                }, M.NylonBlue, dir * 72 + Vector3.up * (s.GearHeight + s.Plate), turn);
                k.Solid("MotorMount", "X500 motor cup", () => PartMeshes.Plate(PartMeshes.Circle(40, 32), 13, 1, MotorSlots().Append(PartMeshes.Circle(8, 16)).ToArray()), M.NylonBlue,
                    dir * s.Reach + Vector3.up * (s.ArmY + MotorPadTop - 13), turn);
                MotorSeat(k, dir * s.Reach + Vector3.up * (s.ArmY + MotorPadTop - 13), turn);
                k.Solid("MountSleeve", "X500 motor sleeve", () =>
                {
                    var b = PartMeshes.Plate(new[] { new Vector2(13, -26), new Vector2(16, 8), new Vector2(-16, 8), new Vector2(-13, -26) }, 20, 1.5f);
                    b.Append(PartMeshes.Plate(PartMeshes.Circle(20.5f, 24), 12, 1), Mm(0, 10, -36), Quaternion.Euler(90, 0, 0));
                    return b;
                }, M.NylonBlue, dir * (s.Reach - 22) + Vector3.up * (s.ArmY - 10), turn);
                foreach (int side in new[] { -1, 1 })
                    k.Solid("SleeveScrew", "Screw 4", () => Screw(4), M.Steel, dir * (s.Reach - 36) + turn * Mm(side * 9, 0, 0) + Vector3.up * (s.ArmY + 10), parent: acc);
            }
            Legs(k, s, TubeDiameter, 10, 57, 42, 108, 30, M.PlasticDark);
            foreach (int x in new[] { -1, 1 }) Skid(k, x * 108, 10, 250);
            CornerScrews(k, s, acc, 68);
        }

        // ---- Holybro S500 V2: moulded truss arms, two colours so the front is easy to see ----

        static void S500(Kit k, FrameSpec s)
        {
            Plates(k, "S500", s, Octagon(s.Half, 22), M.CarbonWeave, Slot(0, -40, 40, 6), Slot(0, 40, 40, 6), Slot(-56, 0, 6, 40), Slot(56, 0, 6, 40));
            var acc = k.Group("Joints");
            for (int i = 0; i < 4; i++)
            {
                var dir = ArmDirection(i);
                var turn = Quaternion.LookRotation(dir);
                bool front = dir.z < 0;
                var plastic = front ? M.PlasticWhite : M.PlasticGraphite;
                float length = s.Reach - 14;
                k.Solid("Arm", "S500 arm", () =>
                {
                    // A tapered beam seen from above, with triangular cut-outs.
                    var outline = new[] { new Vector2(19, 48), new Vector2(19, 70), new Vector2(10, length), new Vector2(-10, length), new Vector2(-19, 70), new Vector2(-19, 48) };
                    var holes = new List<Vector2[]>();
                    const int n = 6;
                    for (int j = 0; j < n; j++)
                    {
                        float from = 78 + j * (length - 96) / n, to = from + (length - 96) / n - 6;
                        float w = Mathf.Lerp(14, 6.5f, (j + .5f) / n);
                        bool flip = j % 2 == 0;
                        holes.Add(flip ? new[] { new Vector2(w, from), new Vector2(-w, to), new Vector2(-w, from) } : new[] { new Vector2(w, from), new Vector2(w, to), new Vector2(-w, from) });
                    }
                    return PartMeshes.Plate(outline, 16, .8f, holes.ToArray());
                }, plastic, Vector3.up * (s.ArmY - 8), turn);
                k.Solid("ArmRoot", "S500 arm root", () => PartMeshes.Box(Mm(40, s.Gap, 26), 4, 1), plastic, dir * 62 + Vector3.up * (s.GearHeight + s.Plate), turn);
                k.Solid("MotorMount", "S500 motor pad", () => PartMeshes.Plate(PartMeshes.Circle(42, 32), 19, 1.2f, MotorSlots().Append(PartMeshes.Circle(8, 16)).ToArray()), plastic, dir * s.Reach + Vector3.up * (s.ArmY - 8), turn);
                MotorSeat(k, dir * s.Reach + Vector3.up * (s.ArmY - 8), turn);
            }
            // Moulded legs: flat plates with cut-outs on thin carbon skids.
            foreach (int x in new[] { -1, 1 })
            {
                foreach (int z in new[] { -1, 1 })
                {
                    var top = Mm(x * 58, s.GearHeight, z * 47);
                    var foot = Mm(x * 102, 10, z * 47);
                    float length = Vector3.Distance(top, foot);
                    k.Solid("Leg", "S500 leg", () => PartMeshes.Plate(new[] { new Vector2(9, 0), new Vector2(7, length), new Vector2(-7, length), new Vector2(-9, 0) }, 9, 1,
                            Enumerable.Range(0, 4).Select(j => Slot(0, 34 + j * (length - 68) / 3, 7, 28)).ToArray()),
                        M.PlasticGraphite, foot + Mm(0, 0, 4.5f), Quaternion.LookRotation(top - foot, Vector3.back));
                    k.Solid("LegMount", "S500 leg mount", () => PartMeshes.Box(Mm(26, 6, 22), 3, .8f), M.PlasticGraphite, top - Vector3.up * 6);
                }
                Skid(k, x * 102, 10, 240);
            }
            CornerScrews(k, s, acc, 64);
        }

        // ---- Tarot Iron Man 650: big slotted plates, metal folding joints, bent landing gear ----

        static void IronMan(Kit k, FrameSpec s)
        {
            var slots = new List<Vector2[]>();
            for (int i = 0; i < 4; i++)
            {
                var at = Quarter(i, 76);
                slots.Add(Slot(at.x, at.y, 9, 62, i % 2 == 0 ? 0 : 90));
                var inner = Quarter(i, 58);
                slots.Add(Slot(inner.x, inner.y, 6, 40, i % 2 == 0 ? 0 : 90));
            }
            Plates(k, "Iron Man", s, Octagon(s.Half, 42), M.CarbonWeave, slots.ToArray());
            var acc = k.Group("Joints");
            PartMeshBuilder Pad() => PartMeshes.Plate(PartMeshes.Circle(52, 36), 2, .3f, MotorSlots().Append(PartMeshes.Circle(8, 16)).ToArray());
            for (int i = 0; i < 4; i++)
            {
                var dir = ArmDirection(i);
                var turn = Quaternion.LookRotation(dir);
                var y = Vector3.up * s.ArmY;
                Tube(k, "Arm", y + dir * 112, y + dir * (s.Reach - 13), TubeDiameter, M.CarbonWeave);
                // The joint block fills the gap between the plates: they are screwed to it.
                k.Solid("Hinge", $"Iron Man joint v3 {s.Gap}", () => IronManHinge(s.Gap), M.Aluminium, y + dir * 104 - Vector3.up * (s.Gap / 2), turn);
                k.Solid("FoldKnob", "Iron Man knob", () => PartMeshes.Lathe(20, new Vector2(5.4f, 0), new Vector2(6, .8f), new Vector2(6, 6), new Vector2(5, 7)), M.AnodRed, y + dir * 104 + turn * Mm(13, 0, 0), turn * Quaternion.Euler(0, 0, -90), acc);
                k.Solid("MotorMount", "Iron Man motor pad", Pad, M.CarbonWeave, dir * s.Reach + Vector3.up * (s.ArmY + MotorPadTop - 2), turn);
                k.Solid("MountUnderside", "Iron Man motor pad", Pad, M.CarbonWeave, dir * s.Reach + Vector3.up * (s.ArmY - 12), turn);
                MotorSeat(k, dir * s.Reach + Vector3.up * (s.ArmY - 12), turn);
                k.Solid("MountClamp", "Iron Man clamp v2", IronManClamp, M.Aluminium, dir * (s.Reach - 18) + y, turn);
                foreach (int side in new[] { -1, 1 })
                    k.Solid("MountSpacer", "Iron Man mount spacer", () => PartMeshes.Plate(PartMeshes.Circle(7, 16), 19, .4f), M.Aluminium,
                        dir * (s.Reach + 18) + turn * Mm(side * 10.5f, 0, 0) + Vector3.up * (s.ArmY - 10), turn);
            }
            foreach (int x in new[] { -1, 1 })
            {
                foreach (int z in new[] { -1, 1 })
                {
                    // Bent tubes: straight down, then out to the skids.
                    var top = Mm(x * 62, s.GearHeight, z * 52);
                    k.Solid("Leg", $"Iron Man leg {x} {z}", () => PartMeshes.Wire(12, Vector3.zero, Mm(x * 4, -40, 0), Mm(x * 14, -84, z * 4), Mm(x * 70, -s.GearHeight + 12, z * 28)), M.CarbonWeave, top);
                    k.Solid("LegMount", "Iron Man leg mount", () => PartMeshes.Lathe(24, new Vector2(8, -22), new Vector2(9, -21), new Vector2(9, -4), new Vector2(14, -3), new Vector2(14, 0)), M.Aluminium, top);
                    k.Solid("LegTee", "Iron Man leg tee", () => PartMeshes.Box(Mm(16, 17, 20), 3, .8f), M.PlasticDark, Mm(x * 132, 2, z * 80));
                }
                Skid(k, x * 132, 12, 300);
            }
            PadScrews(k, s, acc, 10.5f, 18);
            CornerScrews(k, s, acc, 90);
        }

        // Folding hinge block on the frame side (z in [-15, 7]), as tall as the gap between the plates, with a hollow stepped
        // collar (z in [7, 35], bore Ø16.5 mm) on the arm's axis, so the Ø16 mm arm tube starts cleanly inside the bore.
        static PartMeshBuilder IronManHinge(float height)
        {
            const float boreDiameter = TubeDiameter + .5f;
            var b = new PartMeshBuilder();
            b.Append(PartMeshes.Box(Mm(26, height, 22), 5, 1.4f), Mm(0, 0, -4));
            var along = Quaternion.Euler(90, 0, 0);
            b.Append(PartMeshes.Plate(PartMeshes.Circle(24, 28), 16, .5f, PartMeshes.Circle(boreDiameter, 28)), Mm(0, height / 2, 7), along);
            b.Append(PartMeshes.Plate(PartMeshes.Circle(21.6f, 28), 12, .5f, PartMeshes.Circle(boreDiameter, 28)), Mm(0, height / 2, 23), along);
            return b;
        }

        // Split two-half aluminium clamp closing around a Ø16.5 mm bore for the Ø16 mm arm tube, flush between
        // MountUnderside (y = -10) and MotorMount (y = +9), with a 0.8 mm split gap between the two halves.
        static PartMeshBuilder IronManClamp()
        {
            const float halfW = 13f, topY = 9f, bottomY = -10f, length = 8f, bevel = .2f;
            const float boreR = (TubeDiameter + .5f) / 2f, halfGap = .4f, corner = 1.5f;
            const int arcSteps = 24;
            float alpha = Mathf.Asin(halfGap / boreR);

            Vector2[] UpperHalf()
            {
                var pts = new List<Vector2>
                {
                    new Vector2(halfW, topY - corner),
                    new Vector2(halfW - corner, topY),
                    new Vector2(-halfW + corner, topY),
                    new Vector2(-halfW, topY - corner),
                    new Vector2(-halfW, halfGap),
                };
                for (int j = 0; j <= arcSteps; j++)
                {
                    float a = Mathf.Lerp(Mathf.PI - alpha, alpha, (float)j / arcSteps);
                    pts.Add(new Vector2(Mathf.Cos(a) * boreR, Mathf.Sin(a) * boreR));
                }
                pts.Add(new Vector2(halfW, halfGap));
                return pts.ToArray();
            }

            Vector2[] LowerHalf()
            {
                var pts = new List<Vector2>
                {
                    new Vector2(halfW, -halfGap),
                };
                for (int j = 0; j <= arcSteps; j++)
                {
                    float a = Mathf.Lerp(-alpha, -(Mathf.PI - alpha), (float)j / arcSteps);
                    pts.Add(new Vector2(Mathf.Cos(a) * boreR, Mathf.Sin(a) * boreR));
                }
                pts.Add(new Vector2(-halfW, -halfGap));
                pts.Add(new Vector2(-halfW, bottomY + corner));
                pts.Add(new Vector2(-halfW + corner, bottomY));
                pts.Add(new Vector2(halfW - corner, bottomY));
                pts.Add(new Vector2(halfW, bottomY + corner));
                return pts.ToArray();
            }

            var b = new PartMeshBuilder();
            var at = Mm(0, 0, length / 2);
            var orient = Quaternion.Euler(-90, 0, 0);
            b.Append(PartMeshes.Plate(UpperHalf(), length, bevel), at, orient);
            b.Append(PartMeshes.Plate(LowerHalf(), length, bevel), at, orient);
            return b;
        }
    }
}
