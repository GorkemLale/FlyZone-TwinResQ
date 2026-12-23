using System.Linq;
using FlyZone.Core;
using FlyZone.Hangar.Parts;
using UnityEngine;

namespace FlyZone.EditorTools
{
    // Radios, cameras, navigation sensors and companion computers (#117), in millimetres, front at -Z. Outer sizes
    // come from the catalog where it has them; details inside them are visual approximations.
    internal static partial class HangarPartModels
    {
        static readonly Color BoardBlack = new Color(.035f, .037f, .042f), BoardLine = new Color(.08f, .085f, .095f), Silver = new Color(.75f, .75f, .78f);

        /// A camera lens looking along +Y of its rotation: barrel, focus ring, coated glass.
        static void Lens(Kit k, Transform parent, string name, Vector3 at, float diameter, float length, Quaternion turn)
        {
            float r = diameter / 2;
            k.Solid(name, $"Lens {diameter}x{length}", () => PartMeshes.Lathe(32, new Vector2(r * .84f, 0), new Vector2(r * .84f, length * .35f), new Vector2(r, length * .38f), new Vector2(r, length * .62f),
                new Vector2(r * .9f, length * .66f), new Vector2(r * .9f, length * .97f), new Vector2(r * .86f, length), new Vector2(r * .7f, length), new Vector2(r * .6f, length * .9f)), M.AnodBlack, at, turn, parent);
            k.Solid("Glass", $"Glass {diameter}x{length}", () => PartMeshes.Lathe(24, new Vector2(r * .66f, length * .88f), new Vector2(r * .6f, length * .93f), new Vector2(r * .4f, length * .98f), new Vector2(r * .15f, length)),
                M.LensGlass, at, turn, parent);
        }

        const float CameraScrewZ = 1.5f;
        static readonly Quaternion Forward = Quaternion.Euler(-90, 0, 0); // +Y of a model to the front (-Z)

        static void FpvCamera(Kit k, PartDefinitionData data)
        {
            // RunCam Phoenix 2 class, 19 mm micro camera. TODO(human): no catalog dimensions; 19 × 19 × 20 mm.
            // The others differ in lens and colour, and in size as their mass suggests.
            float s = Dim(data.dimensionsMm.width, 19), mid = s / 2 + 2;
            bool ratel = data.id.Contains("ratel"), ant = data.id.Contains("-ant");
            float lens = ratel ? 16.5f : ant ? 11 : 14;
            k.Solid("Body", $"FPV camera {s}", () => PartMeshes.Box(Mm(s, s, 11), 1.6f, .8f), ratel ? M.PlasticGraphite : M.PlasticDark, Mm(0, 2, .5f));
            k.Solid("Back", $"FPV camera back {s}", () => PartMeshes.Box(Mm(s - 1.4f, s - 1.4f, 4), 1.2f, .6f), M.PcbBlack, Mm(0, 2.7f, 8));
            Lens(k, null, "Lens", Mm(0, mid, -4.6f), lens, ant ? 7.4f : 10.4f, Forward);
            k.Solid("FocusRing", $"FPV focus ring {lens}", () => PartMeshes.Lathe(32, new Vector2(lens * .42f, 0), new Vector2(lens * .54f, .2f), new Vector2(lens * .54f, 1.6f), new Vector2(lens * .42f, 1.8f)),
                ratel ? M.AnodRed : ant ? M.LabelBlue : M.Orange, Mm(0, mid, -5), Forward);
            var acc = k.Group(AccessoriesName);
            // Left out on a frame that has its own camera plates.
            var bracket = k.Group(CameraBracketName, parent: acc);
            var screws = k.Group(FastenersName, parent: bracket);
            foreach (int side in new[] { -1, 1 })
            {
                // A screw through the bracket into the thread in the camera's side.
                var outwards = Quaternion.Euler(0, 0, side * -90);
                k.Solid("Bracket", $"FPV bracket {s}", () => PartMeshes.Plate(PartMeshes.RoundedRect(s + 3, 14, 4), 1.6f, .3f, PartMeshes.Circle(2.2f, 12, new Vector2(.5f, 0))), M.Orange,
                    Mm(side * (s / 2 + .1f) + (side < 0 ? 0 : 1.6f), (s + 3) / 2, CameraScrewZ), Quaternion.Euler(0, 0, 90), bracket);
                k.Solid("Screw", "Screw 3.2", () => Screw(3.2f), M.Aluminium, Mm(side * (s / 2 + 1.7f), mid, CameraScrewZ), outwards, screws);
                k.Hole("Hole", Mm(side * (s / 2 + 1.7f), mid, CameraScrewZ), outwards, bracket);
                k.Solid("Thread", "FPV camera thread", () => PartMeshes.Plate(PartMeshes.Circle(2, 12), .08f), M.Shadow, Mm(side * s / 2, mid, CameraScrewZ), outwards, acc);
                k.Hole(CameraHole, Mm(side * s / 2, mid, CameraScrewZ), outwards, acc);
            }
            foreach (var p in Corners(s / 2 - 2, s / 2 - 2))
                k.Solid("CaseScrew", "Case screw", () => PartMeshes.Plate(PartMeshes.Circle(1.6f, 12), .3f, .1f), M.Steel, Mm(p.x, mid + p.y, -4.9f), Forward, acc);
            k.Solid("Socket", "FPV camera socket", () => PartMeshes.Box(Mm(7, 3, 3), .3f, .2f), M.Connector, Mm(0, 4, 11), parent: acc);
            for (int i = 0; i < 3; i++)
                k.Solid("Cable", $"FPV camera wire {i}", () => PartMeshes.Wire(1.1f, Mm((i - 1) * 1.4f, 5.4f, 12), Mm((i - 1) * 1.4f, 5.6f, 18), Mm((i - 1) * 1.3f, 4.4f, 28), Mm((i - 1) * 1.5f, 4, 41)),
                    i == 0 ? M.WireRed : i == 1 ? M.WireBlack : M.WireYellow, parent: acc);
            k.Solid("Plug", "Wire plug", () => PartMeshes.Box(Mm(7, 2.6f, 4.4f), .3f, .2f), M.PlasticWhite, Mm(0, 2.8f, 43), parent: acc);
        }

