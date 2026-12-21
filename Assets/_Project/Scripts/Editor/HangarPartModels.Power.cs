using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Rules;
using FlyZone.Hangar.Parts;
using UnityEngine;

namespace FlyZone.EditorTools
{
    // Motors, ESCs and batteries (#117), in millimetres. Numbers printed on them come from the catalog; how a part is
    // built inside its outer size is a visual approximation.
    internal static partial class HangarPartModels
    {
        static Vector3 Mm(float x, float y, float z) => new Vector3(x, y, z);

        static string Number(double? value) => value.HasValue ? value.Value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : "-";

        // ---- motor ----

        /// <summary>
        /// Diameter and height of a motor as its name tells them: the four digits are the stator's diameter and height in
        /// millimetres (3508 = 35 × 8). The bell adds what it adds on the MN3508, whose outer size is published; a fast racing
        /// motor is flatter (by eye) because it sits on the bare arm. Visual only.
        /// </summary>
        internal static Vector2? StatorSize(Part motor)
        {
            var digits = System.Text.RegularExpressions.Regex.Match(motor?.Name ?? "", @"(?<!\d)(\d\d)(\d\d)(?!\d|KV)");
            if (motor?.Slot != "motor" || !digits.Success) return null;
            return new Vector2(int.Parse(digits.Groups[1].Value) + 6.8f, int.Parse(digits.Groups[2].Value) + (Spec(motor, "kv", 0) > 1500 ? 12 : 18.5f));
        }

        /// The circles (mm) that a motor's two pairs of mounting holes lie on.
        static Vector2 MotorHoles(string id)
        {
            // https://rcdrone.top/products/src-mn3508_kv380-mn3508-multirotor-fixed-wing-uav-motor-kv380-kv580-kv700: "4-M3, Φ25".
            if (id.Contains("mn3508")) return new Vector2(25, 25);
            // https://www.getfpv.com/t-motor-velox-v2207-v3-motor-1750kv-1950kv-2550kv.html: "Motor Bolt Pattern: 16x16mm".
            if (id.Contains("v2207")) return new Vector2(16, 16);
            // TODO(human): no maker's drawing read for the others; the usual patterns of their size.
            return id.Contains("mn4014") ? new Vector2(25, 25) : new Vector2(16, 19);
        }

