using System.Collections.Generic;
using System.Linq;
using FlyZone.Hangar.Parts;
using FlyZone.Core;
using UnityEngine;

namespace FlyZone.EditorTools
{
    // The catalog's four flight controllers (#116), in millimetres, each from its maker's pictures. The front (the
    // arrow) is +Z, right is +X. Names on the cases are the in-game ones; port names are the real ones, because
    // learning where things plug in is the point.
    internal static partial class HangarPartModels
    {
        static readonly Color CaseBlack = new Color(.085f, .088f, .095f), Print = new Color(.86f, .87f, .88f),
            Recess = new Color(.02f, .02f, .022f);

        static void FlightController(Kit k, PartDefinitionData part)
        {
            switch (part.id)
            {
                case "holybro-pixhawk-6x": Pixhawk6X(k, part.dimensionsMm); break;
                case "speedybee-f7-v3": SpeedyBeeF7(k, part.dimensionsMm); break;
                case "ardupilot-apm-2-8": Apm28(k); break;
                default: Pixhawk6C(k, part.dimensionsMm); break;
            }
            // A board on the stack's bolts sits on its grommets; a cased controller goes on a vibration damper (#194).
            if (k.Root.GetComponentsInChildren<ScrewHole>(true).Length == 0) DamperUnder(k);
        }

        // ---- vibration damper (#194) ----
        // Not a catalog part: a generic anti-vibration plate as sold for Pixhawk-size controllers. Two glass-fibre plates
        // held apart by four silicone balls; the lower one is screwed to the frame, the controller sticks to the upper one
        // with a double-sided foam pad. The sizes follow the controller; they are typical, not a maker's drawing.
        internal const float DamperBall = 8, DamperPlate = 1.6f, DamperTape = 1;
        internal const float DamperHeight = DamperTape + 2 * DamperPlate + DamperBall;
        /// The lower plate is the same for every controller: its four screws sit beside the controller, where the frames
        /// have their holes for it (Plates), whatever the controller's size.
        internal const float DamperScrewX = 29, DamperScrewZ = 18;
        internal static Vector2[] DamperScrews => Corners(DamperScrewX, DamperScrewZ);