        static void Receiver(Kit k, string id)
        {
            // RadioMaster RP1-class ExpressLRS receiver. TODO(human): no catalog dimensions; 18 × 11 × 4 mm.
            bool crossfire = id.StartsWith("tbs"), frsky = id.StartsWith("frsky");
            k.Solid("Body", "Receiver board plain back", () => PartMeshes.Box(Mm(18, 1.2f, 11), .8f, 0).MapTop(18, 11), M.Printed("Receiver_" + id, () =>
            {
                var c = new PartCanvas(18, 11, 512, 320, crossfire ? new Color(.05f, .05f, .055f) : frsky ? new Color(.05f, .16f, .1f) : new Color(.05f, .1f, .26f));
                PaintTraces(c, new Vector2(18, 11), new Color(.12f, .2f, .36f) * (frsky || crossfire ? .6f : 1), 26, 31);
                string[] pads = { "G", "5V", "TX", "RX" };
                for (int i = 0; i < 4; i++)
                {
                    c.Rect(new Vector2(-8, (i - 1.5f) * 2.5f), new Vector2(1.5f, 1.5f), PadGold, .2f);
                    c.Text(pads[i], new Vector2(-6, (i - 1.5f) * 2.5f), 1, Print);
                }
                return c;
            }));
            k.Solid("Shield", "Receiver shield", () => PartMeshes.Box(Mm(8, 2.8f, 8), .6f, .4f), frsky ? M.Chip : M.Aluminium, Mm(1.6f, 1.2f, 0));
            var acc = k.Group(AccessoriesName);
            k.Solid("Led", "Small light", () => PartMeshes.Box(Mm(1.8f, .6f, 1), .1f, .1f), M.LedGreen, Mm(-3.8f, 1.2f, 3.6f), parent: acc);
            k.Solid("Chip", "Receiver chip", () => PartMeshes.Box(Mm(2, .8f, 2), .1f, .1f), M.Chip, Mm(-3.6f, 1.2f, 0), parent: acc);
            k.Solid("AntennaSocket", "U.FL socket", () => PartMeshes.Lathe(16, new Vector2(1.3f, 0), new Vector2(1.3f, 1.2f), new Vector2(1, 1.4f)), M.Gold, Mm(7.6f, 1.2f, 0), parent: acc);
            if (frsky)
                // Two plain wires whose last bare centimetres are the antenna.
                foreach (int side in new[] { -1, 1 })
                    k.Solid("Coax", $"Receiver whip {side}", () => PartMeshes.Wire(1.1f, Mm(7.6f, 2.8f, 0), Mm(14, 2.4f, side * 2), Mm(28, 1.6f, side * 7), Mm(40, 1, side * 12)), M.WireBlack, parent: acc);
            else
            {
                k.Solid("Coax", "Receiver coax", () => PartMeshes.Wire(1.2f, Mm(7.6f, 2.6f, 0), Mm(14, 2.8f, .8f), Mm(26, 2, -.8f), Mm(40, 2, 0)), M.WireBlack, parent: acc);
                k.Solid("Dipole", "Receiver dipole", () =>
                {
                    var b = PartMeshes.Wire(2.4f, Mm(0, 0, -16), Mm(0, 0, 16));
                    b.Append(PartMeshes.Box(Mm(5, 3, 5), .8f, .5f), Mm(0, -1.5f, 0));
                    return b;
                }, crossfire ? M.PlasticDark : M.WireWhite, Mm(40, 2, 0), parent: acc);
            }
            for (int i = 0; i < 4; i++)
                k.Solid("Leads", $"Receiver lead {i}", () => PartMeshes.Wire(.9f, Mm(-8, 1.4f, (i - 1.5f) * 2.5f), Mm(-12, 1.8f, (i - 1.5f) * 2.2f), Mm(-24, 1.6f, 3 + (i - 1.5f) * 1.3f)),
                    new[] { M.WireBlack, M.WireRed, M.WireWhite, M.WireYellow }[i], parent: acc);
            k.Solid("Plug", "Wire plug", () => PartMeshes.Box(Mm(7, 2.6f, 4.4f), .3f, .2f), M.PlasticWhite, Mm(-26, .4f, 3), Quaternion.Euler(0, 90, 0), acc);
        }

        // ---- companion computers ----

        static void CompanionComputer(Kit k, PartDefinitionData data)
        {
            switch (data.id)
            {
                case "modalai-voxl-2": Voxl2(k, data.dimensionsMm); break;
                case "nvidia-jetson-orin-nano-super": Jetson(k, data.dimensionsMm); break;
                default: Pi5(k, data.dimensionsMm); break;
            }
        }

        /// A metal jack whose openings look along +Z of its rotation; the size is (wide, high, deep), bottom at y = 0.
        static void Jack(Kit k, Transform parent, string name, Vector3 at, Vector3 size, float turn, Material insert, int openings = 1)
        {
            var rotation = Quaternion.Euler(0, turn, 0);
            k.Solid(name, $"Jack {size} {openings}", () =>
            {
                // Built lying down (opening upwards), then stood up by the rotation below.
                float each = size.y / openings;
                var holes = Enumerable.Range(0, openings).Select(i => PartMeshes.Move(PartMeshes.RoundedRect(size.x - 1.6f, each - 1.6f, .3f, 1), new Vector2(0, (i - (openings - 1) / 2f) * each))).ToArray();
                var b = PartMeshes.Plate(PartMeshes.RoundedRect(size.x, size.y, .5f, 2), size.z, .2f, holes);
                return b;
            }, M.Aluminium, at + rotation * Mm(0, size.y / 2, -size.z / 2), rotation * Quaternion.Euler(90, 0, 0), parent);
            k.Solid(name + "Insert", $"Jack insert {size}", () => PartMeshes.Box(Mm(size.x - 1.4f, size.y - 1.4f, size.z * .6f), 0, 0), insert, at + rotation * Mm(0, .7f, -size.z * .15f), rotation, acc(parent, k));
            static Transform acc(Transform p, Kit kit) => p ? p : kit.Group(AccessoriesName);
        }

        static void PinHeader(Kit k, Transform parent, Vector3 at, int columns)
        {
            k.Solid("Header", $"Pi header {columns}", () => PartMeshes.Box(Mm(columns * 2.54f, 2.5f, 5.08f), .2f, .15f), M.PcbBlack, at, parent: parent);
            k.Solid("Pins", $"Pi header pins {columns}", () => PinGrid(columns, 2, 2.54f, 8.4f), M.Gold, at, parent: parent);
        }

        // The screws come from below, through the board into the standoffs above it (Hanger).
        static void BoardHoles(Kit k, Vector2[] holes)
        {
            foreach (var p in holes) k.Hole("Hole", Mm(p.x, 0, p.y), Quaternion.Euler(180, 0, 0));
        }

