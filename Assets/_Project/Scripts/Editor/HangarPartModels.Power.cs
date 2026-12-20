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

        static void Motor(Kit k, PartDefinitionData data)
        {
            // T-Motor MN3508: Ø41.8 × 26.5 mm (catalog). Other motors have no published size in the catalog; see StatorSize.
            var part = CatalogPart(data.id);
            var guess = StatorSize(part) ?? new Vector2(41.8f, 26.5f);
            float dia = Dim(data.dimensionsMm.length, guess.x), h = Dim(data.dimensionsMm.height, guess.y), r = dia / 2;
            float seat = 4, split = h * .4f, shoulder = h - 1.6f;
            var circle = MotorHoles(data.id);
            var holes = Enumerable.Range(0, 4).Select(i => Diagonal(i) * (i % 2 == 0 ? circle.x : circle.y) / 2).ToArray();
            k.Solid("Base", $"Motor closed base {dia}x{h} {circle}", () =>
            {
                var foot = PartMeshes.Plate(PartMeshes.Circle(dia, 40), seat, .5f, holes.Select(p => PartMeshes.Circle(2.8f, 12, p)).ToArray());
                // Close the four threads above their full depth, under the windings.
                foot.Append(PartMeshes.Plate(PartMeshes.Circle(dia * .94f, 40), .3f), Mm(0, seat, 0));
                return foot;
            }, M.Aluminium);
            foreach (var p in holes) k.Hole("Hole", Mm(p.x, 0, p.y), Quaternion.Euler(180, 0, 0));
            k.Solid("Core", $"Motor core {dia}x{h}", () => PartMeshes.Lathe(32, new Vector2(dia * .3f, seat), new Vector2(dia * .3f, split + 1)), M.Steel);
            const int coils = 12;
            k.Solid("Windings", $"Motor winding bands {dia}x{h}", () =>
            {
                var b = new PartMeshBuilder();
                for (int i = 0; i < coils; i++)
                {
                    var turn = Quaternion.Euler(0, i * 360f / coils, 0);
                    // Four visible bands suggest bundled turns, not a specified wire count.
                    const int bands = 4;
                    float pitch = (split - seat - .3f) / bands;
                    var bundle = PartMeshes.Box(Mm(dia * .16f, pitch, dia * .15f), dia * .05f, pitch * .24f);
                    for (int layer = 0; layer < bands; layer++)
                        b.Append(bundle, turn * Mm(0, seat + .3f + layer * pitch, dia * .365f), turn);
                }
                return b;
            }, M.Copper);
            k.Solid("Laminations", $"Motor pole faces {dia}x{h}", () =>
            {
                var b = new PartMeshBuilder();
                for (int i = 0; i < coils; i++)
                {
                    var turn = Quaternion.Euler(0, i * 360f / coils, 0);
                    b.Append(PartMeshes.Box(Mm(dia * .125f, split - seat - 1.5f, 1), .32f, .16f), turn * Mm(0, seat + 1, dia * .44f), turn);
                }
                return b;
            }, M.Steel);
            k.Solid("Bell", $"Motor bell {dia}x{h}", () => PartMeshes.Lathe(48, new Vector2(r * .9f, split), new Vector2(r, split), new Vector2(r, shoulder - 2.2f),
                new Vector2(r - .5f, shoulder - .8f), new Vector2(r - 1.8f, shoulder), new Vector2(r * .82f, shoulder)), M.BellBlack);
            // The bell's face: spokes around the hub, dark gaps between them.
            k.Solid("Gap", $"Motor gap {dia}x{h}", () => PartMeshes.Plate(PartMeshes.Circle(dia * .84f, 40), .4f), M.Shadow, Mm(0, shoulder - .3f, 0));
            k.Solid("Spokes", $"Motor spokes {dia}x{h}", () =>
            {
                var b = PartMeshes.Plate(PartMeshes.Circle(dia * .5f, 32), h - shoulder - .5f, .3f);
                for (int i = 0; i < 7; i++)
                {
                    var turn = Quaternion.Euler(0, i * 360f / 7, 0);
                    b.Append(PartMeshes.Box(Mm(dia * .07f, .9f, dia * .2f), .3f, .2f), turn * Mm(0, 0, dia * .31f), turn);
                }
                return b;
            }, M.BellBlack, Mm(0, shoulder, 0));
            k.Solid("Cap", $"Motor cap {dia}x{h}", () => PartMeshes.Plate(PartMeshes.Circle(dia * .26f, 24), .9f, .3f), M.Aluminium, Mm(0, h - .9f, 0));
            var acc = k.Group(AccessoriesName);
            Screws(k, Mathf.Round(dia * .06f * 10) / 10, h - .6f, acc, Corners(dia * .125f, dia * .125f).Select(p => p * 1.25f).ToArray());
            k.Solid("Stripe", $"Motor stripe {dia}x{h}", () => PartMeshes.Lathe(48, new Vector2(r - .2f, 0), new Vector2(r + .12f, .1f), new Vector2(r + .12f, 1), new Vector2(r - .2f, 1.1f)), M.AnodRed, Mm(0, split + 1, 0), parent: acc);
            // "3508 KV380" around the bell, on both sides.
            string label = string.Join(" ", (part?.GameName ?? "3508").Split(' ').Reverse().Take(2).Reverse());
            float band = shoulder - 2.4f - (split + 2.6f), arc = 110;
            foreach (int side in new[] { 0, 1 })
                k.Solid("Label", $"Motor fine label {dia}x{h}", () => PartMeshes.Arc(r + .09f, band, arc, 32), M.Printed("Motor_" + data.id, () =>
                {
                    var c = new PartCanvas(r * arc * Mathf.Deg2Rad, band, 512, 128, new Color(.1f, .102f, .11f));
                    c.Text(label, Vector2.zero, Mathf.Min(band * .52f, r * .4f), Print, .15f, maxWidth: r * arc * Mathf.Deg2Rad * .9f);
                    return c;
                }), Mm(0, split + 2.6f, 0), Quaternion.Euler(0, 90 + side * 180, 0), acc);
            k.Solid("Shaft", "Motor turned shaft", () => PartMeshes.Lathe(32,
                new Vector2(2, 0), new Vector2(2, 2.8f), new Vector2(1.85f, 2.9f),
                new Vector2(1.85f, 3.2f), new Vector2(2, 3.3f), new Vector2(2, 3.7f),
                new Vector2(1.7f, 4)), M.Steel, Mm(0, h, 0), parent: acc);
            for (int i = 0; i < 3; i++)
            {
                float z = (i - 1) * 5;
                var end = Mm(r + 45, 1.5f, (i - 1) * 7);
                k.Solid("Wire", $"Motor wire {dia} {i}", () => PartMeshes.Wire(2.2f, Mm(r - 5, 4.6f, z * .7f), Mm(r + 4, 3.4f, z), Mm(r + 18, 1.4f, z * 1.25f), end), M.WireBlack, parent: acc);
                k.Solid("Bullet", "Bullet plug", () => Bullet(), M.Gold, end, Quaternion.Euler(0, 0, -90), acc);
            }
        }

        static Vector2 Quarter(int i, float radius) => new Vector2(Mathf.Cos(i * Mathf.PI / 2), Mathf.Sin(i * Mathf.PI / 2)) * radius;

        static PartMeshBuilder Bullet() => PartMeshes.Lathe(12, new Vector2(1.6f, -.5f), new Vector2(1.6f, 4), new Vector2(1.2f, 4.4f), new Vector2(1.2f, 5), new Vector2(1.5f, 5.6f), new Vector2(1.5f, 8), new Vector2(1, 9));

        // ---- ESCs ----

        static void Esc(Kit k, PartDefinitionData data)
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
            for (int i = 0; i < 3; i++)
            {
                // Where the motor's plug meets the wire's end.
                k.Hole("Hole", Mm(l / 2 + 40, h / 2 - 2, (i - 1) * 8), Quaternion.LookRotation(Vector3.up, Vector3.right), acc);
                k.Solid("MotorWire", $"ESC motor wire {l} {i}", () => PartMeshes.Wire(2.4f, Mm(l / 2 - 1, h / 2, (i - 1) * 6), Mm(l / 2 + 14, h / 2, (i - 1) * 6.6f), Mm(l / 2 + 40, h / 2 - 2, (i - 1) * 8)), M.WireBlack, parent: acc);
            }
            foreach (int side in new[] { -1, 1 })
                k.Solid(side > 0 ? "PowerRed" : "PowerBlack", $"ESC power {l} {side}", () => PartMeshes.Wire(3, Mm(-l / 2 + 1, h / 2, side * 4.5f), Mm(-l / 2 - 16, h / 2 - .6f, side * 6), Mm(-l / 2 - 45, h / 2 - 2, side * 8)),
                    side > 0 ? M.WireRed : M.WireBlack, parent: acc);
            k.Solid("Signal", $"ESC signal {l}", () => PartMeshes.Wire(1.2f, Mm(-l / 2 + 1, h / 2 + 1, 0), Mm(-l / 2 - 14, h / 2 + 2.4f, .6f), Mm(-l / 2 - 30, h / 2 + 1.6f, 0)), M.WireWhite, parent: acc);
            k.Solid("ServoPlug", "Servo plug", () => PartMeshes.Box(Mm(9, 2.6f, 7.6f), .3f, .2f), M.PlasticDark, Mm(-l / 2 - 34, h / 2 + .3f, 0), parent: acc);
        }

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
                            PaintPads(c, new Vector2(side * 17.4f, end * 8.2f), new Vector2(0, -end * 2.9f), 3, new Vector2(2.6f, 2.2f));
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
            foreach (var p in Corners(hole, hole))
            {
                k.Solid("Grommet", $"4-in-1 grommet {h}", () => PartMeshes.Plate(PartMeshes.Circle(5.4f, 20), h, .4f, PartMeshes.Circle(3.2f, 12)), M.Foam, Mm(p.x, 0, p.y), parent: acc);
                // Wires leave the motor pads diagonally towards their arm.
                var corner = new Vector3(Mathf.Sign(p.x), 0, Mathf.Sign(p.y)).normalized;
                k.Solid("MotorWires", $"4-in-1 motor wires {Mathf.Sign(p.x)} {Mathf.Sign(p.y)}", () =>
                {
                    var b = new PartMeshBuilder();
                    for (int i = 0; i < 3; i++)
                    {
                        var from = Mm(p.x > 0 ? 17.6f : -17.6f, 0, Mathf.Sign(p.y) * (8.2f - i * 2.9f));
                        var away = from + corner * 16 + Vector3.Cross(Vector3.up, corner) * (i - 1) * .4f;
                        b.Append(PartMeshes.Wire(1.9f, from, from + Mm(Mathf.Sign(p.x) * 4, .4f, Mathf.Sign(p.y) * .8f), Mm(away.x, 0, away.z)), Vector3.zero);
                    }
                    return b;
                }, M.WireBlack, Mm(0, top + .5f, 0), parent: acc);
            }
            k.Solid("Capacitor", "Capacitor", () => PartMeshes.Lathe(24, new Vector2(4.6f, 0), new Vector2(5, .5f), new Vector2(5, 13), new Vector2(4.4f, 13.6f), new Vector2(4.4f, 14)),
                M.ShrinkBlue, Mm(-7, 5, -l / 2 - 8), Quaternion.Euler(0, 0, -90), acc); // lying across the rear
            foreach (int side in new[] { -1, 1 })
                k.Solid(side > 0 ? "PowerRed" : "PowerBlack", $"4-in-1 power {side}", () => PartMeshes.Wire(3, Mm(side * 4, top + 1, -l / 2 + 4), Mm(side * 4.4f, top + 1.6f, -l / 2 - 2), Mm(side * 3.4f, 11.5f, -l / 2 - 8), Mm(side * 3.2f, 8, -l / 2 - 16), Mm(XtSize.Xt60.Contact(side > 0) * -1, 5.2f, -l / 2 - 24), Mm(XtSize.Xt60.Contact(side > 0) * -1, 5.2f, -l / 2 - 29)),
                    side > 0 ? M.WireRed : M.WireBlack, parent: acc);
            // The battery plugs in here: pins inside a shroud, opening to the rear.
            XtConnector(k, XtSize.Xt60, true, Mm(0, 5.2f, -l / 2 - 28), Quaternion.LookRotation(Vector3.down, Vector3.back), acc);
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