        // Sector cut-outs between radial ribs. TODO(human): measure vent profiles on the actual motors.
        static Vector2[] MotorVent(float radius, float centre, float halfAngle, float inner, float outer)
        {
            Vector2 Point(float distance, int step)
            {
                float a = (centre + step * halfAngle / 3) * Mathf.Deg2Rad;
                return radius * distance * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            var steps = Enumerable.Range(-3, 7);
            return steps.Select(i => Point(outer, i)).Concat(steps.Reverse().Select(i => Point(inner, i))).ToArray();
        }

        static void Motor(Kit k, PartDefinitionData data, bool loose = true)
        {
            // T-Motor MN3508: Ø41.8 × 26.5 mm (catalog). Other motors have no published size in the catalog; see StatorSize.
            var part = CatalogPart(data.id);
            var guess = StatorSize(part) ?? new Vector2(41.8f, 26.5f);
            float dia = Dim(data.dimensionsMm.length, guess.x), h = Dim(data.dimensionsMm.height, guess.y), r = dia / 2;
            const float seat = 4, liner = .3f;
            float floor = seat + liner, shoulder = h - 3.5f;
            bool navigator = data.id.Contains("-mn");
            var circle = MotorHoles(data.id);
            var holes = Enumerable.Range(0, 4).Select(i => Diagonal(i) * (i % 2 == 0 ? circle.x : circle.y) / 2).ToArray();
            k.Solid("Base", $"Motor vented foot {dia} {circle}", () =>
            {
                // Leave the cable exit solid. The diagonal mounting bosses retain their full thread depth.
                var vents = new[] { 90, 180, 270 }.Select(a => MotorVent(r, a, 23, .55f, .85f)).ToArray();
                var bores = holes.Select(p => PartMeshes.Circle(2.8f, 12, p));
                var foot = PartMeshes.Plate(PartMeshes.Circle(dia, 48), seat, .5f, bores.Concat(vents).ToArray());
                foreach (var p in holes)
                    foot.Append(PartMeshes.Plate(PartMeshes.Circle(3.6f, 16), liner), Mm(p.x, seat, p.y));
                return foot;
            }, M.Aluminium);
            foreach (var p in holes) k.Hole("Hole", Mm(p.x, 0, p.y), Quaternion.Euler(180, 0, 0));
            k.Solid("Core", $"Motor stator hub {dia}x{h}", () => PartMeshes.Lathe(32,
                new Vector2(r * .57f, seat), new Vector2(r * .57f, shoulder)), M.Steel);
            k.Solid("Windings", $"Motor copper ridges {dia}x{h}", () =>
            {
                const int coils = 12;
                var b = new PartMeshBuilder();
                // Group turns into four rounded ridges so the visible ends read as wound copper.
                var section = PartMeshes.RoundedRect(r * .32f, r * .08f, r * .026f, 2);
                var bundle = PartMeshes.Plate(section, shoulder - floor - .4f, r * .014f);
                for (int i = 0; i < coils; i++)
                {
                    var turn = Quaternion.Euler(0, i * 360f / coils, 0);
                    for (int bandIndex = 0; bandIndex < 4; bandIndex++)
                        b.Append(bundle, turn * Mm(0, floor, r * (.61f + bandIndex * .08f)), turn);
                }
                return b;
            }, M.Copper);
            // An open-ended drum: a capped lathe would hide the coils behind both sets of vents.
            k.Solid("Bell", $"Motor hollow drum {dia}x{h}", () =>
                PartMeshes.Plate(PartMeshes.Circle(dia, 48), shoulder - seat, .25f, PartMeshes.Circle(dia * .93f, 48)),
                M.BellBlack, Mm(0, seat, 0));
            int ribs = data.id.Contains("air2216") ? 3 : 6;
            k.Solid("Spokes", $"Motor vented crown {dia} {ribs}", () =>
            {
                var vents = Enumerable.Range(0, ribs).Select(i => MotorVent(r, i * 360f / ribs, 132f / ribs, .53f, .86f)).ToArray();
                return PartMeshes.Plate(PartMeshes.Circle(dia, 48), h - shoulder - .5f, 1.1f, vents);
            }, navigator ? M.Aluminium : M.BellBlack, Mm(0, shoulder, 0));
            k.Solid("Cap", $"Motor cap {dia}x{h}", () => PartMeshes.Plate(PartMeshes.Circle(dia * .26f, 24), .9f, .3f), M.Aluminium, Mm(0, h - .9f, 0));
            var acc = k.Group(AccessoriesName);
            Screws(k, Mathf.Round(dia * .06f * 10) / 10, h - .6f, acc, Corners(dia * .125f, dia * .125f).Select(p => p * 1.25f).ToArray());
            // "3508 KV380" around the bell, on both sides.
            string label = string.Join(" ", (part?.GameName ?? "3508").Split(' ').Reverse().Take(2).Reverse());
            float band = shoulder - seat - 3, arc = 105;
            foreach (int side in new[] { 0, 1 })
                k.Solid("Label", $"Motor offset label {dia}x{h}", () => PartMeshes.Arc(r + .16f, band, arc, 14), M.Printed("Motor_" + data.id, () =>
                {
                    var c = new PartCanvas(r * arc * Mathf.Deg2Rad, band, 512, 128, new Color(.1f, .102f, .11f));
                    c.Text(label, Vector2.zero, Mathf.Min(band * .48f, r * .24f), Print, .125f, maxWidth: r * arc * Mathf.Deg2Rad * .9f);
                    return c;
                }), Mm(0, seat + 1.5f, 0), Quaternion.Euler(0, 90 + side * 180, 0), acc);
            k.Solid("Shaft", "Motor turned shaft", () => PartMeshes.Lathe(32,
                new Vector2(2, 0), new Vector2(2, 2.8f), new Vector2(1.85f, 2.9f),
                new Vector2(1.85f, 3.2f), new Vector2(2, 3.3f), new Vector2(2, 3.7f),
                new Vector2(1.7f, 4)), M.Steel, Mm(0, h, 0), parent: acc);
            if (!loose) return; // On the drone the leads follow the mounts.
            for (int i = 0; i < 3; i++)
            {
                float z = (i - 1) * 5;
                var end = Mm(r + 45, 1.5f, (i - 1) * 7);
                k.Solid("Wire", $"Motor foot lead {dia} {i}", () => PartMeshes.Wire(2.2f, Mm(r - 5, 2.2f, z * .7f), Mm(r + 4, 2.2f, z), Mm(r + 18, 1.4f, z * 1.25f), end), M.WireBlack, parent: acc);
                k.Solid("Bullet", "Bullet plug", () => Bullet(), M.Gold, end, Quaternion.Euler(0, 0, -90), acc);
            }
        }

        static Vector2 Quarter(int i, float radius) => new Vector2(Mathf.Cos(i * Mathf.PI / 2), Mathf.Sin(i * Mathf.PI / 2)) * radius;

        static PartMeshBuilder Bullet() => PartMeshes.Lathe(12, new Vector2(1.6f, -.5f), new Vector2(1.6f, 4), new Vector2(1.2f, 4.4f), new Vector2(1.2f, 5), new Vector2(1.5f, 5.6f), new Vector2(1.5f, 8), new Vector2(1, 9));

        // ---- ESCs ----

        static void Esc(Kit k, PartDefinitionData data, bool loose = true)
        {
            // T-Motor AIR 40A. TODO(human): no catalog dimensions; 52 × 26 × 9 mm is an approximation.
            var part = CatalogPart(data.id);
            var d = data.dimensionsMm;
            float l = Dim(d.length, 52), w = Dim(d.width, 26), h = Dim(d.height, 9);
            var accent = data.id.StartsWith("holybro") ? new Color(.1f, .45f, .62f) : data.id.StartsWith("hobbywing") ? new Color(.62f, .12f, .1f) : new Color(.07f, .32f, .74f);
            k.Solid("Body", $"ESC {l}x{w}x{h}", () => PartMeshes.Box(Mm(l, h, w), 2.6f, 1.6f), M.ShrinkBlack);
            var acc = k.Group(AccessoriesName);
            // Its rated current and battery range, straight from the catalog.
            k.Solid("Label", $"ESC label {l}x{w}", () => PartMeshes.Box(Mm(l * .46f, .3f, w * .7f), .8f, .1f).MapTop(l * .46f, w * .7f), M.Printed("Esc_" + data.id, () =>
            {
                var c = new PartCanvas(l * .46f, w * .7f, 256, 192, accent);
                c.Rect(new Vector2(0, -w * .25f), new Vector2(l * .46f, w * .2f), new Color(.9f, .91f, .92f));
                c.Text(Number(part?.ContinuousCurrentA) + "A", new Vector2(0, w * .08f), w * .26f, Print, .17f);
                c.Text($"{Number(part?.MinCells)}-{Number(part?.MaxCells)}S", new Vector2(0, -w * .25f), w * .13f, new Color(.08f, .08f, .09f), .16f);
                return c;
            }), Mm(l * .14f, h - .05f, 0), parent: acc);
            k.Solid("Heatsink", $"ESC heatsink {l}x{w}", () =>
            {
                var b = PartMeshes.Box(Mm(l * .26f, .7f, w * .72f), .4f, .1f);
                for (int i = 0; i < 7; i++) b.Append(PartMeshes.Box(Mm(l * .26f, 1, 1), 0, .1f), Mm(0, .6f, (i - 3) * w * .105f));
                return b;
            }, M.Aluminium, Mm(-l * .27f, h, 0), parent: acc);
            if (loose)
                for (int i = 0; i < 3; i++)
                    k.Solid("MotorWire", $"ESC motor wire {l} {i}", () => PartMeshes.Wire(2.4f, Mm(l / 2 - 1, h / 2, (i - 1) * 6), Mm(l / 2 + 14, h / 2, (i - 1) * 6.6f), Mm(l / 2 + 40, h / 2 - 2, (i - 1) * 8)), M.WireBlack, parent: acc);
            foreach (int side in new[] { -1, 1 })
                k.Solid(side > 0 ? "PowerRed" : "PowerBlack", $"ESC power {l} {side}", () => PartMeshes.Wire(3, Mm(-l / 2 + 1, h / 2, side * 4.5f), Mm(-l / 2 - 16, h / 2 - .6f, side * 6), Mm(-l / 2 - 45, h / 2 - 2, side * 8)),
                    side > 0 ? M.WireRed : M.WireBlack, parent: acc);
            k.Solid("Signal", $"ESC signal {l}", () => PartMeshes.Wire(1.2f, Mm(-l / 2 + 1, h / 2 + 1, 0), Mm(-l / 2 - 14, h / 2 + 2.4f, .6f), Mm(-l / 2 - 30, h / 2 + 1.6f, 0)), M.WireWhite, parent: acc);
            k.Solid("ServoPlug", "Servo plug", () => PartMeshes.Box(Mm(9, 2.6f, 7.6f), .3f, .2f), M.PlasticDark, Mm(-l / 2 - 34, h / 2 + .3f, 0), parent: acc);
        }

        static Vector2 MotorPad(float side, float end, int phase) => new Vector2(side * 17.4f, end * (8.2f - phase * 2.9f));

        static void EscStack(Kit k, Dimensions d)
        {
            // SpeedyBee BLS 50A 4-in-1: 30.5 mm mounting pattern (from its name). TODO(human): the board outline is not
            // in the catalog; 41 × 41 × 6 mm is an approximation around that pattern.
            float l = Dim(d.length, 41), w = Dim(d.width, 41), h = Dim(d.height, 6), under = 1.4f, top = under + 1.6f;
            const float hole = 15.25f;
            k.Solid("Chips", "4-in-1 underside", () =>
            {
                var b = new PartMeshBuilder();
                foreach (var p in Corners(9.5f, 8)) b.Append(PartMeshes.Box(Mm(9, under, 5), .3f, .2f), Mm(p.x, 0, p.y));
                return b;
            }, M.Chip);
            k.Solid("Board", "4-in-1 board", () => PartMeshes.Plate(StackBoardOutline(w, l), 1.6f, 0, Corners(hole, hole).Select(p => PartMeshes.Circle(4, 16, p)).ToArray()).MapTop(w, l),
                M.Printed("SwiftWaspQuad", () =>
                {
                    var c = new PartCanvas(w, l, 1024, 1024, new Color(.035f, .037f, .042f));
                    PaintTraces(c, new Vector2(w, l), new Color(.08f, .085f, .095f), 60, 21);
                    foreach (var p in Corners(hole, hole)) c.Ring(p, 5.4f, 1.3f, PadGold);
                    // Three motor pads per arm on the sides, battery pads at the rear.
                    foreach (int side in new[] { -1, 1 })
                        foreach (int end in new[] { -1, 1 })
                            PaintPads(c, MotorPad(side, end, 0), new Vector2(0, -end * 2.9f), 3, new Vector2(2.6f, 2.2f));
                    foreach (int side in new[] { -1, 1 })
                    {
                        c.Rect(new Vector2(side * 4, -17.6f), new Vector2(5, 4.4f), PadGold, .4f);
                        c.Text(side > 0 ? "+" : "-", new Vector2(side * 4, -13.7f), 1.8f, Print, .2f);
                    }
                    string[] motors = { "M4", "M2", "M3", "M1" };
                    for (int i = 0; i < 4; i++) c.Text(motors[i], new Vector2((i % 2 * 2 - 1) * 14, (i / 2 * 2 - 1) * -1.4f), 1.3f, Print);
                    c.Text("50A", new Vector2(-8.6f, 16), 1.8f, Print, .17f);
                    return c;
                }), Mm(0, under, 0));
            var acc = k.Group(AccessoriesName);
            k.Solid("Mosfets", "4-in-1 mosfets", () =>
            {
                var b = new PartMeshBuilder();
                foreach (int side in new[] { -1, 1 })
                    for (int i = 0; i < 6; i++) b.Append(PartMeshes.Box(Mm(5, 1, 3.2f), .2f, .12f), Mm(side * 8.6f, 0, (i - 2.5f) * 3.9f));
                return b;
            }, M.Chip, Mm(0, top, 0), parent: acc);
            k.Solid("Shunts", "4-in-1 shunts", () =>
            {
                var b = new PartMeshBuilder();
                for (int i = 0; i < 4; i++) b.Append(PartMeshes.Box(Mm(3, 1, 1.6f), .1f, .1f), Mm((i - 1.5f) * 3.6f, 0, -10.6f));
                return b;
            }, M.Steel, Mm(0, top, 0), parent: acc);
            Chip(k, acc, "4-in-1 processor", Mm(0, top, 3), new Vector2(5, 5), .9f);
            Components(k, "4-in-1", new Vector2(10, 22), top, 22, 9, acc, (new Vector2(0, 3), new Vector2(6, 6)), (new Vector2(0, -10.6f), new Vector2(16, 3)));
            k.Solid("Plug", "4-in-1 plug", () => PartMeshes.Socket(11, 4, 2.8f), M.Connector, Mm(0, top, 13), parent: acc);
            StackNuts(k, acc, h, hole);
            foreach (int side in new[] { -1, 1 })
                foreach (int end in new[] { -1, 1 })
                    for (int i = 0; i < 3; i++)
                    {
                        var p = MotorPad(side, end, i);
                        k.Solid("WireSolder", "Motor pad solder", () => PartMeshes.Lathe(12,
                            new Vector2(1.2f, 0), new Vector2(1, .7f), new Vector2(.5f, 1)), M.Steel, Mm(p.x, top, p.y), parent: acc);
                    }
            foreach (var p in Corners(hole, hole))
                k.Solid("Grommet", $"4-in-1 grommet {h}", () => PartMeshes.Plate(PartMeshes.Circle(5.4f, 20), h, .4f, PartMeshes.Circle(3.2f, 12)), M.Foam, Mm(p.x, 0, p.y), parent: acc);
            k.Solid("Capacitor", "Capacitor", () => PartMeshes.Lathe(24, new Vector2(4.6f, 0), new Vector2(5, .5f), new Vector2(5, 13), new Vector2(4.4f, 13.6f), new Vector2(4.4f, 14)),
                M.ShrinkBlue, Mm(-7, 5, -l / 2 - 8), Quaternion.Euler(0, 0, -90), acc); // lying across the rear
            foreach (int side in new[] { -1, 1 })
                k.Solid(side > 0 ? "PowerRed" : "PowerBlack", $"4-in-1 power {side}", () => PartMeshes.Wire(3, Mm(side * 4, top + 1, -l / 2 + 4), Mm(side * 4.4f, top + 1.6f, -l / 2 - 2), Mm(side * 3.4f, 11.5f, -l / 2 - 8), Mm(side * 3.2f, 8, -l / 2 - 16), Mm(XtSize.Xt60.Contact(side > 0) * -1, 5.2f, -l / 2 - 24), Mm(XtSize.Xt60.Contact(side > 0) * -1, 5.2f, -l / 2 - 29)),
                    side > 0 ? M.WireRed : M.WireBlack, parent: acc);
            // The battery plugs in here: pins inside a shroud, opening to the rear.
            XtConnector(k, XtSize.Xt60, true, Mm(0, 5.2f, -l / 2 - 28), Quaternion.LookRotation(Vector3.down, Vector3.back), acc);
        }

        // Shelf models have loose leads. On the drone both ends are known only after the parts are seated.
        internal static Transform Unwired(Transform parent, PartDefinitionData data)
        {
            var model = new Kit(parent).Group("Model");
            if (data.slot == "motor") Motor(new Kit(model), data, loose: false);
            else Esc(new Kit(model), data, loose: false);
            return model;
        }

        // One joint per phase just outside the arm, at the height of its underside. The arm mount follows the
        // frame even with a 4-in-1, when the two lengths of insulation meet there without a plug.
        internal static void WireArm(PartMount motor, PartMount esc, PartMount stack)
        {
            var turn = esc.visual.transform.localRotation;
            var outward = turn * Vector3.right;
            float side = -Mathf.Sign(outward.x * outward.z);
            var across = turn * Vector3.forward * side;
            GameObject[] Models(PartMount m) => m.variants.Select(v => v.visual).Append(m.visual).ToArray();
            var motors = Models(motor);
            var singles = Models(esc);
            var foot = motor.fpvPosition - esc.fpvPosition;
            Vector3 Lead(float x, float y, float z) => foot - outward * x + Vector3.up * y + across * z;
            for (int i = 0; i < 3; i++)
            {
                float lane = (i - 1) * 4;
                var joint = Mm(14, .25f, side * (20 + lane));
                foreach (var visual in singles)
                {
                    var model = visual.transform.Find("Model");
                    var body = model.Find("Body").GetComponent<MeshFilter>().sharedMesh.bounds;
                    var start = model.TransformPoint(Mm(body.max.x - 1, body.center.y, -side * lane * 1.4f));
                    var from = visual.transform.InverseTransformPoint(start);
                    var k = new Kit(visual.transform);
                    var acc = visual.transform.Find(AccessoriesName) ?? k.Group(AccessoriesName);
                    k.Solid("MotorWire", $"Arm lead {from} {joint}", () => PartMeshes.Wire(2.4f, from,
                        Mm(32 + lane, -7, from.z), Mm(35 + lane, -7, side * 10), Mm(29 + lane, -7, joint.z),
                        Mm(19, -7, joint.z), joint + Vector3.down * 5, joint + Vector3.down * 2.5f, joint), M.WireBlack, parent: acc);
                    var socket = k.Group("Hole", parent: acc);
                    socket.localPosition = joint;
                    socket.gameObject.AddComponent<ScrewHole>();
                    k.Solid("Bullet", "Arm bullet", () => PartMeshes.Lathe(12, new Vector2(1.4f, -6),
                        new Vector2(1.7f, -5), new Vector2(1.7f, -3), new Vector2(1.4f, -2.5f),
                        new Vector2(1.7f, -2), new Vector2(1.7f, 0)), M.Gold, parent: socket);
                }

                // Draw in the shortest layout (Source One). The flexible span lengthens with the wheelbase.
                var end = turn * joint;
                foreach (var visual in motors)
                {
                    float r = visual.transform.Find("Model/Base").GetComponent<MeshFilter>().sharedMesh.bounds.extents.x;
                    float bend = lane / 2; // stagger the turns around the edge of the short FPV arm
                    Flex(visual, motor, esc, "Wire", $"Motor arm bend {r} {outward} {i}",
                        Lead(25, 0, 0), Lead(33, 0, 0),
                        Lead(r - 3, 2.2f, lane * .75f), Lead(25, 5.5f, 2 + lane), Lead(30 - bend, 6.5f + bend, 12 + lane),
                        end + outward * (4 + bend) + Vector3.up * (8 + bend), end + outward * 2 + Vector3.up * 3, end);
                }
                if (stack == null) continue;
                // The board faces aft. Match the outermost pad to the innermost wire on the arm.
                var pad = MotorPad(-Mathf.Sign(outward.x), -Mathf.Sign(outward.z), i);
                var startPad = stack.fpvPosition - esc.fpvPosition + stack.visual.transform.localRotation * Mm(pad.x, 3, pad.y);
                Flex(stack.visual, stack, esc, "PadWire", $"Stack pad to arm {outward} {i}",
                    startPad + outward * 7, end - outward * 10,
                    startPad, startPad + Mm(Mathf.Sign(outward.x) * 6, 1, 0),
                    end - outward * 32 + Vector3.up * 9, end - outward * 10 + Vector3.up * 7, end - outward * 3.6f + Vector3.up * 4, end);
            }
        }

        // Two bones, the part and the arm's ESC mount. Both already move in DroneBuildView.Show, on the
        // bench and in flight. Only the span between the bends stretches. Path points are relative to the ESC,
        // in the drone's axes, with both mounts where the FPV layout puts them; the bind poses are taken there.
        static void Flex(GameObject visual, PartMount part, PartMount esc, string name, string key,
            Vector3 first, Vector3 last, params Vector3[] path)
        {
            var acc = visual.transform.Find(AccessoriesName)
                ?? new Kit(visual.transform).Group(AccessoriesName, Quaternion.Inverse(visual.transform.localRotation));
            var holder = new Kit(acc).Group(name);
            var bones = new[] { part.mount, esc.mount };
            var drone = part.mount.parent;
            var poses = bones.Select(b => (b, b.localPosition, b.localRotation)).ToArray();
            part.mount.SetLocalPositionAndRotation(part.fpvPosition, part.fpvRotation);
            esc.mount.SetLocalPositionAndRotation(esc.fpvPosition, esc.fpvRotation);
            // From the ESC-relative path to the wire's own space and back.
            var toWire = holder.worldToLocalMatrix * drone.localToWorldMatrix * Matrix4x4.Translate(esc.fpvPosition);
            var fromWire = toWire.inverse;
            var mesh = PartMeshes.Get($"{key} {toWire.GetColumn(0)}{toWire.GetColumn(1)}{toWire.GetColumn(3)}", () => PartMeshes.Wire(2, path.Select(p => toWire.MultiplyPoint3x4(p)).ToArray()));
            var span = last - first;
            mesh.boneWeights = mesh.vertices.Select(v =>
            {
                float t = Mathf.Clamp01(Vector3.Dot(fromWire.MultiplyPoint3x4(v) - first, span) / span.sqrMagnitude);
                return t < .5f ? new BoneWeight { boneIndex0 = 0, weight0 = 1 - t, boneIndex1 = 1, weight1 = t }
                    : new BoneWeight { boneIndex0 = 1, weight0 = t, boneIndex1 = 0, weight1 = 1 - t };
            }).ToArray();
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * holder.localToWorldMatrix).ToArray();
            foreach (var (b, at, turn) in poses) b.SetLocalPositionAndRotation(at, turn);
            var wire = holder.gameObject.AddComponent<SkinnedMeshRenderer>();
            wire.sharedMesh = mesh;
            wire.sharedMaterial = M.WireBlack;
            wire.bones = bones;
            wire.rootBone = part.mount;
            wire.quality = SkinQuality.Bone2;
            wire.localBounds = mesh.bounds;
            wire.updateWhenOffscreen = true;
        }