        static void Pi5(Kit k, Dimensions d)
        {
            // Raspberry Pi 5 layout. TODO(human): the catalog has no dimensions; 85 × 56 mm is the common board size and
            // the port heights are approximations.
            float l = Dim(d.length, 85), w = Dim(d.width, 56), top = 1.6f;
            var holes = new[] { new Vector2(-l / 2 + 3.5f, -w / 2 + 3.5f), new Vector2(-l / 2 + 61.5f, -w / 2 + 3.5f), new Vector2(-l / 2 + 3.5f, w / 2 - 3.5f), new Vector2(-l / 2 + 61.5f, w / 2 - 3.5f) };
            k.Solid("Board", "Pi 5 board plain back", () => PartMeshes.Plate(PartMeshes.RoundedRect(l, w, 3), top, 0, holes.Select(p => PartMeshes.Circle(2.7f, 12, p)).ToArray()).MapTop(l, w), M.Printed("BlueberryPi5", () =>
            {
                var c = new PartCanvas(l, w, 1024, 768, new Color(.02f, .2f, .09f));
                PaintTraces(c, new Vector2(l, w), new Color(.035f, .29f, .14f), 130, 41);
                foreach (var p in holes) c.Ring(p, 4.4f, 1.6f, PadGold);
                c.Text("BLUEBERRY PI 5", new Vector2(-12, 14.4f), 2, Print);
                c.Text("PWR IN", new Vector2(-l / 2 + 11.2f, -w / 2 + 9.2f), 1.1f, Print);
                c.Text("HDMI0", new Vector2(-l / 2 + 25.8f, -w / 2 + 9.2f), 1.1f, Print);
                c.Text("HDMI1", new Vector2(-l / 2 + 39.2f, -w / 2 + 9.2f), 1.1f, Print);
                return c;
            }));
            BoardHoles(k, holes);
            Jack(k, null, "Ethernet", Mm(l / 2 - 8, top, -w / 2 + 10.2f), Mm(16, 13.5f, 21), 90, M.Shadow);
            Jack(k, null, "Usb3", Mm(l / 2 - 6.8f, top, -w / 2 + 29), Mm(13, 16, 17.5f), 90, M.LabelBlue, 2);
            Jack(k, null, "Usb2", Mm(l / 2 - 6.8f, top, -w / 2 + 47), Mm(13, 16, 17.5f), 90, M.Shadow, 2);
            var acc = k.Group(AccessoriesName);
            k.Solid("Soc", "Pi 5 processor", () => PartMeshes.Box(Mm(17, 2, 17), 1, .4f), M.Aluminium, Mm(-9, top, 3), parent: acc);
            Chip(k, acc, "Pi 5 memory", Mm(8, top, 4), new Vector2(10, 14), 1);
            Chip(k, acc, "Pi 5 io chip", Mm(13.5f, top, -12), new Vector2(11, 11), 1.2f);
            Chip(k, acc, "Pi 5 power chip", Mm(-28, top, 2), new Vector2(5, 5), .9f);
            Chip(k, acc, "Pi 5 radio", Mm(-36, top, 10), new Vector2(10, 8), 1.4f);
            PinHeader(k, acc, Mm(-l / 2 + 32.5f, top, w / 2 - 3.5f), 20);
            for (int i = 0; i < 2; i++)
                Jack(k, acc, "MicroHdmi", Mm(-l / 2 + 25.8f + i * 13.4f, top, -w / 2 + 2.8f), Mm(7, 3.4f, 7.4f), 180, M.Shadow);
            UsbC(k, acc, Mm(-l / 2 + 11.2f, top + 1.6f, -w / 2 + 6), Quaternion.Euler(0, 180, 0), 7.3f);
            foreach (var (x, z) in new[] { (-l / 2 + 48.5f, -w / 2 + 11), (-l / 2 + 54, -w / 2 + 11) })
                k.Solid("CameraSocket", "Pi 5 camera socket", () => PartMeshes.Box(Mm(3, 3.6f, 15), .3f, .2f), M.PlasticDark, Mm(x, top, z), parent: acc);
            k.Solid("LedPower", "Small light", () => PartMeshes.Box(Mm(1.8f, .6f, 1), .1f, .1f), M.LedGreen, Mm(-l / 2 + 3, top, -6), parent: acc);
            k.Solid("PowerButton", "Boot button", () => PartMeshes.Box(Mm(2.4f, 1.8f, 3.6f), .2f, .2f), M.PlasticWhite, Mm(-l / 2 + 1.6f, top, -11), parent: acc);
            Components(k, "Pi 5", new Vector2(l - 8, w - 12), top, 90, 8, acc, (new Vector2(-9, 3), new Vector2(18, 18)), (new Vector2(8, 4), new Vector2(11, 15)), (new Vector2(13.5f, -12), new Vector2(12, 12)),
                (new Vector2(-28, 2), new Vector2(6, 6)), (new Vector2(-36, 10), new Vector2(11, 9)), (new Vector2(l / 2 - 10, 0), new Vector2(23, w)), (new Vector2(-12, 14.4f), new Vector2(26, 3)),
                (new Vector2(-l / 2 + 25, -w / 2 + 7), new Vector2(52, 12)), (new Vector2(-l / 2 + 51, -w / 2 + 11), new Vector2(10, 17)), (new Vector2(-l / 2 + 32, w / 2 - 3.5f), new Vector2(52, 7)));
        }

