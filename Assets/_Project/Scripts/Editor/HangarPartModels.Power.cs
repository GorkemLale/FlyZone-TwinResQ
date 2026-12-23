using System.Collections.Generic;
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

        // Open spring-steel C-clip (circlip) around the shaft inside the bearing bore or top groove.
        static Vector2[] MotorCClip(float innerRadius, float outerRadius)
        {
            const int steps = 16;
            Vector2 Point(float radius, int i)
            {
                float a = Mathf.Lerp(30f, 330f, (float)i / steps) * Mathf.Deg2Rad;
                return radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            var outer = Enumerable.Range(0, steps + 1).Select(i => Point(outerRadius, i));
            var inner = Enumerable.Range(0, steps + 1).Reverse().Select(i => Point(innerRadius, i));
            return outer.Concat(inner).ToArray();
        }

        // Turned prop shaft with fine thread ridges from threadStart up to a chamfered tip.
        static PartMeshBuilder ThreadedShaft(float radius, float height, float threadStart, int threads)
        {
            var profile = new List<Vector2>
            {
                new Vector2(radius, 0),
                new Vector2(radius, threadStart),
            };
            float top = height - .5f;
            float pitch = (top - threadStart) / threads;
            for (int i = 0; i < threads; i++)
            {
                float y = threadStart + i * pitch;
                profile.Add(new Vector2(radius * .91f, y + pitch * .25f));
                profile.Add(new Vector2(radius, y + pitch * .65f));
            }
            profile.Add(new Vector2(radius, top));
            profile.Add(new Vector2(radius * .78f, height));
            return PartMeshes.Lathe(28, profile.ToArray());
        }

        // Turned 4 mm Navigator locating shaft with a retaining-clip groove near the tip.
        static PartMeshBuilder StubShaft(float height)
        {
            float g0 = height - 1.25f, g1 = height - .75f;
            return PartMeshes.Lathe(32,
                new Vector2(2, 0), new Vector2(2, g0 - .1f),
                new Vector2(1.76f, g0), new Vector2(1.76f, g1),
                new Vector2(2, g1 + .1f), new Vector2(2, height - .3f),
                new Vector2(1.68f, height));
        }

        enum MotorShaftStyle { NavigatorStub, AirThreadedM6, VeloxThreadedM5 }
        enum MotorLabelStyle { NavigatorRedRule, NavigatorGoldFrame, AirGearBand, VeloxRacing }

        // Product-line appearance of each catalog motor (#175). Keeps geometry close to the original model while
        // giving every real product line its own bell anodising, accent ring, crown vents, shaft/clip, label and leads.
        readonly struct MotorLook
        {
            public readonly string Key;
            public readonly Material Base, Bell, Crown, Accent, Cap, Shaft, Retainer, Screw, Wire;
            public readonly Color BellBg;
            public readonly bool DualAccent;
            public readonly int Ribs;
            public readonly float VentSpanDeg, VentInner, VentOuter, CapRatio, PropScrewRadius, ShaftHeight;
            public readonly MotorShaftStyle ShaftStyle;
            public readonly MotorLabelStyle LabelStyle;

            MotorLook(string key, Material @base, Material bell, Color bellBg, Material crown, Material accent,
                bool dualAccent, Material cap, float capRatio, int ribs, float ventSpanDeg, float ventInner,
                float ventOuter, MotorShaftStyle shaftStyle, float shaftHeight, Material shaft, Material retainer,
                float propScrewRadius, Material screw, MotorLabelStyle labelStyle, Material wire)
            {
                Key = key; Base = @base; Bell = bell; BellBg = bellBg; Crown = crown; Accent = accent;
                DualAccent = dualAccent; Cap = cap; CapRatio = capRatio; Ribs = ribs; VentSpanDeg = ventSpanDeg;
                VentInner = ventInner; VentOuter = ventOuter; ShaftStyle = shaftStyle; ShaftHeight = shaftHeight;
                Shaft = shaft; Retainer = retainer; PropScrewRadius = propScrewRadius; Screw = screw;
                LabelStyle = labelStyle; Wire = wire;
            }

            public static MotorLook Of(string id)
            {
                id ??= "";

                // T-Motor MN4014 KV400 (Navigator heavy-lift series).
                // Sources:
                //   https://store.tmotor.com (MN4014 Navigator product page)
                //   https://www.robotshop.com/products/ligpower-mn4014-kv400-high-performance-uav-motor-for-aerial-photography
                // Confirmed: larger 4014 industrial Navigator build, dark anodized bell with CNC-machined silver/gold
                // chamfer highlights, 4 mm darkened steel shaft with rear C-clip, bolt-on CF prop hub, dark leads.
                // TODO(human): confirm gunmetal vs deep black bell tint, gold vs bare-silver shoulder chamfer on current
                // MN4014 revision, exact top cooling vent count (8 used here), and Ø15 mm top prop-bolt spacing.
                if (id.Contains("mn4014"))
                    return new MotorLook("mn4014", M.AnodBlack, M.BellGunmetal, new Color(.21f, .22f, .24f),
                        M.Aluminium, M.AnodGold, dualAccent: false, M.Aluminium, capRatio: .38f,
                        ribs: 8, ventSpanDeg: 128f, ventInner: .54f, ventOuter: .87f,
                        MotorShaftStyle.NavigatorStub, shaftHeight: 4.8f, M.SteelDark, M.Steel,
                        propScrewRadius: 7.5f, M.AnodBlack, MotorLabelStyle.NavigatorGoldFrame, M.WireBraid);

                // T-Motor AIR2216 II KV920 (Air Gear 450 II propulsion kit).
                // Sources:
                //   https://store.tmotor.com/goods.php?id=750
                //   https://www.digikey.com (Air Gear 450 / AIR2216 kit listing)
                // Confirmed: matte dark anodized bell and base, reinforced six-rib top bell structure, extended threaded
                // shaft for polymer T1045 props (no 4-bolt CF top screws), cut-to-length flexible silicone leads.
                // TODO(human): confirm whether the AIR2216 II bell carries an Air-Gear blue accent band or bare machined
                // silver, exact thread size/length of the extended shaft (M6 / 10.5 mm used here), and navy vs black leads.
                if (id.Contains("air2216"))
                    return new MotorLook("air2216", M.AnodBlack, M.BellCharcoal, new Color(.14f, .155f, .18f),
                        M.BellCharcoal, M.AnodBlue, dualAccent: false, M.Aluminium, capRatio: .32f,
                        ribs: 6, ventSpanDeg: 144f, ventInner: .50f, ventOuter: .84f,
                        MotorShaftStyle.AirThreadedM6, shaftHeight: 10.5f, M.Aluminium, M.SteelDark,
                        propScrewRadius: 0f, M.Steel, MotorLabelStyle.AirGearBand, M.WireNavy);

                // T-Motor Velox V2207 V3 1950KV (5-inch 6S FPV freestyle/racing line).
                // Sources:
                //   http://www.tmotorhobby.com/goods.php?id=1067
                //   https://www.getfpv.com/t-motor-velox-v2207-v3-motor-1500kv-1750kv-1950kv-2550kv.html
                //   https://www.hobbyrc.co.uk/t-motor-v2207-v3-1950kv-motor
                // Confirmed: light green anodized finish (Velox V3 color-codes 1950KV in light green) with bright silver
                // CNC accents, reinforced top bell with anti-slip prop pad, green angular base, M5 threaded steel prop
                // shaft (4 mm inner), black 20 AWG silicone leads.
                // TODO(human): confirm exact shade of V3 1950KV green anodising under daylight, exact top spoke count
                // (5 used here), and bottom hex shaft-retention screw vs C-clip on the V3 production batch.
                if (id.Contains("v2207"))
                    return new MotorLook("velox2207", M.BellVeloxGreen, M.BellVeloxGreen, new Color(.24f, .64f, .36f),
                        M.BellVeloxGreen, M.Aluminium, dualAccent: true, M.BellVeloxGreen, capRatio: .42f,
                        ribs: 5, ventSpanDeg: 130f, ventInner: .52f, ventOuter: .84f,
                        MotorShaftStyle.VeloxThreadedM5, shaftHeight: 9.2f, M.Steel, M.AnodBlack,
                        propScrewRadius: 0f, M.AnodBlack, MotorLabelStyle.VeloxRacing, M.WireBlack);

                // T-Motor MN3508 KV380 & KV700 (Navigator series — shared family look, differing only in KV print).
                // Sources:
                //   https://store.tmotor.com/goods-354-MN3508.html
                //   https://www.robotshop.com/products/tmotor-uav-brushless-motor-mn3508-kv38
                //   https://www.robotshop.com/products/ligpower-mn3508-kv700-high-performance-uav-motor-for-aerial-photography
                // Confirmed: matte black anodized bell with CNC silver top/base contrast, 4 mm steel shaft with bottom
                // C-clip, 4-M3 prop-adapter bolt pattern on Ø12 mm circle, crisp white/silver laser-etched text, long
                // 18 AWG dark leads.
                // TODO(human): confirm whether the current MN3508 batch carries a thin red accent ring or plain silver
                // bevel, exact top cooling vent count (6 used here), and braided nylon sleeve vs plain matte silicone leads.
                return new MotorLook("mn3508", M.Aluminium, M.BellBlack, new Color(.1f, .102f, .11f),
                    M.Aluminium, M.AnodRed, dualAccent: false, M.Aluminium, capRatio: .34f,
                    ribs: 6, ventSpanDeg: 120f, ventInner: .56f, ventOuter: .86f,
                    MotorShaftStyle.NavigatorStub, shaftHeight: 4f, M.Steel, M.SteelDark,
                    propScrewRadius: 6f, M.Steel, MotorLabelStyle.NavigatorRedRule, M.WireBraid);
            }
        }

        /// <summary>
        /// Splits the game-safe motor name into its series heading and stator/KV text (no real trademarks).
        /// For example "Torqon Cruiser 3508 KV380" -> ("TORQON CRUISER", "3508 KV380").
        /// </summary>
        internal static (string series, string spec) MotorLabelLines(Part part)
        {
            var words = (part?.GameName ?? "Torqon 3508").Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (words.Length >= 3)
                return (string.Join(" ", words.Take(words.Length - 2)).ToUpperInvariant(),
                    string.Join(" ", words.Skip(words.Length - 2)).ToUpperInvariant());
            return ((part?.GameBrand ?? "TORQON").ToUpperInvariant(), string.Join(" ", words).ToUpperInvariant());
        }

        static PartCanvas MotorLabelCanvas(MotorLook look, Part part, float radius, float band, float arc)
        {
            float w = radius * arc * Mathf.Deg2Rad;
            var (series, spec) = MotorLabelLines(part);
            var c = new PartCanvas(w, band, 512, 128, look.BellBg);
            switch (look.LabelStyle)
            {
                case MotorLabelStyle.NavigatorRedRule:
                    c.Rect(new Vector2(0, band * .06f), new Vector2(w * .84f, Mathf.Max(.45f, band * .045f)), new Color(.78f, .12f, .1f));
                    c.Text(series, new Vector2(0, band * .28f), Mathf.Min(band * .22f, radius * .14f), new Color(.78f, .8f, .83f), .13f, maxWidth: w * .84f);
                    c.Text(spec, new Vector2(0, -band * .2f), Mathf.Min(band * .32f, radius * .22f), Print, .145f, maxWidth: w * .86f);
                    break;
                case MotorLabelStyle.NavigatorGoldFrame:
                    var gold = new Color(.84f, .69f, .32f);
                    c.Rect(new Vector2(0, band * .38f), new Vector2(w * .88f, Mathf.Max(.55f, band * .04f)), gold);
                    c.Rect(new Vector2(0, -band * .38f), new Vector2(w * .88f, Mathf.Max(.55f, band * .04f)), gold);
                    c.Text(series, new Vector2(0, band * .16f), Mathf.Min(band * .2f, radius * .14f), gold, .135f, maxWidth: w * .84f);
                    c.Text(spec, new Vector2(0, -band * .16f), Mathf.Min(band * .3f, radius * .22f), Print, .15f, maxWidth: w * .84f);
                    break;
                case MotorLabelStyle.AirGearBand:
                    c.Polygon(new Color(.1f, .44f, .86f),
                        new Vector2(-w * .48f, band * .14f), new Vector2(w * .48f, band * .14f),
                        new Vector2(w * .48f, band * .42f), new Vector2(-w * .36f, band * .42f));
                    c.Text(series, new Vector2(0, band * .28f), Mathf.Min(band * .15f, radius * .17f), Print, .14f, maxWidth: w * .76f);
                    c.Text(spec, new Vector2(0, -band * .16f), Mathf.Min(band * .25f, radius * .25f), new Color(.82f, .92f, 1f), .15f, maxWidth: w * .86f);
                    break;
                case MotorLabelStyle.VeloxRacing:
                    var dark = new Color(.06f, .09f, .07f);
                    c.Polygon(dark,
                        new Vector2(-w * .48f, -band * .44f), new Vector2(w * .42f, -band * .44f),
                        new Vector2(w * .48f, band * .02f), new Vector2(-w * .42f, band * .02f));
                    c.Text(series, new Vector2(0, band * .24f), Mathf.Min(band * .28f, radius * .16f), dark, .16f, maxWidth: w * .86f);
                    c.Text(spec, new Vector2(0, -band * .21f), Mathf.Min(band * .32f, radius * .2f), Print, .155f, maxWidth: w * .82f);
                    break;
            }
            return c;
        }

        static void Motor(Kit k, PartDefinitionData data, bool loose = true)
        {
            // T-Motor MN3508: Ø41.8 × 26.5 mm (catalog). Other motors have no published size in the catalog; see StatorSize.
            var part = CatalogPart(data.id);
            var look = MotorLook.Of(data.id);
            var guess = StatorSize(part) ?? new Vector2(41.8f, 26.5f);
            float dia = Dim(data.dimensionsMm.length, guess.x), h = Dim(data.dimensionsMm.height, guess.y), r = dia / 2;
            const float seat = 4, liner = .3f;
            float floor = seat + liner, shoulder = h - 3.5f;
            var circle = MotorHoles(data.id);
            var holes = Enumerable.Range(0, 4).Select(i => Diagonal(i) * (i % 2 == 0 ? circle.x : circle.y) / 2).ToArray();
            k.Solid("Base", $"Motor vented foot bore {dia} {circle}", () =>
            {
                // Leave the cable exit solid. The diagonal mounting bosses retain their full thread depth; the central
                // bearing pocket exposes the shaft bottom and its C-clip or retention screw from underneath.
                var vents = new[] { 90, 180, 270 }.Select(a => MotorVent(r, a, 23, .55f, .85f));
                var bores = holes.Select(p => PartMeshes.Circle(2.8f, 12, p)).Append(PartMeshes.Circle(6.4f, 16));
                var foot = PartMeshes.Plate(PartMeshes.Circle(dia, 48), seat, .5f, bores.Concat(vents).ToArray());
                foreach (var p in holes)
                    foot.Append(PartMeshes.Plate(PartMeshes.Circle(3.6f, 16), liner), Mm(p.x, seat, p.y));
                return foot;
            }, look.Base);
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
                look.Bell, Mm(0, seat, 0));
            // Product-line accent ring(s) around the bell (clear of the curved label band and the top vents).
            const float topRing = 1.25f;
            k.Solid("Stripe", $"Motor accent ring {look.Key} {dia}x{h}", () =>
            {
                var ring = PartMeshes.Plate(PartMeshes.Circle(dia + .16f, 48), topRing, .18f, PartMeshes.Circle(dia * .93f, 48));
                if (look.DualAccent)
                    ring.Append(PartMeshes.Plate(PartMeshes.Circle(dia + .16f, 48), 1f, .15f, PartMeshes.Circle(dia * .93f, 48)),
                        Mm(0, -(shoulder - seat - topRing), 0));
                return ring;
            }, look.Accent, Mm(0, shoulder - topRing, 0));
            k.Solid("Spokes", $"Motor crown {look.Key} {dia}", () =>
            {
                float bevel = Mathf.Min(1.1f, r * .07f);
                var vents = Enumerable.Range(0, look.Ribs)
                    .Select(i => MotorVent(r, i * 360f / look.Ribs, look.VentSpanDeg / look.Ribs, look.VentInner, look.VentOuter)).ToArray();
                return PartMeshes.Plate(PartMeshes.Circle(dia, 48), h - shoulder - .5f, bevel, vents);
            }, look.Crown, Mm(0, shoulder, 0));
            k.Solid("Cap", $"Motor cap {look.Key} {dia}x{h}", () => PartMeshes.Plate(PartMeshes.Circle(dia * look.CapRatio, 24), .9f, .3f), look.Cap, Mm(0, h - .9f, 0));
            var acc = k.Group(AccessoriesName);
            if (look.PropScrewRadius > 0)
            {
                // The bell's threaded holes: a propeller is screwed into them (#189), so they wait empty for its screws.
                float corner = look.PropScrewRadius / Mathf.Sqrt(2f);
                var bell = k.Group(DroneBuildView.BellScrewsName, parent: acc);
                foreach (var p in Corners(corner, corner))
                    k.Solid("Thread", "Bell thread M3", () => PartMeshes.Plate(PartMeshes.Circle(3, 14), .08f), M.AnodBlack, Mm(p.x, h, p.y), parent: bell);
            }
            // Game-name series and stator/KV text around the bell, on both sides (no real trademarks).
            float band = shoulder - seat - 3, arc = 105;
            foreach (int side in new[] { 0, 1 })
                k.Solid("Label", $"Motor offset label {dia}x{h}", () => PartMeshes.Arc(r + .16f, band, arc, 14),
                    M.Printed("MotorLook_" + data.id, () => MotorLabelCanvas(look, part, r, band, arc)),
                    Mm(0, seat + 1.5f, 0), Quaternion.Euler(0, 90 + side * 180, 0), acc);
            k.Solid("Shaft", $"Motor shaft {look.Key} {h}", () =>
            {
                var b = look.ShaftStyle switch
                {
                    MotorShaftStyle.AirThreadedM6 => ThreadedShaft(2.65f, look.ShaftHeight, 2.2f, 9),
                    MotorShaftStyle.VeloxThreadedM5 => ThreadedShaft(2.35f, look.ShaftHeight, 1.8f, 8),
                    _ => StubShaft(look.ShaftHeight),
                };
                // Underside shaft stub visible inside the base bearing bore.
                b.Append(PartMeshes.Lathe(20, new Vector2(1.82f, -h + .35f), new Vector2(1.82f, seat - h)), Vector3.zero);
                return b;
            }, look.Shaft, Mm(0, h, 0), parent: acc);
            k.Solid("Gap", $"Motor retainer {look.Key} {h}", () =>
            {
                var b = new PartMeshBuilder();
                if (look.ShaftStyle == MotorShaftStyle.VeloxThreadedM5)
                    b.Append(Screw(4.4f), Mm(0, 1.55f, 0), Quaternion.Euler(180, 0, 0));
                else
                {
                    b.Append(PartMeshes.Plate(MotorCClip(1.85f, 2.9f), .5f, .08f), Mm(0, .35f, 0));
                    if (look.ShaftStyle == MotorShaftStyle.NavigatorStub)
                        b.Append(PartMeshes.Plate(MotorCClip(1.78f, 2.55f), .4f, .06f), Mm(0, h + look.ShaftHeight - 1.2f, 0));
                }
                return b;
            }, look.Retainer, parent: acc);
            if (!loose) return; // On the drone the leads follow the mounts.
            for (int i = 0; i < 3; i++)
            {
                float z = (i - 1) * 5;
                var end = Mm(r + 45, 1.5f, (i - 1) * 7);
                k.Solid("Wire", $"Motor foot lead {dia} {i}", () => PartMeshes.Wire(2.2f, Mm(r - 5, 2.2f, z * .7f), Mm(r + 4, 2.2f, z), Mm(r + 18, 1.4f, z * 1.25f), end), look.Wire, parent: acc);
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
            var motors = motor.variants.Select(v => (id: v.partId, visual: v.visual)).Append((id: motor.referenceId, visual: motor.visual)).ToArray();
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
                foreach (var (partId, visual) in motors)
                {
                    float r = visual.transform.Find("Model/Base").GetComponent<MeshFilter>().sharedMesh.bounds.extents.x;
                    float bend = lane / 2; // stagger the turns around the edge of the short FPV arm
                    Flex(visual, motor, esc, "Wire", $"Motor arm bend {r} {outward} {i}", MotorLook.Of(partId).Wire,
                        Lead(25, 0, 0), Lead(33, 0, 0),
                        Lead(r - 3, 2.2f, lane * .75f), Lead(25, 5.5f, 2 + lane), Lead(30 - bend, 6.5f + bend, 12 + lane),
                        end + outward * (4 + bend) + Vector3.up * (8 + bend), end + outward * 2 + Vector3.up * 3, end);
                }
                if (stack == null) continue;
                // The board faces aft. Match the outermost pad to the innermost wire on the arm.
                var pad = MotorPad(-Mathf.Sign(outward.x), -Mathf.Sign(outward.z), i);
                var startPad = stack.fpvPosition - esc.fpvPosition + stack.visual.transform.localRotation * Mm(pad.x, 3, pad.y);
                Flex(stack.visual, stack, esc, "PadWire", $"Stack pad to arm {outward} {i}", M.WireBlack,
                    startPad + outward * 7, end - outward * 10,
                    startPad, startPad + Mm(Mathf.Sign(outward.x) * 6, 1, 0),
                    end - outward * 32 + Vector3.up * 9, end - outward * 10 + Vector3.up * 7, end - outward * 3.6f + Vector3.up * 4, end);
            }
        }

        // Two bones, the part and the arm's ESC mount. Both already move in DroneBuildView.Show, on the
        // bench and in flight. Only the span between the bends stretches. Path points are relative to the ESC,
        // in the drone's axes, with both mounts where the FPV layout puts them; the bind poses are taken there.
        static void Flex(GameObject visual, PartMount part, PartMount esc, string name, string key, Material material,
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
            wire.sharedMaterial = material;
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