        // ---- battery ----

        static void Battery(Kit k, PartDefinitionData data)
        {
            // Tattu 6S 10000 mAh: 186 × 70 × 63 mm (catalog).
            var part = CatalogPart(data.id);
            var d = data.dimensionsMm;
            float l = Dim(d.length, 186), w = Dim(d.width, 70), h = Dim(d.height, 63);
            int cells = Mathf.RoundToInt((float)(part?.Cells ?? 6));
            bool liIon = part?.Chemistry == "Li-ion", racing = data.id.Contains("rline"), small = part != null && part.MassG < 600;
            var wrap = racing ? new Color(.5f, .07f, .06f) : liIon ? new Color(.09f, .3f, .22f) : small ? new Color(.09f, .2f, .42f) : new Color(.1f, .11f, .135f);
            var band = racing ? new Color(.95f, .75f, .1f) : liIon ? new Color(.75f, .85f, .3f) : new Color(.12f, .45f, .85f);
            string brand = (part?.GameBrand ?? "").ToUpperInvariant();
            string volts = liIon ? "LI-ION" : Number(cells * 3.7) + "V"; // a LiPo cell's nominal voltage

            // Wrapped flat cells: soft long edges and a label all round. Without a published size the pack is as big as its
            // mass suggests; its leads and plugs keep their real size.
            float size = d.length.known ? 1 : PartScale.Of(part, CatalogPart("tattu-10000mah-6s-25c")).x;
            var pack = k.Group("Pack");
            pack.localScale = Vector3.one * size;
            k.Solid("Body", $"Battery {l}x{w}x{h}", () => PartMeshes.Box(Mm(l, h, w), 5, 3.4f), M.Wrap, parent: pack);
            var acc = k.Group(AccessoriesName, parent: pack);
            PartCanvas Label(float high)
            {
                float wide = l * .84f;
                var c = new PartCanvas(wide, high, 1024, 384, wrap);
                // Everything readable stays between the two straps.
                c.Polygon(band, new Vector2(wide * .14f, -high / 2), new Vector2(wide * .5f, -high / 2), new Vector2(wide * .5f, high / 2), new Vector2(wide * .24f, high / 2));
                c.Text(Number(part?.CapacityMah) + "MAH", new Vector2(-wide * .1f, -high * .12f), high * .25f, Print, .17f, maxWidth: wide * .46f);
                c.Text($"{brand}  {volts}", new Vector2(-wide * .1f, high * .25f), high * .13f, Print, .16f, maxWidth: wide * .46f);
                c.Text(cells + "S", new Vector2(wide * .272f, 0), high * .28f, new Color(.06f, .06f, .07f), .19f);
                return c;
            }
            foreach (int side in new[] { -1, 1 })
                k.Solid("Label", $"Battery side label {l}x{h}", () => PartMeshes.Box(Mm(l * .84f, .5f, h * .74f), 2, .15f).MapTop(l * .84f, h * .74f), M.Printed("Battery_" + data.id, () => Label(h * .74f)),
                    Mm(0, h / 2, side * (w / 2 - .1f)), Quaternion.LookRotation(Vector3.up, Vector3.forward * side), acc);
            k.Solid("TopLabel", $"Battery top label {l}x{w}", () => PartMeshes.Box(Mm(l * .84f, .5f, w * .74f), 2, .15f).MapTop(l * .84f, w * .74f), M.Printed("Battery_" + data.id, () => Label(h * .74f)),
                Mm(0, h - .1f, 0), parent: acc);
            foreach (int s in new[] { -1, 1 })
            {
                k.Solid("Strap", $"Battery strap {w}x{h}", () =>
                {
                    const float t = 1.5f;
                    var outer = PartMeshes.RoundedRect(w + 2 * t, h + 2 * t, 4.6f);
                    return PartMeshes.Plate(outer, 16, .4f, PartMeshes.RoundedRect(w - .2f, h - .2f, 3));
                }, M.Strap, Mm(s * l * .36f - 8, h / 2, 0), Quaternion.Euler(0, 0, -90) * Quaternion.Euler(0, 90, 0), acc);
                k.Solid("Buckle", "Battery buckle", () => PartMeshes.Plate(PartMeshes.RoundedRect(19, 10, 1.5f), 1.6f, .3f, PartMeshes.RoundedRect(15, 3, .8f)), M.Steel,
                    Mm(s * l * .36f, h + 1, w * .22f), parent: acc);
            }
            acc = k.Group(AccessoriesName);
            (l, w, h) = (l * size, w * size, h * size);
            // The small packs have an XT60 (catalog). TODO(human): the shops sell the 10000 mAh pack with several plugs; XT90 is
            // a choice that fits its current.
            var xt = small ? XtSize.Xt60 : XtSize.Xt90;
            float lead = small ? 4.6f : 6.4f;
            var plug = Mm(l / 2 + (small ? 45 : 60), h * .6f, 2);
            foreach (bool plus in new[] { true, false })
            {
                int side = plus ? 1 : -1;
                string colour = plus ? "Red" : "Black";
                var end = plug - Mm(0, 0, xt.Contact(plus));
                k.Solid("Lead" + colour, $"Battery lead {l:0.#}x{h:0.#} {side}", () => PartMeshes.Wire(lead, Mm(l / 2 - 4, h * .72f, side * 8), Mm(l / 2 + 10, h * .73f, side * 8), Mm(l / 2 + (small ? 24 : 34), h * .64f, 2 + side * 6), end - Mm(8, 0, 0), end),
                    plus ? M.WireRed : M.WireBlack, parent: acc);
                k.Solid("Shrink" + colour, $"XT shrink tube {lead}", () => PartMeshes.Plate(PartMeshes.Circle(lead + .9f, 20), 9, .5f), plus ? M.WireRed : M.WireBlack,
                    end - Mm(8, 0, 0), Quaternion.Euler(0, 0, -90), acc);
            }
            XtConnector(k, xt, false, plug, Quaternion.Euler(0, 0, -90) * Quaternion.Euler(0, 90, 0), acc);
            // The balance plug has one wire more than the pack has cells. On a small pack
            // it is short and held up, clear of the propellers.
            var balance = Mm(l / 2 + (small ? 18 : 34), h * (small ? .42f : .2f), 28 * w / 70);
            k.Solid("Balance", $"Battery balance wires {l:0.#} {cells}", () =>
            {
                var b = new PartMeshBuilder();
                for (int i = 0; i <= cells; i++)
                {
                    float z = (i - cells / 2f) * 2.5f;
                    b.Append(PartMeshes.Wire(1.3f, Mm(l / 2 - 3, h * .36f, w * .22f + z * .5f), Mm(l / 2 + 12, h * .37f, w * .25f + z * .7f), balance + Mm(0, 0, z)), Vector3.zero);
                }
                return b;
            }, M.WireWhite, parent: acc);
            k.Solid("BalancePlug", $"Balance plug {cells}", () => PartMeshes.Box(Mm(9, 5.6f, cells * 2.5f + 6), .5f, .3f), M.PlasticWhite, balance + Mm(4, -2.8f, 0), parent: acc);
        }
    }
}