        static void Jetson(Kit k, Dimensions d)
        {
            // Developer kit: carrier board, module and a finned heatsink with a fan. TODO(human): the catalog has no
            // dimensions; the board is drawn 100 × 79 mm as NVIDIA's earlier kits are, the rest by eye.
            float l = Dim(d.length, 100), w = Dim(d.width, 79), top = 1.6f;
            k.Solid("Board", "Jetson carrier plain back", () => PartMeshes.Plate(PartMeshes.RoundedRect(l, w, 2.5f), top, 0, Corners(l / 2 - 4, w / 2 - 4).Select(p => PartMeshes.Circle(2.7f, 12, p)).ToArray()).MapTop(l, w), M.Printed("JetstreamNano", () =>
            {
                var c = new PartCanvas(l, w, 1024, 768, BoardBlack);
                PaintTraces(c, new Vector2(l, w), BoardLine, 120, 51);
                foreach (var p in Corners(l / 2 - 4, w / 2 - 4)) c.Ring(p, 4.6f, 1.6f, PadGold);
                c.Text("JETSTREAM NANO", new Vector2(-8, w / 2 - 12.5f), 2.2f, Print);
                return c;
            }));
            BoardHoles(k, Corners(l / 2 - 4, w / 2 - 4));
            // Black fins around a square fan.
            k.Solid("Heatsink", "Jetson heatsink", () =>
            {
                var b = PartMeshes.Box(Mm(60, 3, 44), 1.5f, .4f);
                for (int i = 0; i < 18; i++)
                    foreach (int side in new[] { -1, 1 })
                        b.Append(PartMeshes.Box(Mm(1.1f, 13, 5.4f), 0, .2f), Mm((i - 8.5f) * 3.4f, 2.8f, side * 19.2f));
                return b;
            }, M.AnodBlack, Mm(-8, top + 5, 0));
            k.Solid("Fan", "Jetson fan", () => PartMeshes.Plate(PartMeshes.RoundedRect(40, 32, 4), 11, .5f, PartMeshes.Circle(29, 32)), M.PlasticDark, Mm(-8, top + 8.2f, 0));
            var acc = k.Group(AccessoriesName);
            k.Solid("FanBlades", "Jetson fan blades", () =>
            {
                var b = PartMeshes.Plate(PartMeshes.Circle(12, 24), 8, .8f);
                for (int i = 0; i < 9; i++) b.Append(PartMeshes.Box(Mm(8.6f, .9f, 7), 0, 0), Quaternion.Euler(0, i * 40, 0) * Mm(9.6f, 3.6f, 0), Quaternion.Euler(0, i * 40, 0) * Quaternion.Euler(38, 0, 0));
                return b;
            }, M.PlasticGraphite, Mm(-8, top + 9, 0), parent: acc);
            k.Solid("Module", "Jetson module", () => PartMeshes.Box(Mm(69.6f, 2, 45), .6f, .2f), M.PcbGreen, Mm(-8, top + 3, 0), parent: acc);
            k.Solid("ModuleSocket", "Jetson module socket", () => PartMeshes.Box(Mm(70, 4, 6), .4f, .2f), M.PlasticDark, Mm(-8, top, -20), parent: acc);
            Jack(k, acc, "Ethernet", Mm(l / 2 - 10, top, -w / 2 + 14.5f), Mm(16, 13.5f, 21), 90, M.Shadow);
            Jack(k, acc, "UsbA", Mm(l / 2 - 8.4f, top, -w / 2 + 30), Mm(13, 16, 17.5f), 90, M.Shadow, 2);
            Jack(k, acc, "UsbA", Mm(l / 2 - 8.4f, top, -w / 2 + 46), Mm(13, 16, 17.5f), 90, M.Shadow, 2);
            Jack(k, acc, "DisplayPort", Mm(l / 2 - 8.6f, top, -w / 2 + 62), Mm(16, 5.6f, 18), 90, M.Shadow);
            PinHeader(k, acc, Mm(-12, top, w / 2 - 4.5f), 20);
            Components(k, "Jetson", new Vector2(l - 30, w - 10), top, 60, 13, acc, (new Vector2(-8, 0), new Vector2(72, 47)), (new Vector2(-12, w / 2 - 5), new Vector2(54, 8)), (new Vector2(-8, w / 2 - 12.5f), new Vector2(34, 4)));
        }

        static void Voxl2(Kit k, Dimensions d)
        {
            // VOXL 2: 70 × 36 mm board (catalog); its height is not published. TODO(human): port places by eye.
            float l = Dim(d.length, 70), w = Dim(d.width, 36), top = 1.4f;
            k.Solid("Board", "VOXL 2 board plain back", () => PartMeshes.Plate(PartMeshes.RoundedRect(l, w, 2), top, 0, Corners(l / 2 - 3, w / 2 - 3).Select(p => PartMeshes.Circle(2.2f, 12, p)).ToArray()).MapTop(l, w), M.Printed("VoxBrain2", () =>
            {
                var c = new PartCanvas(l, w, 1024, 512, BoardBlack);
                PaintTraces(c, new Vector2(l, w), BoardLine, 80, 61);
                foreach (var p in Corners(l / 2 - 3, w / 2 - 3)) c.Ring(p, 3.6f, 1.2f, PadGold);
                c.Text("VOXBRAIN 2", new Vector2(20, 0), 2, Print, upwards: true);
                return c;
            }));
            BoardHoles(k, Corners(l / 2 - 3, w / 2 - 3));
            k.Solid("Shield", "VOXL 2 shield", () => PartMeshes.Box(Mm(28, 3, 24), 1, .4f), M.Aluminium, Mm(-4, top, 0));
            var acc = k.Group(AccessoriesName);
            for (int i = 0; i < 5; i++)
                foreach (int side in new[] { -1, 1 })
                    k.Solid("Socket", "VOXL 2 socket", () => PartMeshes.Socket(8, 3.6f, 2.6f), M.Connector, Mm((i - 2) * 10.6f, top, side * (w / 2 - 2.2f)), parent: acc);
            UsbC(k, acc, Mm(l / 2 - 6, top + 1.6f, 6), Quaternion.Euler(0, 90, 0), 6.6f);
            k.Solid("PowerSocket", "VOXL 2 power socket", () => PartMeshes.Socket(9.6f, 6, 5), M.Connector, Mm(-l / 2 + 6, top, 0), Quaternion.Euler(0, 90, 0), acc);
            k.Solid("LedPower", "Small light", () => PartMeshes.Box(Mm(1.8f, .6f, 1), .1f, .1f), M.LedGreen, Mm(14, top, 9), parent: acc);
            Components(k, "VOXL 2", new Vector2(l - 8, w - 11), top, 46, 17, acc, (new Vector2(-4, 0), new Vector2(30, 26)), (new Vector2(20, 0), new Vector2(3, 20)), (new Vector2(-l / 2 + 6, 0), new Vector2(9, 12)), (new Vector2(l / 2 - 4, 6), new Vector2(12, 10)), (new Vector2(14, 9), new Vector2(3, 2)));
        }

        // ---- GNSS ----