        // Under the controller just built: its case's footprint decides the plates' size.
        static void DamperUnder(Kit k)
        {
            var root = k.Root;
            var box = new Bounds();
            bool any = false;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!f.sharedMesh || f.name != "Body" && f.name != "Module") continue;
                var b = f.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = root.InverseTransformPoint(f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1))));
                    if (any) box.Encapsulate(corner);
                    else box = new Bounds(corner, Vector3.zero);
                    any = true;
                }
            }
            if (!any) return;
            var group = k.Group(DroneBuildView.DamperName);
            group.localPosition = new Vector3(box.center.x, box.min.y, box.center.z);
            Damper(k, group, Mathf.Round(box.size.x), Mathf.Round(box.size.z));
        }

        /// <summary>
        /// A vibration damper for a controller of this footprint (mm), its top at the group's y = 0: the foam pad, the plates,
        /// the balls, the four screws into the frame (with their holes) and the pad's peel-off liner (inactive until shown).
        /// </summary>
        static void Damper(Kit k, Transform group, float width, float length)
        {
            float tw = width - 4, tl = length - 8, bw = 2 * DamperScrewX + 10, bl = 2 * DamperScrewZ + 12;
            float topPlate = -DamperTape - DamperPlate, bottomTop = -DamperHeight + DamperPlate;
            var balls = Corners(tw / 2 - 6, DamperScrewZ - 3);
            var screws = DamperScrews;
            string size = $"{width:0}x{length:0}";
            k.Solid("UpperPlate", $"Damper upper plate {size} v2", () => PartMeshes.Plate(PartMeshes.RoundedRect(tw, tl, 3), DamperPlate, .25f,
                balls.Select(p => PartMeshes.Circle(4.6f, 16, p)).ToArray()), M.CarbonWeave, new Vector3(0, topPlate, 0), parent: group);
            k.Solid("LowerPlate", $"Damper lower plate {bw:0}x{bl:0}", () => PartMeshes.Plate(PartMeshes.RoundedRect(bw, bl, 3), DamperPlate, .25f,
                screws.Select(p => PartMeshes.Circle(3.2f, 14, p)).Concat(new[] { PartMeshes.RoundedRect(14, 16, 4) }).ToArray()),
                M.CarbonWeave, new Vector3(0, -DamperHeight, 0), parent: group);
            foreach (var p in balls)
            {
                k.Solid("Ball", "Damper ball", () => PartMeshes.Lathe(20, new Vector2(2.3f, 0), new Vector2(3.6f, .5f), new Vector2(4.6f, 2.4f),
                    new Vector2(4.6f, 5.6f), new Vector2(3.6f, 7.5f), new Vector2(2.3f, DamperBall)), M.DamperSilicone, new Vector3(p.x, bottomTop, p.y), parent: group);
                // The ball's neck comes through the upper plate and holds it with a lip.
                k.Solid("Lip", "Damper lip", () => PartMeshes.Lathe(16, new Vector2(2.3f, 0), new Vector2(2.9f, .1f), new Vector2(2.8f, .7f), new Vector2(1.6f, .8f)),
                    M.DamperSilicone, new Vector3(p.x, -DamperTape, p.y), parent: group);
            }
            k.Solid("Tape", "Damper tape " + size, () => PartMeshes.Box(new Vector3(tw - 24, DamperTape, tl - 22), 1, .2f), M.TapeFoam,
                new Vector3(0, -DamperTape, 0), parent: group);
            var liner = k.Group(DroneBuildView.LinerName, parent: group);
            k.Solid("Film", "Damper liner " + size, () =>
            {
                var b = PartMeshes.Plate(PartMeshes.RoundedRect(tw - 23, tl - 21, 1), .15f);
                // A tab at the front right corner to peel it by.
                b.Append(PartMeshes.Plate(PartMeshes.RoundedRect(6, 5, 1), .15f), new Vector3((tw - 23) / 2 - 3, 0, (tl - 21) / 2 + 2));
                return b;
            }, M.TapeLiner, Vector3.zero, parent: liner);
            liner.gameObject.SetActive(false);
            var held = k.Group(FastenersName, parent: group);
            foreach (var p in screws)
            {
                k.Hole("Hole", new Vector3(p.x, bottomTop, p.y), Quaternion.identity, group);
                k.Solid("Screw", "Screw 5.5", () => Screw(5.5f), M.Steel, new Vector3(p.x, bottomTop, p.y), parent: held);
            }
        }

        /// <summary>An open box of spare dampers, new in their liners, for the workbench (mm, its floor at y = 0).</summary>
        internal static void DamperBox(Transform parent)
        {
            var k = new Kit(parent);
            float w = 150, d = 110, h = 34, wall = 1.5f;
            k.Solid("Floor", "Damper box floor", () => PartMeshes.Box(new Vector3(w, wall, d), 2, .2f), M.Cardboard, parent: parent);
            foreach (int s in new[] { -1, 1 })
            {
                k.Solid("Side", "Damper box side", () => PartMeshes.Box(new Vector3(wall, h, d), 0, .2f), M.Cardboard, new Vector3(s * (w - wall) / 2, 0, 0), parent: parent);
                k.Solid("End", "Damper box end", () => PartMeshes.Box(new Vector3(w, h, wall), 0, .2f), M.Cardboard, new Vector3(0, 0, s * (d - wall) / 2), parent: parent);
            }
            for (int i = 0; i < 2; i++)
            {
                var one = k.Group("Damper", parent: parent);
                one.localPosition = new Vector3(i == 0 ? -34 : 34, wall + DamperHeight, i == 0 ? -4 : 6);
                one.localRotation = Quaternion.Euler(0, i == 0 ? 6 : -9, 0);
                Damper(k, one, 44, 84.8f);
                one.Find(DroneBuildView.LinerName).gameObject.SetActive(true);
                foreach (var hole in one.GetComponentsInChildren<ScrewHole>(true)) Object.DestroyImmediate(hole.gameObject);
                Object.DestroyImmediate(one.Find(FastenersName).gameObject);
            }
        }

        // One top-entry socket: name, centre (x right, z forward), contacts.
        readonly struct Port
        {
            public readonly string Name;
            public readonly Vector2 At;
            public readonly int Pins;
            public readonly Vector2 Size; // the housing
            public Port(string name, float x, float z, int pins, float pitch = 1.25f, float depth = 4.4f)
            {
                Name = name;
                At = new Vector2(x, z);
                Pins = pins;
                Size = new Vector2(pins * pitch + 3.1f, depth);
            }
        }

        /// The ports' housings and contacts as two meshes: cream plastic and tin.
        static void Sockets(Kit k, string key, Port[] ports, float y, float height, Transform parent)
        {
            k.Solid("Sockets", key + " sockets", () =>
            {
                var b = new PartMeshBuilder();
                foreach (var p in ports) b.Append(PartMeshes.Socket(p.Size.x, p.Size.y, height), new Vector3(p.At.x, y, p.At.y));
                return b;
            }, M.Connector, parent: parent);
            k.Solid("Contacts", key + " contacts", () =>
            {
                var b = new PartMeshBuilder();
                foreach (var p in ports)
                {
                    float pitch = (p.Size.x - 3.1f) / p.Pins;
                    for (int i = 0; i < p.Pins; i++)
                        b.Append(PartMeshes.Box(new Vector3(.35f, height * .55f, 1.5f), 0, 0),
                            new Vector3(p.At.x + (i - (p.Pins - 1) / 2f) * pitch, y + height * .15f, p.At.y + .35f));
                }
                return b;
            }, M.Aluminium, parent: parent);
        }

        static void PaintPorts(PartCanvas c, IEnumerable<Port> ports, float size = 1.3f)
        {
            foreach (var p in ports)
            {
                c.Rect(p.At, p.Size + Vector2.one * .7f, Recess, .4f);
                c.Text(p.Name, p.At + Vector2.up * (p.Size.y / 2 + .55f + size / 2), size, Print, .14f, maxWidth: p.Size.x + 1.6f);
            }
        }

        static void PaintArrow(PartCanvas c, Vector2 at, float length)
        {
            float w = length * .24f;
            c.Polygon(Print, at + new Vector2(0, length * .6f), at + new Vector2(-w, -length * .4f), at + new Vector2(0, -length * .27f), at + new Vector2(w, -length * .4f));
        }

        static void Screws(Kit k, float diameter, float y, Transform parent, params Vector2[] at)
        {
            foreach (var p in at)
                k.Solid("Screw", $"Screw {diameter}", () => Screw(diameter), M.Aluminium, new Vector3(p.x, y, p.y), parent: parent);
        }

        /// A button-head screw with a hexagon socket, its underside at y = 0.
        static PartMeshBuilder Screw(float d)
        {
            float h = d * .3f;
            var hex = PartMeshes.Circle(d * .46f, 6);
            var b = PartMeshes.Plate(PartMeshes.Circle(d, 18), h, h * .45f, hex);
            b.Append(PartMeshes.Plate(hex, h * .25f), Vector3.zero);
            return b;
        }

        static Vector2[] Corners(float x, float z) => new[] { new Vector2(-x, -z), new Vector2(x, -z), new Vector2(-x, z), new Vector2(x, z) };

        // ---- Pixhawk 6C ----
        // Sizes from Holybro's dimension drawing (docs.holybro.com/autopilot/pixhawk-6c/dimensions): 44 × 84.8 mm,
        // 12.4 mm high at the front and 10.4 mm at the ports, screws 32 × 60 mm apart, status lights 4 mm apart.
        // Port places are read off the same page's pinout drawing.
        internal static readonly string[] Pixhawk6CPorts =
        {
            "POWER1", "DSM", "USB", "POWER2", "GPS2", "CAN1", "GPS1", "SBUS OUT", "CAN2", "TELEM1", "TELEM2", "TELEM3",
            "PPM/SBUS RC", "I2C", "FMU PWM OUT", "I/O PWM OUT",
        };

        static void Pixhawk6C(Kit k, Dimensions d)
        {
            float l = Dim(d.length, 84.8f), w = Dim(d.width, 44), h = Dim(d.height, 12.4f), deck = h - 2;
            var ports = new[]
            {
                new Port("POWER1", -13.3f, 0, 6), new Port("DSM", 1.3f, 0, 3, 1.5f), new Port("USB", 14.6f, 0, 4),
                new Port("POWER2", -13.3f, -7.4f, 6), new Port("GPS2", 1.3f, -7.4f, 6), new Port("CAN1", 14.6f, -7.4f, 4),
                new Port("GPS1", -10.8f, -14.8f, 10), new Port("SBUS OUT", 3.7f, -14.8f, 3), new Port("CAN2", 14.6f, -14.8f, 4),
                new Port("TELEM1", -13.3f, -22.2f, 6), new Port("TELEM2", 0, -22.2f, 6), new Port("TELEM3", 13.3f, -22.2f, 6),
                new Port("PPM/SBUS RC", -6.4f, -29.5f, 5), new Port("I2C", 7, -29.5f, 4),
                new Port("FMU PWM OUT", -10.8f, -36.9f, 10), new Port("I/O PWM OUT", 10.8f, -36.9f, 10),
            };
            // The drawing's port rows start 40 mm behind the front edge.
            k.Solid("Body", "Pixhawk 6C case plain back", () => PartMeshes.Case(w, l, 2, 1,
                    new Vector2(-l / 2, deck), new Vector2(4.4f, deck), new Vector2(6, deck + .3f), new Vector2(9.2f, h - .3f), new Vector2(11, h), new Vector2(l / 2, h))
                .MapTop(w, l), M.Printed("PixelFalcon6C", () =>
            {
                var c = new PartCanvas(w, l, 1024, 2048, CaseBlack);
                PaintPorts(c, ports);
                PaintArrow(c, new Vector2(0, 33), 9);
                c.Text("PIXELFALCON 6C", new Vector2(0, 17.4f), 2, Print, .16f);
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * 16;
                    for (int i = 0; i < 3; i++)
                    {
                        c.Text(new[] { "PWR", "B/E", "ACT" }[i], new Vector2(x, 27.9f - 4 * i), 1, Print);
                        c.Dot(new Vector2(x, 26 - 4 * i), 1.3f, new Color(.3f, .31f, .32f));
                    }
                    float bar = x + side * 2.9f;
                    c.Line(new Vector2(bar, 27), new Vector2(bar, 24.6f), .18f, Print);
                    c.Line(new Vector2(bar, 19.5f), new Vector2(bar, 17), .18f, Print);
                    c.Line(new Vector2(bar, 27), new Vector2(bar - side * 1.1f, 27), .18f, Print);
                    c.Line(new Vector2(bar, 17), new Vector2(bar - side * 1.1f, 17), .18f, Print);
                    c.Text(side < 0 ? "I/O" : "FMU", new Vector2(bar, 22), 1.1f, Print, upwards: true);
                    foreach (float z in new[] { -28.7f, 31.3f }) c.Ring(new Vector2(x, z), 4.3f, .5f, Recess);
                }
                return c;
            }));
            var acc = k.Group(AccessoriesName);
            Sockets(k, "Pixhawk 6C", ports, deck - .4f, 1, acc);
            Screws(k, 4, h - .3f, acc, new Vector2(-16, 31.3f), new Vector2(16, 31.3f));
            Screws(k, 4, deck - .3f, acc, new Vector2(-16, -28.7f), new Vector2(16, -28.7f));
            for (int i = 0; i < 3; i++)
                foreach (int side in new[] { -1, 1 })
                    k.Solid("Led", "Status light", () => PartMeshes.Plate(PartMeshes.Circle(1.1f, 12), .25f, .1f), i == 0 ? M.LedGreen : M.Shadow,
                        new Vector3(side * 16, h - .02f, 26 - 4 * i), parent: acc);
            // Debug sockets on both long sides, USB-C on the right, the SD card slot in the rear wall.
            SideSocket(k, acc, "FmuDebug", new Vector3(-w / 2, 3.2f, l / 2 - 19.9f), 14.2f, 3.4f, left: true);
            SideSocket(k, acc, "IoDebug", new Vector3(w / 2, 3.2f, l / 2 - 19.9f), 14.2f, 3.4f, left: false);
            UsbC(k, acc, new Vector3(w / 2 - .2f, 3.2f, -l / 2 + 43.4f), Quaternion.Euler(0, 90, 0), 1);
            k.Solid("SdSlot", "SD slot", () => PartMeshes.Box(new Vector3(11.9f, 2.2f, .3f), 0, 0), M.Shadow, new Vector3(-.15f, 3, -l / 2), parent: acc);
            k.Solid("SdCard", "SD card", () => PartMeshes.Box(new Vector3(11, 1, .5f), 0, .1f), M.PlasticDark, new Vector3(-.15f, 3.5f, -l / 2 - .1f), parent: acc);
            k.Solid("Grooves", "Pixhawk 6C grooves", () =>
            {
                var b = new PartMeshBuilder();
                foreach (int side in new[] { -1, 1 })
                    foreach (float z in new[] { 31.4f, 26, 22, 18, -17.6f, -23, -28.6f })
                        b.Append(PartMeshes.Box(new Vector3(.6f, 3.2f, 1.1f), 0, 0), new Vector3(side * (w / 2 - .22f), (z > 0 ? h : deck) - 4.6f, z));
                return b;
            }, M.Shadow, parent: acc);
        }

        static void SideSocket(Kit k, Transform parent, string name, Vector3 at, float length, float height, bool left)
        {
            // A side-entry socket is a top-entry one lying on its back: its opening looks out of the wall.
            k.Solid(name, $"Side socket {length}", () => PartMeshes.Socket(length, height, .8f, .5f), M.PlasticDark, at,
                Quaternion.LookRotation(Vector3.up, left ? Vector3.left : Vector3.right), parent);
        }

        /// A USB-C receptacle whose opening looks along +Z of its rotation.
        static void UsbC(Kit k, Transform parent, Vector3 at, Quaternion turn, float depth) =>
            k.Solid("UsbC", $"USB-C {depth}", () =>
            {
                var b = PartMeshes.Plate(PartMeshes.RoundedRect(9, 3.2f, 1.5f), depth, .1f, PartMeshes.RoundedRect(8.2f, 2.4f, 1.1f));
                b.Append(PartMeshes.Box(new Vector3(6.6f, depth * .8f, .7f), 0, 0), Vector3.zero);
                b.Append(PartMeshes.Plate(PartMeshes.RoundedRect(8.4f, 2.6f, 1.2f), depth * .1f), Vector3.zero);
                return b;
            }, M.Aluminium, at, turn * Quaternion.Euler(90, 0, 0), parent);

        // ---- Pixhawk 6X on its standard baseboard ----
        // 103.4 × 52.4 × 16.7 mm baseboard with a 38.8 × 31.8 mm flight controller module (docs.px4.io/main/en/flight_controller/pixhawk6x.html).
        // TODO(human): the heights of the deck, the module and the rear block, and the port places, are read off the product picture.
        static void Pixhawk6X(Kit k, Dimensions d)
        {
            float l = Dim(d.length, 103.4f), w = Dim(d.width, 52.4f), h = Dim(d.height, 16.7f), deck = 8.6f, rear = 12;
            var ports = new[]
            {
                new Port("CAN1", -19, 45.4f, 4), new Port("TELEM3", -6.8f, 45.4f, 6), new Port("TELEM2", 6.4f, 45.4f, 6), new Port("TELEM1", 19, 45.4f, 6),
                new Port("CAN2", -19, 38.4f, 4), new Port("GPS2", -6.8f, 38.4f, 6), new Port("UART4/I2C", 6.4f, 38.4f, 6), new Port("DSM RC", 19, 38.4f, 3, 1.5f),
                new Port("GPS1", -8, 31.4f, 10), new Port("AD/IO", 9, 31.4f, 8),
                new Port("ETH", -19, 24.4f, 4), new Port("I2C", -9, 24.4f, 4), new Port("SPI", 4.6f, 24.4f, 11), new Port("USB", 19.4f, 24.4f, 4),
            };
            var power = new[] { new Port("POWER2", -9.5f, -32, 6, 1.9f, 8), new Port("POWER1", 9.5f, -32, 6, 1.9f, 8) };
            const float bayDepth = 4.2f;
            var rearBay = new Rect(-20.8f, 1.6f, 43.6f, 8);
            k.Solid("Body", "Pixhawk 6X baseboard recessed", () => PartMeshes.Case(w, l, 2.5f, 1, rearBay, bayDepth,
                    new Vector2(-l / 2, rear), new Vector2(-28.5f, rear), new Vector2(-26.5f, deck), new Vector2(l / 2, deck)).MapTop(w, l, deck - 1.5f),
                M.Printed("PixelFalcon6X", () =>
                {
                    var c = new PartCanvas(w, l, 1024, 2048, CaseBlack);
                    PaintPorts(c, ports);
                    foreach (var p in power)
                    {
                        c.Rect(p.At, p.Size + Vector2.one * .7f, Recess, .4f);
                        c.Text(p.Name, p.At - Vector2.up * 6, 1.5f, Print);
                    }
                    c.Text("FMU PWM OUT", new Vector2(-8, -42.5f), 1.4f, Print);
                    c.Text("I/O PWM OUT", new Vector2(13, -42.5f), 1.4f, Print);
                    for (int i = 0; i < 16; i++) c.Text((8 - i % 8).ToString(), new Vector2(-17 + i * 2.54f + (i > 7 ? .7f : 0), -46.5f), 1.4f, Print);
                    c.Text("RC", new Vector2(-22, -44), 1.3f, Print, upwards: true);
                    for (int i = 0; i < 3; i++)
                    {
                        c.Text(new[] { "ACT", "B/E", "PWR" }[i], new Vector2(20.6f, 4 - 5 * i), 1.1f, Print);
                        c.Rect(new Vector2(23.8f, 4 - 5 * i), new Vector2(.9f, 1.8f), new Color(.3f, .31f, .32f));
                    }
                    return c;
                }));
            // The module stands on the deck; its picture shows vents at both ends.
            k.Solid("Module", "Pixhawk 6X module plain back", () => PartMeshes.Box(new Vector3(31.8f, h - deck, 38.8f), 2, .8f).MapTop(31.8f, 38.8f),
                M.Printed("PixelFalcon6XModule", () =>
                {
                    var c = new PartCanvas(31.8f, 38.8f, 512, 512, CaseBlack * 1.15f);
                    PaintArrow(c, new Vector2(0, 7), 9);
                    c.Text("PIXELFALCON 6X", new Vector2(0, -7.5f), 1.8f, Print, .17f);
                    for (int i = 0; i < 8; i++)
                        foreach (int end in new[] { -1, 1 })
                            c.Rect(new Vector2((i - 3.5f) * 2.1f, end * 16), new Vector2(.9f, 3.4f), Recess, .4f);
                    return c;
                }), new Vector3(-1.5f, deck, -5.6f));
            var acc = k.Group(AccessoriesName);
            Sockets(k, "Pixhawk 6X", ports, deck - .4f, 1, acc);
            Sockets(k, "Pixhawk 6X power", power, rear - .4f, 1.6f, acc);
            Screws(k, 3.6f, h - .25f, acc, Corners(13.2f, 16.6f).Select(p => p + new Vector2(-1.5f, -5.6f)).ToArray());
            Screws(k, 3.6f, deck - .25f, acc, new Vector2(-22.6f, 31.4f), new Vector2(22.6f, 31.4f));
            Screws(k, 3.6f, rear - .25f, acc, new Vector2(-22.4f, -32), new Vector2(22.4f, -32));
            for (int i = 0; i < 3; i++)
                k.Solid("Led", "Status bar", () => PartMeshes.Box(new Vector3(.9f, .2f, 1.8f), 0, 0), i == 2 ? M.LedGreen : M.Shadow, new Vector3(23.8f, deck, 4 - 5 * i), parent: acc);
            // Three rows of servo pins recessed inside the rear bay of the case, on a black header block.
            var bayBack = new Vector3(1, 5.6f, -l / 2 + bayDepth);
            var rearTurn = Quaternion.Euler(-90, 0, 0);
            k.Solid("ServoHousing", "Pixhawk 6X servo housing", () => PartMeshes.Box(new Vector3(43.2f, 1.4f, 7.6f), .15f, .1f), M.PcbBlack, bayBack, rearTurn, acc);
            k.Solid("ServoPins", "Pixhawk 6X recessed servo pins", () => PinGrid(17, 3, 2.54f, 3.4f), M.Gold, bayBack, rearTurn, acc);
            UsbC(k, acc, new Vector3(w / 2 - .2f, 4.3f, 14), Quaternion.Euler(0, 90, 0), 1);
        }

        /// Square pins standing on y = 0, centred: columns along x, rows along z.
        static PartMeshBuilder PinGrid(int columns, int rows, float pitch, float length)
        {
            var b = new PartMeshBuilder();
            for (int x = 0; x < columns; x++)
            for (int z = 0; z < rows; z++)
                b.Append(PartMeshes.Box(new Vector3(.64f, length, .64f), 0, 0), new Vector3((x - (columns - 1) / 2f) * pitch, 0, (z - (rows - 1) / 2f) * pitch));
            return b;
        }

        // ---- circuit boards ----

        /// Small components scattered over a board, clear of the given (centre, size) areas: two meshes, dark and tan.
        static void Components(Kit k, string key, Vector2 board, float y, int count, int seed, Transform parent, params (Vector2 at, Vector2 size)[] keepClear)
        {
            var placed = new List<(Vector2 at, Vector2 size, bool tan)>();
            var random = new System.Random(seed);
            float Next(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            for (int tries = 0; tries < count * 30 && placed.Count < count; tries++)
            {
                bool turned = random.Next(2) == 0, wide = random.Next(6) == 0;
                var size = wide ? new Vector2(2, 1.25f) : new Vector2(1, .55f);
                if (turned) size = new Vector2(size.y, size.x);
                var at = new Vector2(Next(-1, 1) * (board.x / 2 - 1.5f), Next(-1, 1) * (board.y / 2 - 1.5f));
                bool Hits(Vector2 o, Vector2 s) => Mathf.Abs(at.x - o.x) < (size.x + s.x) / 2 + .35f && Mathf.Abs(at.y - o.y) < (size.y + s.y) / 2 + .35f;
                if (keepClear.Any(r => Hits(r.at, r.size)) || placed.Any(r => Hits(r.at, r.size))) continue;
                placed.Add((at, size, random.Next(3) > 0));
            }
            foreach (bool tan in new[] { true, false })
                k.Solid(tan ? "Capacitors" : "Resistors", $"{key} {(tan ? "capacitors" : "resistors")}", () =>
                {
                    var b = new PartMeshBuilder();
                    foreach (var p in placed.Where(p => p.tan == tan))
                        b.Append(PartMeshes.Box(new Vector3(p.size.x, tan ? .7f : .4f, p.size.y), 0, .05f), new Vector3(p.at.x, y, p.at.y));
                    return b;
                }, tan ? M.Ceramic : M.PlasticDark, parent: parent);
        }

        /// A chip with legs on four sides (QFP), or without legs (QFN) when legs is 0.
        static void Chip(Kit k, Transform parent, string key, Vector3 at, Vector2 size, float height, int legs = 0)
        {
            k.Solid("Chip", $"Chip {size.x}x{size.y}x{height}", () => PartMeshes.Box(new Vector3(size.x, height, size.y), .2f, .12f), M.Chip, at, parent: parent);
            if (legs == 0) return;
            k.Solid("ChipLegs", key + " legs", () =>
            {
                var b = new PartMeshBuilder();
                for (int side = 0; side < 4; side++)
                {
                    var turn = Quaternion.Euler(0, side * 90, 0);
                    float along = side % 2 == 0 ? size.x : size.y, across = side % 2 == 0 ? size.y : size.x;
                    for (int i = 0; i < legs; i++)
                        b.Append(PartMeshes.Box(new Vector3(along / legs * .45f, .25f, 1.3f), 0, 0), turn * new Vector3((i - (legs - 1) / 2f) * along * .92f / legs, 0, across / 2 + .5f), turn);
                }
                return b;
            }, M.Aluminium, at, parent: parent);
        }

        /// Copper lines that run at 45 and 90 degrees, a shade lighter than the board's lacquer.
        static void PaintTraces(PartCanvas c, Vector2 size, Color color, int count, int seed)
        {
            var random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                var p = new Vector2(((float)random.NextDouble() - .5f) * size.x, ((float)random.NextDouble() - .5f) * size.y);
                int heading = random.Next(8);
                for (int s = 0; s < 4; s++)
                {
                    float a = heading * Mathf.PI / 4, reach = 1.5f + (float)random.NextDouble() * 6;
                    var q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * reach;
                    c.Line(p, q, .22f, color);
                    p = q;
                    heading += random.Next(3) - 1;
                }
                c.Dot(p, .6f, color);
            }
        }

        static void PaintPads(PartCanvas c, Vector2 first, Vector2 step, int count, Vector2 size)
        {
            for (int i = 0; i < count; i++) c.Rect(first + step * i, size, PadGold, .15f);
        }

        static readonly Color PadGold = new Color(.83f, .66f, .28f);

        // ---- SpeedyBee F7 V3 ----
        // 41 × 38 × 8.1 mm, 30.5 × 30.5 mm mounting holes of 4 mm (the maker's specification table). The places of chips
        // and pads follow the product picture.
        static void SpeedyBeeF7(Kit k, Dimensions d)
        {
            float l = Dim(d.length, 41), w = Dim(d.width, 38), h = Dim(d.height, 8.1f), board = 2.4f, top = board + 1.6f;
            const float hole = 15.25f;
            k.Solid("Body", "F7 board plain back", () => PartMeshes.Plate(StackBoardOutline(w, l), 1.6f, 0, Corners(hole, hole).Select(p => PartMeshes.Circle(4, 16, p)).ToArray()).MapTop(w, l),
                M.Printed("SwiftWaspF7", () =>
                {
                    var c = new PartCanvas(w, l, 1024, 1024, new Color(.035f, .037f, .042f));
                    PaintTraces(c, new Vector2(w, l), new Color(.075f, .08f, .09f), 90, 7);
                    foreach (var p in Corners(hole, hole)) c.Ring(p, 5.4f, 1.3f, PadGold);
                    foreach (int end in new[] { -1, 1 })
                    {
                        PaintPads(c, new Vector2(-10.2f, end * 18.6f), new Vector2(2.04f, 0), 11, new Vector2(1.3f, 2));
                        PaintPads(c, new Vector2(-9.2f, end * 14.4f), new Vector2(2.04f, 0), 10, new Vector2(1.3f, 1.3f));
                    }
                    string[] upper = { "5V", "G", "CAM", "CC", "RS", "3V3", "G", "4V5", "R2", "T2", "G" }, lower = { "SDA", "SCL", "5V", "G", "LED", "5V", "BAT", "G", "5V", "BZ+", "BZ-" };
                    for (int i = 0; i < 11; i++)
                    {
                        c.Text(upper[i], new Vector2(-10.2f + i * 2.04f, 16.5f), .8f, Print, maxWidth: 1.8f);
                        c.Text(lower[i], new Vector2(-10.2f + i * 2.04f, -16.5f), .8f, Print, maxWidth: 1.8f);
                    }
                    PaintArrow(c, new Vector2(-1, -8.4f), 3);
                    c.Text("F7 V3", new Vector2(-1, -12), 1.5f, Print);
                    c.Text("SWIFTWASP", new Vector2(-13.8f, 2), 1.5f, Print, upwards: true);
                    c.Text("BOOT", new Vector2(-13.6f, -7.5f), .9f, Print, upwards: true);
                    return c;
                }), new Vector3(0, board, 0));
            // Envelope: the USB plug on top, the shrouded JST sockets for the ESC and the air unit underneath.
            var bottomSockets = new[] { (z: 0f, width: 13f, pins: 8), (z: -13f, width: 9f, pins: 6), (z: 13f, width: 9f, pins: 6) };
            k.Solid("BottomSockets", "F7 shrouded bottom sockets", () =>
            {
                var b = new PartMeshBuilder();
                var flip = Quaternion.Euler(180, 0, 0);
                foreach (var s in bottomSockets)
                    b.Append(PartMeshes.Socket(s.width, 5, board, .6f), new Vector3(0, board, s.z), flip);
                return b;
            }, M.Connector);
            float usbDepth = 7.3f;
            UsbC(k, null, new Vector3(w / 2 - usbDepth + .6f, top + 1.7f, 7.5f), Quaternion.Euler(0, 90, 0), usbDepth);
            k.Solid("Tallest", "F7 inductor", () => PartMeshes.Box(new Vector3(4.2f, h - top, 4.2f), .6f, .3f), M.PlasticGraphite, new Vector3(-10.4f, top, -5.2f));
            var acc = k.Group(AccessoriesName);
            k.Solid("BottomContacts", "F7 bottom contacts", () =>
            {
                var b = new PartMeshBuilder();
                var flip = Quaternion.Euler(180, 0, 0);
                foreach (var s in bottomSockets)
                    for (int i = 0; i < s.pins; i++)
                        b.Append(PartMeshes.Box(new Vector3(.35f, board * .5f, 1.4f), 0, 0),
                            new Vector3((i - (s.pins - 1) / 2f) * 1f, board * .85f, s.z), flip);
                return b;
            }, M.Aluminium, parent: acc);
            Chip(k, acc, "F7 processor", new Vector3(-3, top, 4.6f), new Vector2(10, 10), 1.3f, 16);
            Chip(k, acc, "F7 gyro", new Vector3(6, top, -5), new Vector2(6.4f, 6.4f), .9f);
            Chip(k, acc, "F7 flash", new Vector3(5.6f, top, 4), new Vector2(2.6f, 3), .9f);
            Chip(k, acc, "F7 regulator", new Vector3(-4, top, -5.4f), new Vector2(2.4f, 2.4f), .8f);
            k.Solid("Crystal", "Crystal", () => PartMeshes.Box(new Vector3(1.6f, .9f, 3.2f), .4f, .2f), M.Aluminium, new Vector3(-10.5f, top, 4), parent: acc);
            k.Solid("Barometer", "Crystal", null, M.Aluminium, new Vector3(5.6f, top, 8.5f), parent: acc);
            k.Solid("Button", "Boot button", () => PartMeshes.Box(new Vector3(2.4f, 1.8f, 3.6f), .2f, .2f), M.PlasticWhite, new Vector3(-w / 2 + 2, top, -7), parent: acc);
            for (int i = 0; i < 4; i++)
                k.Solid("BatteryLight", "Small light", () => PartMeshes.Box(new Vector3(1.8f, .6f, 1), .1f, .1f), i < 3 ? M.LedGreen : M.PlasticWhite, new Vector3(-w / 2 + 2.2f, top, 9 - i * 2.2f), parent: acc);
            k.Solid("PowerLight", "Small light", null, M.LedRed, new Vector3(w / 2 - 2.6f, top, -6.6f), parent: acc);
            k.Solid("Fuse", "F7 fuse", () => PartMeshes.Box(new Vector3(2.6f, 1.4f, 4.4f), .2f, .2f), M.Strap, new Vector3(w / 2 - 2.6f, top, -2.4f), parent: acc);
            Components(k, "F7", new Vector2(w - 6, l - 14), top, 70, 3, acc,
                (new Vector2(-3, 4.6f), new Vector2(13.4f, 13.4f)), (new Vector2(6, -5), new Vector2(7, 7)), (new Vector2(5.6f, 4), new Vector2(3.2f, 3.6f)), (new Vector2(-4, -5.4f), new Vector2(3, 3)),
                (new Vector2(-10.4f, -5.2f), new Vector2(5, 5)), (new Vector2(-10.5f, 4), new Vector2(2, 4)), (new Vector2(5.6f, 8.5f), new Vector2(2, 4)), (new Vector2(w / 2 - 3.6f, 7.5f), new Vector2(8.4f, 10)),
                (new Vector2(-1, -8.4f), new Vector2(4, 5)), (new Vector2(-1, -12), new Vector2(9, 3)), (new Vector2(-13.8f, 0), new Vector2(3, 24)), (new Vector2(w / 2 - 2.6f, -4), new Vector2(4, 8)));
            StackStandoffs(k, acc, h, hole);
        }

        // A 30.5 mm stack board: corner ears around the holes, waisted sides.
        static Vector2[] StackBoardOutline(float w, float l)
        {
            const float ear = 10, waist = 1.6f;
            float x = w / 2, z = l / 2;
            Vector2[] quarter = { new Vector2(x - waist, 0), new Vector2(x - waist, z - ear - 1), new Vector2(x, z - ear), new Vector2(x, z - 3), new Vector2(x - .9f, z - .9f), new Vector2(x - 3, z), new Vector2(x - ear, z), new Vector2(x - ear - 1, z - waist * .5f) };
            var points = new List<Vector2>(quarter);
            points.AddRange(quarter.Skip(1).Reverse().Select(p => new Vector2(-p.x, p.y)));
            points.AddRange(quarter.Select(p => new Vector2(-p.x, -p.y)));
            points.AddRange(quarter.Skip(1).Reverse().Select(p => new Vector2(p.x, -p.y)));
            return points.ToArray();
        }

        /// The gap a stack board keeps to what is below it.
        internal const float StackGap = 5;

        // Rubber grommets in the holes, on nylon standoffs down to the board or plate below.
        static void StackStandoffs(Kit k, Transform parent, float height, float hole)
        {
            foreach (var p in Corners(hole, hole))
            {
                k.Solid("Standoff", "Stack standoff", () => PartMeshes.Plate(PartMeshes.Circle(5, 6), StackGap + 2.4f, .2f), M.PlasticWhite, new Vector3(p.x, -StackGap, p.y), parent: parent);
                k.Solid("Grommet", "Grommet", () =>
                {
                    // Two lips with a waist that holds the board, and the bolt's bore.
                    var bore = PartMeshes.Circle(3.2f, 12);
                    var b = PartMeshes.Plate(PartMeshes.Circle(5.4f, 16), 1, .25f, bore);
                    b.Append(PartMeshes.Plate(PartMeshes.Circle(3.8f, 16), 1, 0, bore), Vector3.up);
                    b.Append(PartMeshes.Plate(PartMeshes.Circle(5.4f, 16), 1, .25f, bore), Vector3.up * 2);
                    return b;
                }, M.Foam, new Vector3(p.x, 2, p.y), parent: parent);
            }
            StackNuts(k, parent, 5, hole);
        }

        /// The height of a stack's nuts: thin M3 nuts (DIN 439), as the boards above stand close.
        internal const float StackNut = 1.8f;

        // The nuts on a stack board's four bolts, and the holes they press on.
        static void StackNuts(Kit k, Transform parent, float y, float hole)
        {
            var nuts = k.Group(FastenersName, parent: parent);
            foreach (var p in Corners(hole, hole))
            {
                var at = new Vector3(p.x, y, p.y);
                k.Hole("Hole", at, Quaternion.identity, parent);
                k.Solid("Nut", "Stack thin nut", () => PartMeshes.Plate(PartMeshes.Circle(6.2f, 6), StackNut, .25f, PartMeshes.Circle(2.8f, 16)), M.Aluminium, at, parent: nuts);
                k.Solid("Bolt", "Stack bolt end", () => PartMeshes.Plate(PartMeshes.Circle(2.8f, 12), StackNut + .4f, .3f), M.Steel, at, parent: nuts);
            }
        }

        // ---- APM 2.8 ----
        // TODO(human): the catalog has no size for it; 67 × 41 mm follows the proportions of ArduPilot's board picture.
        // The picture's right is the front.
        static void Apm28(Kit k)
        {
            const float l = 67, w = 41, board = 1.6f;
            // Picture pixels to board millimetres: the board spans 142…988 by 105…620.
            Vector2 P(float px, float py) => new Vector2((py - 362.5f) / 515 * w, (px - 565) / 846 * l);
            k.Solid("Body", "APM board plain back", () => PartMeshes.Plate(PartMeshes.RoundedRect(w, l, 1.5f), board, 0,
                    new[] { P(172, 140), P(958, 140), P(172, 588), P(958, 588) }.Select(p => PartMeshes.Circle(3.2f, 16, p)).ToArray()).MapTop(w, l),
                M.Printed("MakerPilotClassic", () =>
                {
                    var c = new PartCanvas(w, l, 1024, 2048, new Color(.2f, .05f, .27f));
                    PaintTraces(c, new Vector2(w, l), new Color(.3f, .11f, .38f), 150, 12);
                    foreach (var p in new[] { P(172, 140), P(958, 140), P(172, 588), P(958, 588) }) c.Ring(p, 4, .9f, new Color(.75f, .75f, .78f));
                    PaintPads(c, P(350, 606), P(384, 606) - P(350, 606), 11, new Vector2(1.6f, 1.6f));
                    PaintArrow(c, P(676, 432), 3.6f);
                    c.Text("FRONT", P(625, 432), 1.3f, Print);
                    c.Text("MAKERPILOT", P(555, 222), 1.5f, Print, upwards: true);
                    c.Text("OUTPUTS", P(277, 345), 1.4f, Print);
                    c.Text("INPUTS", P(868, 300), 1.4f, Print);
                    c.Text("RESET", P(435, 586), 1.1f, Print, upwards: true);
                    c.Text("GPS", P(862, 496), 1.1f, Print, upwards: true);
                    c.Text("I2C", P(308, 527), 1.1f, Print, upwards: true);
                    return c;
                }));
            // Three rows of pins, each set inside a protective black plastic shroud.
            float pitch = 2.54f, shroudH = 8.8f, wall = .75f;
            void Header(string name, Vector2 at, int along, bool alongZ)
            {
                var turn = alongZ ? Quaternion.Euler(0, 90, 0) : Quaternion.identity;
                k.Solid(name, $"Shrouded header {along}", () => PartMeshes.Socket(along * pitch + .8f, 3 * pitch + .4f, shroudH, wall), M.PcbBlack, new Vector3(at.x, board, at.y), turn);
                k.Solid(name + "Pins", $"Shrouded header pins {along}", () => PinGrid(along, 3, pitch, shroudH - 1.2f), M.Gold, new Vector3(at.x, board, at.y), turn);
            }
            Header("Analog", P(497, 156), 13, true);
            Header("Outputs", P(194, 362), 8, false);
            Header("Inputs", P(936, 296), 8, false);
            var acc = k.Group(AccessoriesName);
            Sockets(k, "APM", new[] { new Port("", P(228, 157).x, P(228, 157).y, 5), new Port("", P(260, 560).x, P(260, 560).y, 6), new Port("", P(309, 576).x, P(309, 576).y, 4) }, board, 4.2f, acc);
            k.Solid("GpsSocket", "APM GPS socket", () => PartMeshes.Socket(8.6f, 4.4f, 4.2f), M.Connector, new Vector3(P(862, 528).x, board, P(862, 528).y), Quaternion.Euler(0, 90, 0), acc);
            k.Solid("GpsSocketOld", "APM GPS socket", null, M.Connector, new Vector3(P(862, 590).x, board, P(862, 590).y), Quaternion.Euler(0, 90, 0), acc);
            var usb = P(812, 128);
            k.Solid("MicroUsb", "Micro USB", () => PartMeshes.Box(new Vector3(5.6f, 2.8f, 7.6f), .4f, .3f), M.Aluminium, new Vector3(usb.x - .6f, board, usb.y), parent: acc);
            var cpu = P(425, 350);
            Chip(k, acc, "APM processor", new Vector3(cpu.x, board, cpu.y), new Vector2(14, 14), 1.4f, 25);
            Chip(k, acc, "APM usb chip", new Vector3(P(810, 296).x, board, P(810, 296).y), new Vector2(5, 5), .9f);
            Chip(k, acc, "APM gyro", new Vector3(P(664, 362).x, board, P(664, 362).y), new Vector2(4, 4), .9f);
            Chip(k, acc, "APM flash", new Vector3(P(745, 477).x, board, P(745, 477).y), new Vector2(6.4f, 5), 1);
            Chip(k, acc, "APM compass", new Vector3(P(572, 553).x, board, P(572, 553).y), new Vector2(3.6f, 3.6f), .9f);
            var reset = P(437, 543);
            k.Solid("Reset", "Reset button", () => PartMeshes.Box(new Vector3(5, 1.8f, 5), .8f, .2f), M.Aluminium, new Vector3(reset.x, board, reset.y), parent: acc);
            k.Solid("ResetCap", "Reset cap", () => PartMeshes.Plate(PartMeshes.Circle(2.6f, 16), 1, .2f), M.Gold, new Vector3(reset.x, board + 1.8f, reset.y), parent: acc);
            k.Solid("Barometer", "APM barometer", () => PartMeshes.Box(new Vector3(3, 1, 5), .3f, .2f), M.Aluminium, new Vector3(P(762, 378).x, board, P(762, 378).y), parent: acc);
            foreach (var (name, at, material) in new[] { ("LedA", P(190, 512), M.LedRed), ("LedB", P(190, 528), M.LedBlue), ("LedC", P(190, 544), M.LedBlue), ("LedPower", P(825, 440), M.LedGreen) })
                k.Solid(name, "Small light", () => PartMeshes.Box(new Vector3(1.8f, .6f, 1), .1f, .1f), material, new Vector3(at.x, board, at.y), parent: acc);
            (Vector2, Vector2) Clear(float px, float py, float wide, float high) => (P(px, py), new Vector2(high / 515 * w, wide / 846 * l));
            Components(k, "APM shrouded", new Vector2(w - 2, l - 2), board, 130, 4, acc,
                Clear(497, 156, 470, 115), Clear(194, 362, 115, 280), Clear(936, 296, 115, 280), Clear(425, 350, 240, 225), Clear(228, 157, 70, 120), Clear(285, 560, 130, 130),
                Clear(862, 560, 130, 130), Clear(812, 128, 120, 100), Clear(810, 296, 80, 80), Clear(664, 362, 70, 70), Clear(745, 477, 80, 95), Clear(572, 553, 60, 60), Clear(437, 543, 80, 80),
                Clear(762, 378, 70, 50), Clear(650, 432, 100, 70), Clear(535, 606, 400, 45), Clear(190, 528, 50, 60), Clear(172, 140, 70, 70), Clear(958, 140, 70, 70), Clear(172, 588, 70, 70), Clear(958, 588, 70, 70), Clear(825, 440, 40, 30), Clear(277, 345, 30, 130), Clear(853, 300, 30, 130));
        }
    }
}