        static void Gnss(Kit k, PartDefinitionData data)
        {
            // Holybro M10 GPS V2: Ø51 × 18.5 mm puck (catalog) on a folding mast (accessory, not measured).
            var d = data.dimensionsMm;
            float l = Dim(d.length, 51), w = Dim(d.width, 51), h = Dim(d.height, 18.5f), r = l / 2;
            const float mast = 110;
            bool round = Mathf.Abs(l - w) < 1;
            string receiver = data.id.Contains("m9n") ? "M9N" : "M10";
            if (round)
            {
                k.Solid("Puck", $"GNSS puck {l}x{h}", () => PartMeshes.Lathe(48, new Vector2(r * .78f, 0), new Vector2(r * .97f, h * .22f), new Vector2(r, h * .3f), new Vector2(r, h * .52f), new Vector2(r * .97f, h * .66f),
                    new Vector2(r * .84f, h * .84f), new Vector2(r * .6f, h * .95f), new Vector2(r * .52f, h * .96f)), M.PlasticDark, Mm(0, mast, 0));
                k.Solid("Top", $"GNSS top {l}x{h}", () => PartMeshes.Plate(PartMeshes.Circle(r * 1.1f, 40), h * .05f, .2f), M.PlasticDark, Mm(0, mast + h * .95f, 0));
            }
            else
            {
                k.Solid("Puck", $"GNSS box {l}x{w}x{h}", () => PartMeshes.Box(Mm(w, h, l), 3.4f, 1.6f), M.PlasticDark, Mm(0, mast, 0));
            }
            var acc = k.Group(AccessoriesName);
            // Printed arrow and name; the front of the arrow is +Z.
            k.Solid("Arrow", "GNSS arrow", () => PartMeshes.Plate(new[] { new Vector2(0, 4), new Vector2(-1.2f, -4), new Vector2(1.2f, -4) }, .2f), M.PlasticWhite, Mm(0, mast + h, 2), parent: acc);
            foreach (int side in new[] { -1, 1 })
                k.Solid(side < 0 ? "ArrowHeadL" : "ArrowHeadR", $"GNSS arrow head {side}", () => PartMeshes.Plate(side < 0
                    ? new[] { new Vector2(0, 3.5f), new Vector2(-3.4f, -3.5f), new Vector2(0, -1.6f) } : new[] { new Vector2(0, 3.5f), new Vector2(0, -1.6f), new Vector2(3.4f, -3.5f) }, .24f),
                    M.PlasticWhite, Mm(0, mast + h, 7), parent: acc);
            k.Solid("Name", "GNSS name plain back", () => PartMeshes.Box(Mm(13, .16f, 4.4f), 0, 0).MapTop(13, 4.4f), M.Printed("Gnss_" + receiver, () =>
            {
                var c = new PartCanvas(13, 4.4f, 256, 96, new Color(.15f, .16f, .18f));
                c.Text(receiver, Vector2.zero, 3, Print, .16f);
                return c;
            }), Mm(0, mast + h, -6.5f), parent: acc);
            float front = round ? r : l / 2;
            k.Solid("Led", "GNSS light", () => PartMeshes.Box(Mm(7, 2.4f, .6f), .2f, .1f), M.LedGreen, Mm(0, mast + h * .32f, -front), parent: acc);
            k.Solid("Holder", $"GNSS holder {l}", () => PartMeshes.Lathe(24, new Vector2(7, 0), new Vector2(8, 5), new Vector2(l * .3f, 8), new Vector2(l * .3f, 10.4f)), M.PlasticDark, Mm(0, mast - 10, 0), parent: acc);
            k.Solid("Mast", "GNSS mast", () => PartMeshes.Plate(PartMeshes.Circle(8, 20), mast - 42), M.CarbonWeave, Mm(0, 36, 0), parent: acc);
            // The folding joint: two cheeks, a bolt and a thumb screw.
            k.Solid("Hinge", "GNSS hinge", () =>
            {
                var b = PartMeshes.Lathe(20, new Vector2(6, 22), new Vector2(6, 34), new Vector2(5.4f, 36));
                b.Append(PartMeshes.Box(Mm(5, 18, 11), 1.5f, .6f), Mm(0, 12, 0));
                foreach (int side in new[] { -1, 1 }) b.Append(PartMeshes.Box(Mm(3, 14, 11), 1.2f, .5f), Mm(side * 4.4f, 4, 0));
                return b;
            }, M.AnodBlack, parent: acc);
            k.Solid("Bolt", "GNSS bolt", () => PartMeshes.Lathe(18, new Vector2(1.6f, 0), new Vector2(1.6f, 13), new Vector2(4.4f, 13), new Vector2(4.8f, 14), new Vector2(4.8f, 17), new Vector2(4.2f, 18)), M.AnodRed, Mm(-6.6f, 14, 0), Quaternion.Euler(0, 0, -90), acc);
            k.Solid("Base", "GNSS base", () => PartMeshes.Plate(PartMeshes.RoundedRect(32, 32, 8), 4, .8f, Corners(11, 11).Select(p => PartMeshes.Circle(3.2f, 12, p)).ToArray()), M.AnodBlack, parent: acc);
            Screws(k, 5, 3.6f, acc, Corners(11, 11));
            k.Solid("Cable", "GNSS cable", () => PartMeshes.Wire(2.2f, Mm(0, mast - 2, 9), Mm(2, mast - 16, 8), Mm(5, 70, 5.4f), Mm(5.6f, 40, 6.6f), Mm(9, 12, 11), Mm(12, 4.6f, 20)), M.WireBlack, parent: acc);
        }

        // ---- gimbal cameras ----

        static void GimbalCamera(Kit k, Dimensions d)
        {
            // SIYI A8 mini: 55 × 55 × 70 mm (catalog), mounted upside down under the airframe. Bigger gimbals
            // (ZR10, ZR30) get a bigger camera and yoke in the same envelope. Proportions are visual, not measured.
            float w = Dim(d.width, 55), h = Dim(d.height, 70);
            // Camera: as big as the width and height allow (40 mm on the A8 mini); the yoke arm beside it and a yaw
            // column above take the rest of the height.
            float camR = Mathf.Max(12, Mathf.Min(w * .4f, (h - 30) / 2));
            float armT = Mathf.Max(9, camR * .45f), depth = Mathf.Max(16, camR * .8f);
            camR = Mathf.Min(camR, (w - 2 - armT) / 2);
            float camX = -armT / 2, armX = camX + camR + armT / 2, camY = camR;
            float yawH = Mathf.Max(12, (h - 2 * camR) * .35f), yawD = Mathf.Max(30, camR * 1.2f);
            float topH = Mathf.Max(6, armT * .66f), armTop = h - 4 - yawH;
            string key = $"{w}x{h}";
            k.Solid("MountPlate", $"Gimbal plate {key}", () => PartMeshes.Plate(PartMeshes.RoundedRect(w, w, 7), 4, .6f, PartMeshes.Move(PartMeshes.RoundedRect(w * .5f, w * .12f, 2), new Vector2(0, w * .34f)),
                PartMeshes.Move(PartMeshes.RoundedRect(w * .5f, w * .12f, 2), new Vector2(0, -w * .34f))), M.AnodBlack, Mm(0, h - 4, 0));
            k.Solid("YawMotor", $"Gimbal yaw motor {key}", () => Drum(yawD, yawH), M.PlasticGraphite, Mm(0, armTop, 0));
            k.Solid("ArmTop", $"Gimbal arm top {key}", () => PartMeshes.Box(Mm(armX + armT, topH, depth), Mathf.Min(depth * .45f, 6), 1), M.PlasticGrey, Mm(armX / 2, armTop - topH, 0));
            k.Solid("Arm", $"Gimbal arm {key}", () => PartMeshes.Plate(PartMeshes.RoundedRect(armTop - camY + depth * .5f, depth, depth * .48f, 8), armT, 1), M.PlasticGrey,
                Mm(armX + armT / 2, (camY - depth * .5f + armTop) / 2, 0), Quaternion.Euler(0, 0, 90));
            // From inside the arm to the camera's flat end, which turns on it.
            k.Solid("PitchMotor", $"Gimbal pitch motor v2 {key}", () => Drum(Mathf.Max(24, camR * 1.2f), .08f * camR + .4f * armT + .2f), M.PlasticGraphite, Mm(armX - armT * .1f, camY, 0), Quaternion.Euler(0, 0, 90));
            // The camera is a short drum on the pitch axis with a flat face for the lens.
            k.Solid("Camera", $"Gimbal camera {key}", () => PartMeshes.Lathe(40, new Vector2(camR * .8f, -camR * .92f), new Vector2(camR * .95f, -camR * .78f), new Vector2(camR, -camR * .6f), new Vector2(camR, camR * .6f),
                new Vector2(camR * .95f, camR * .78f), new Vector2(camR * .8f, camR * .92f)), M.PlasticDark, Mm(camX, camY, 0), Quaternion.Euler(0, 0, 90));
            float lens = camR * .95f, lensL = Mathf.Max(7, camR * .42f);
            k.Solid("Face", $"Gimbal face {key}", () => PartMeshes.Box(Mm(camR * 1.5f, camR * .3f, camR * 1.3f), camR * .3f, camR * .05f), M.AnodBlack, Mm(camX, camY, -camR * .8f), Forward);
            Lens(k, null, "Lens", Mm(camX, camY, -camR * .95f), lens, lensL, Forward);
            var acc = k.Group(AccessoriesName);
            foreach (var p in Corners(w / 2 - 6, w / 2 - 6))
                k.Solid("Damper", "Gimbal damper", () => PartMeshes.Lathe(16, new Vector2(2.4f, 0), new Vector2(3.6f, .8f), new Vector2(4.2f, 3), new Vector2(3.6f, 5.2f), new Vector2(2.4f, 6)), M.Foam, Mm(p.x, h, p.y), parent: acc);
            k.Solid("Light", "Small light", () => PartMeshes.Box(Mm(1.8f, .6f, 1), .1f, .1f), M.LedGreen, Mm(armX + armT / 2, camY + depth * .2f, 0), Quaternion.Euler(0, 0, -90), acc);
            k.Solid("Cable", $"Gimbal cable {key}", () => PartMeshes.Wire(3, Mm(0, h - 6, yawD / 2 - 2), Mm(1, h - 8, yawD / 2 + 5), Mm(2, h - 3, yawD / 2 + 12), Mm(2, h + 2, yawD / 2 + 13)), M.WireBlack, parent: acc);
        }

        static PartMeshBuilder Drum(float diameter, float height)
        {
            float r = diameter / 2, e = Mathf.Min(1.4f, height * .2f);
            return PartMeshes.Lathe(36, new Vector2(r - e, 0), new Vector2(r, e), new Vector2(r, height * .45f), new Vector2(r - .6f, height * .47f), new Vector2(r - .6f, height * .55f), new Vector2(r, height * .57f), new Vector2(r, height - e), new Vector2(r - e, height));
        }

        // ---- LiDAR ----

        /// True for a 360° scanning LiDAR (mounted upside down below the body), false for a single-point rangefinder.
        internal static bool Is360Lidar(Dimensions d) => Dim(d.height, 65) >= 40;

        /// How a LiDAR turns on its under-body bracket: 360° domes upside down (cable rearward), rangefinders looking down.
        internal static Quaternion LidarTurn(Dimensions d) =>
            Is360Lidar(d) ? Quaternion.Euler(0, 0, 180) : Quaternion.Euler(-90, 0, 0);

        static void Lidar(Kit k, Dimensions d)
        {
            float w = Dim(d.width, 75), h = Dim(d.height, 65);
            if (!Is360Lidar(d)) { Rangefinder(k, d); return; }
            // Unitree 4D LiDAR L2: 75 × 75 × 65 mm; Livox Mid-360: 65 × 65 × 60 mm (catalog). TODO(human): the split
            // between housing and dome, and the colours, are by eye.
            bool livox = w < 70;
            float body = livox ? h * .52f : h * .58f, r = w * .43f;
            string key = $"{w}x{h}";
            k.Solid("Housing", $"LiDAR housing {key}", () => PartMeshes.Box(Mm(w, body, w), livox ? 9 : 6, livox ? 2.4f : 1.6f), livox ? M.PlasticGraphite : M.AnodBlack);
            k.Solid("Window", $"LiDAR dome {key}", () =>
            {
                const int steps = 12;
                var profile = Enumerable.Range(0, steps).Select(i => (float)i / (steps - 1) * Mathf.PI / 2 * .97f)
                    .Select(a => new Vector2(Mathf.Cos(a) * r, 2 + Mathf.Sin(a) / Mathf.Sin(Mathf.PI / 2 * .97f) * (h - body - 2))).Prepend(new Vector2(r, 0)).ToArray();
                return PartMeshes.Lathe(48, profile);
            }, M.Glass, Mm(0, body, 0));
            k.Solid("Ring", $"LiDAR ring {key}", () => PartMeshes.Lathe(48, new Vector2(r + 1.8f, 0), new Vector2(r + 1.8f, 1), new Vector2(r + .6f, 2)), livox ? M.Steel : M.Orange, Mm(0, body - .2f, 0));
            var acc = k.Group(AccessoriesName);
            // Cooling fins on the sides.
            k.Solid("Fins", $"LiDAR fins {key}", () =>
            {
                var b = new PartMeshBuilder();
                for (int side = 0; side < 4; side++)
                {
                    var turn = Quaternion.Euler(0, side * 90, 0);
                    if (side == 2) continue; // the front (-Z) carries the name
                    for (int i = 0; i < 6; i++) b.Append(PartMeshes.Box(Mm(w * .66f, 1.3f, 1.4f), .3f, .2f), turn * Mm(0, body * .2f + i * body * .115f, w / 2), turn);
                }
                return b;
            }, livox ? M.PlasticGraphite : M.AnodBlack, parent: acc);
            k.Solid("Badge", $"LiDAR badge plain {key}", () => PartMeshes.Box(Mm(30, .3f, 7), .6f, .05f).MapTop(30, 7), M.Printed(livox ? "LiVistaDome" : "OmniLidar", () =>
            {
                var c = new PartCanvas(30, 7, 512, 128, livox ? new Color(.2f, .21f, .225f) : new Color(.1f, .1f, .11f));
                c.Text(livox ? "DOME 360" : "OMNI 4D", Vector2.zero, 3.4f, Print, .16f);
                return c;
            }), Mm(0, body * .5f, -w / 2), Quaternion.LookRotation(Vector3.up, Vector3.back), acc);
            k.Solid("Connector", "M12 connector", () => PartMeshes.Lathe(20, new Vector2(6, 0), new Vector2(6, 3), new Vector2(5, 3.2f), new Vector2(5, 8), new Vector2(6.2f, 8.4f), new Vector2(6.2f, 15), new Vector2(3.4f, 17), new Vector2(3, 24)),
                M.Steel, Mm(0, 12, w / 2), Quaternion.Euler(90, 0, 0), acc);
            k.Solid("Cable", $"LiDAR cable {key}", () => PartMeshes.Wire(5, Mm(0, 12, w / 2 + 20), Mm(0, 11.4f, w / 2 + 30), Mm(0, 4, w / 2 + 45)), M.WireBlack, parent: acc);
        }

        // A single-point LiDAR rangefinder (TFmini-style): a small box with two lenses on its front (-Z).
        static void Rangefinder(Kit k, Dimensions d)
        {
            float l = Dim(d.length, 42), w = Dim(d.width, 15), h = Dim(d.height, 16);
            k.Solid("Body", $"Rangefinder {l}", () => PartMeshes.Box(Mm(l - 8, h, w), 1.6f, .8f), M.PlasticGraphite);
            k.Solid("Tabs", $"Rangefinder tabs {l}", () => PartMeshes.Plate(PartMeshes.RoundedRect(l, w * .7f, 3), 2, .3f, PartMeshes.Circle(3, 12, new Vector2(-l / 2 + 2.6f, 0)), PartMeshes.Circle(3, 12, new Vector2(l / 2 - 2.6f, 0))), M.PlasticGraphite);
            foreach (int s in new[] { -1, 1 })
            {
                k.Solid("Barrel", "Rangefinder barrel", () => PartMeshes.Lathe(28, new Vector2(6.4f, 0), new Vector2(6.4f, 1.6f), new Vector2(5.6f, 1.9f), new Vector2(5.3f, 1)), M.PlasticDark, Mm(s * 8, h / 2, -w / 2 + .2f), Forward);
                k.Solid("Lens", "Rangefinder lens", () => PartMeshes.Lathe(24, new Vector2(5.2f, .9f), new Vector2(4.4f, 1.5f), new Vector2(2.4f, 2), new Vector2(.4f, 2.1f)), M.LensGlass, Mm(s * 8, h / 2, -w / 2 + .2f), Forward);
            }
            var acc = k.Group(AccessoriesName);
            k.Solid("Socket", "FPV camera socket", () => PartMeshes.Box(Mm(7, 3, 3), .3f, .2f), M.Connector, Mm(0, h / 2 - 1.5f, w / 2 + 1), parent: acc);
            k.Solid("Cable", "Rangefinder cable side", () => PartMeshes.Wire(3, Mm(0, h / 2, w / 2 + 2), Mm(0, h / 2, w / 2 + 6), Mm(8, h / 2, w / 2 + 6), Mm(24, 3, w / 2 + 4)), M.WireBlack, parent: acc);
        }

        /// Everything that only holds a part up over the drone; a part on the shelf goes without it.
        internal const string RiserName = "Riser";

        const float HangerPlate = 1.5f;

        /// A thin carbon plate under the rails with a standoff down to each hole of a board that hangs on it, and the screws
        /// from below (mm, under parent, whose y = 0 is the underside of the rails).
        internal static void Hanger(Transform parent, Transform model)
        {
            var k = new Kit(parent);
            var hanger = k.Group(RiserName);
            model.localPosition += Vector3.down * HangerPlate;
            var holes = model.GetComponentsInChildren<ScrewHole>().Select(h => parent.InverseTransformPoint(h.transform.position)).ToArray();
            var box = new Bounds(holes[0], Vector3.zero);
            foreach (var h in holes) box.Encapsulate(h);
            // Wide enough for both rails, whatever the board.
            float halfX = Mathf.Max(38, box.extents.x + 4.5f + Mathf.Abs(box.center.x)), halfZ = box.extents.z + 4.5f, board = 1.2f;
            string key = $"{halfX:0.0}x{halfZ:0.0}";
            k.Solid("HangerPlate", "Hanger plate " + key, () => PartMeshes.Plate(PartMeshes.RoundedRect(2 * halfX, 2 * halfZ, 5), HangerPlate, .2f,
                new[] { -1, 1 }.Select(s => PartMeshes.Move(PartMeshes.RoundedRect(halfX * .7f, Mathf.Max(6, halfZ - 12), 4), new Vector2(s * halfX * .42f, 0))).ToArray()),
                M.CarbonWeave, Mm(0, -HangerPlate, box.center.z), parent: hanger);
            var screws = k.Group(FastenersName, parent: hanger);
            foreach (var h in holes)
            {
                float length = Mathf.Round((-HangerPlate - h.y - board) * 10) / 10;
                k.Solid("Standoff", $"Hanger standoff {length}", () => PartMeshes.Plate(PartMeshes.Circle(5, 6), length, .3f), M.Aluminium, Mm(h.x, -HangerPlate - length, h.z), parent: hanger);
                k.Solid("Screw", "Screw 5.5", () => Screw(5.5f), M.Steel, h, Quaternion.Euler(180, 0, 0), screws);
            }
        }

        /// The gimbal's upper damping plate: its dampers press on it from below and a clamp at each end of it closes round
        /// each rail (mm, under parent, whose y = 0 is the underside of the rails). The gimbal comes down by the plate.
        /// <paramref name="railFront"/> is where the rails end in front of the mount: the front clamps stay on them.
        internal static void GimbalHanger(Transform parent, Transform model, float railFront)
        {
            const float plate = 1.5f, clampDepth = 6, clampHalfHeight = 6.3f, railY = RailDiameter / 2;
            float under = railY - clampHalfHeight; // the clamps' underside, where the plate's top is
            var k = new Kit(parent);
            var hanger = k.Group(RiserName);
            var dampers = model.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Damper")
                .Select(f => WorldBounds(f.transform)).Select(b => (min: parent.InverseTransformPoint(b.min), max: parent.InverseTransformPoint(b.max))).ToArray();
            float reachX = dampers.Max(b => Mathf.Max(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x)));
            float reachZ = dampers.Max(b => Mathf.Max(Mathf.Abs(b.min.z), Mathf.Abs(b.max.z)));
            model.localPosition += Vector3.down * (dampers.Max(b => b.max.y) - (under - plate));
            float halfX = Mathf.Max(RailX + 8, reachX + 3), halfZ = Mathf.Max(20, reachZ + 4);
            string key = $"{halfX:0.0}x{halfZ:0.0}";
            k.Solid("HangerPlate", "Gimbal hanger plate " + key, () => PartMeshes.Plate(PartMeshes.RoundedRect(2 * halfX, 2 * halfZ, 6), plate, .2f,
                PartMeshes.Move(PartMeshes.RoundedRect(halfX * .6f, halfZ * .5f, 4), Vector2.zero)), M.CarbonWeave, Mm(0, under - plate, 0), parent: hanger);
            float front = Mathf.Max(-halfZ + clampDepth / 2 + 1, railFront + clampDepth / 2 + 3), rear = halfZ - clampDepth / 2 - 1;
            foreach (int side in new[] { -1, 1 })
                foreach (float z in new[] { front, rear })
                {
                    k.Solid("RailClamp", "LiDAR rail clamp 10", () => PartMeshes.Plate(PartMeshes.RoundedRect(16, 12.6f, 2.5f), clampDepth, .2f, PartMeshes.Circle(10, 20)),
                        M.AnodBlack, Mm(side * RailX, railY, z - clampDepth / 2), Quaternion.Euler(90, 0, 0), hanger);
                    k.Solid("Screw", "Screw 5", () => Screw(5), M.Steel, Mm(side * (RailX + 5.5f), under - plate, z), Quaternion.Euler(180, 0, 0), hanger);
                }
        }

        /// An under-body carbon bracket clamped to the rear ends of the payload rails, dropping a LiDAR clear of the
        /// companion bay and battery (mm, under parent, whose y = 0 is the underside of the rails).
        internal static void LidarBracket(Transform parent, Transform model, Dimensions d, float drop)
        {
            const float plateT = 3, railX = 30, railY = 5, armZ = 43, armDepth = 6;
            model.localPosition += Quaternion.Inverse(parent.localRotation) * (Vector3.down * drop);
            var k = new Kit(parent);
            // Undo the sensor's upside-down / downward rotation so the bracket aligns with the frame rails.
            var bracket = k.Group(RiserName, Quaternion.Inverse(parent.localRotation));
            bool dome = Is360Lidar(d);
            float rearZ = armZ + armDepth / 2;
            if (dome)
            {
                float frontZ = -39, plateL = rearZ - frontZ, plateZ = (frontZ + rearZ) / 2;
                k.Solid("BracketPlate", "LiDAR under bracket plate 80x85", () => PartMeshes.Plate(
                        PartMeshes.RoundedRect(80, plateL, 8), plateT, .3f,
                        PartMeshes.Move(PartMeshes.RoundedRect(28, 14, 5), new Vector2(0, -18)),
                        PartMeshes.Move(PartMeshes.RoundedRect(28, 14, 5), new Vector2(0, 18))),
                    M.CarbonWeave, Mm(0, -drop, plateZ), parent: bracket);
                float hole = Dim(d.width, 75) * .38f;
                Screws(k, 5, -drop + plateT, bracket, Corners(hole, hole));
            }
            else
            {
                float frontZ = -12, plateL = rearZ - frontZ, plateZ = (frontZ + rearZ) / 2;
                k.Solid("BracketPlate", "LiDAR under bracket plate 74x58", () => PartMeshes.Plate(
                        PartMeshes.RoundedRect(74, plateL, 6), plateT, .3f,
                        PartMeshes.Move(PartMeshes.RoundedRect(28, 18, 5), new Vector2(0, 8))),
                    M.CarbonWeave, Mm(0, -drop, plateZ), parent: bracket);
                // Vertical carbon flange behind the rangefinder's mounting tabs, holding its lenses straight down.
                var tabsBox = WorldBounds(model.Find("Tabs"));
                var tabMin = bracket.InverseTransformPoint(tabsBox.min);
                var tabMax = bracket.InverseTransformPoint(tabsBox.max);
                float tabH = Mathf.Round((-drop - tabMin.y) * 10) / 10;
                k.Solid("RangefinderTab", $"LiDAR rangefinder tab {tabH}", () => PartMeshes.Box(Mm(44, tabH, 2.5f), 1, .2f),
                    M.CarbonWeave, Mm(0, -drop - tabH, tabMax.z + 1.25f), parent: bracket);
                float screwY = (tabMin.y + tabMax.y) / 2, screwX = Dim(d.length, 42) / 2 - 2.6f;
                foreach (int s in new[] { -1, 1 })
                    k.Solid("Screw", "Screw 3.2", () => Screw(3.2f), M.Steel, Mm(s * screwX, screwY, tabMin.z), Forward, bracket);
            }
            foreach (int side in new[] { -1, 1 })
            {
                k.Solid("RailClamp", "LiDAR rail clamp 10", () => PartMeshes.Plate(PartMeshes.RoundedRect(16, 12.6f, 2.5f), armDepth, .2f, PartMeshes.Circle(10, 20)),
                    M.AnodBlack, Mm(side * railX, railY, armZ - armDepth / 2), Quaternion.Euler(90, 0, 0), bracket);
                k.Solid("BracketArm", $"LiDAR bracket arm {drop - plateT}", () => PartMeshes.Box(Mm(12, drop - plateT, armDepth), 1.5f, .3f),
                    M.AnodBlack, Mm(side * railX, -drop + plateT, armZ), parent: bracket);
                k.Solid("Screw", "Screw 5", () => Screw(5), M.Steel, Mm(side * railX, -drop, armZ), Quaternion.Euler(180, 0, 0), bracket);
            }
            k.Solid("BracketBrace", "LiDAR bracket brace", () => PartMeshes.Box(Mm(2 * railX, 6, 4), 1, .2f),
                M.AnodBlack, Mm(0, -16, armZ + 1), parent: bracket);
        }
    }
}
