using System.Linq;
using FlyZone.Hangar.Parts;
using UnityEngine;

namespace FlyZone.EditorTools
{
    // Power boards (#199): a power distribution board, a power module, or both on one board. Each is a lacquered
    // board at its catalog size with its ESC pads, the battery lead with an XT60 plug and, on a power module, the
    // plug for the flight controller's POWER port. Outputs and holes come from the catalog notes; where a value is
    // missing the model says so.
    internal static partial class HangarPartModels
    {
        sealed class BoardLook
        {
            public float Length, Width, Height, Hole;
            public int PadPairs;
            public bool Module, Xt30;
            public Color Lacquer;
            public string Label;
        }

        static BoardLook LookOf(string id) => id switch
        {
            // 68 x 50 x 8 mm, 45 x 45 mm holes, "power & signal distribution for up to 8 ESCs".
            "holybro-pm07" => new BoardLook { Length = 68, Width = 50, Height = 8, Hole = 22.5f, PadPairs = 4, Module = true, Lacquer = new Color(.035f, .037f, .042f), Label = "PowerHub 8" },
            // TODO(human): the PM02 V3's size is not in its sources; 40 x 25 x 9 mm is a stand-in. No ESC pads: XT60 in and out.
            "holybro-pm02-v3" => new BoardLook { Length = 40, Width = 25, Height = 9, Hole = 0, PadPairs = 0, Module = true, Lacquer = new Color(.035f, .037f, .042f), Label = "PowerSense" },
            // 84 x 78 x 12 mm without wires. TODO(human): its number of ESC outputs is not stated; four XT30 sockets are drawn.
            "holybro-pm03d" => new BoardLook { Length = 84, Width = 78, Height = 12, Hole = 30, PadPairs = 2, Module = true, Xt30 = true, Lacquer = new Color(.035f, .037f, .042f), Label = "PowerHub D" },
            // 49 x 40 x 6 mm, 6 ESC pads, 30.5 mm holes.
            "matek-pdb-hex" => new BoardLook { Length = 49, Width = 40, Height = 6, Hole = 15.25f, PadPairs = 3, Lacquer = new Color(.03f, .09f, .16f), Label = "Hex Hub" },
            _ => new BoardLook { Length = 50, Width = 40, Height = 6, Hole = 15.25f, PadPairs = 2, Lacquer = new Color(.035f, .037f, .042f), Label = "PDB" },
        };

        // M3 nylon spacers, and a layer of polyimide tape on the carbon (mm).
        // M3 hex spacers are 5.5 mm across the flats (SpacerHex is the diameter across the corners).
        const float Spacer = 5, SpacerHex = 5.5f / .866f, InsulationTape = .3f; // the tape drawn a little thick, so it never flickers into the plate

        static void PowerBoard(Kit k, PartDefinitionData part)
        {
            var look = LookOf(part.id);
            var d = part.dimensionsMm;
            float l = Dim(d.length, look.Length), w = Dim(d.width, look.Width), h = Dim(d.height, look.Height);
            const float board = 1.6f;
            var holes = look.Hole > 0 ? Corners(look.Hole, look.Hole) : new Vector2[0];
            // Pads along both long sides: plus and minus for each ESC, the signal pad beside them.
            Vector2 Pad(int side, int i, bool plus) =>
                new Vector2((i - (look.PadPairs - 1) / 2f) * (l - 14) / Mathf.Max(1, look.PadPairs) + (plus ? -2.6f : 2.6f), side * (w / 2 - 4));
            k.Solid("Board", $"Power board {part.id}", () => PartMeshes.Plate(PartMeshes.RoundedRect(l, w, 3), board, 0,
                    holes.Select(p => PartMeshes.Circle(3.2f, 14, p)).ToArray()).MapTop(l, w),
                M.Printed("PowerBoard_" + part.id, () =>
                {
                    var c = new PartCanvas(l, w, 1024, Mathf.RoundToInt(1024 * w / l), look.Lacquer);
                    PaintTraces(c, new Vector2(l, w), look.Lacquer + new Color(.05f, .05f, .06f), 40, part.id.Length);
                    foreach (var p in holes) c.Ring(p, 3.6f, 1.1f, PadGold);
                    foreach (int side in new[] { -1, 1 })
                        for (int i = 0; i < look.PadPairs; i++)
                            foreach (bool plus in new[] { true, false })
                            {
                                c.Rect(Pad(side, i, plus), new Vector2(4, 3.6f), PadGold, .4f);
                                c.Text(plus ? "+" : "-", Pad(side, i, plus) - new Vector2(0, side * 3.6f), 1.8f, Print, .2f);
                            }
                    // Battery pads in the middle of the rear edge.
                    foreach (int s in new[] { -1, 1 })
                    {
                        c.Rect(new Vector2(s * 5, 0), new Vector2(7, 9), PadGold, .5f);
                        c.Text(s > 0 ? "BAT+" : "BAT-", new Vector2(s * 5, 6.6f), 1.6f, Print, .18f);
                    }
                    c.Text(look.Label, new Vector2(0, -w / 2 + 9), 2.4f, Print, .2f);
                    return c;
                }), Mm(0, 0, 0));
            // Four screws hold it on the frame plate, the way the bench guide says.
            foreach (var p in holes) k.Hole("Hole", Mm(p.x, board, p.y), Quaternion.identity);
            var acc = k.Group(AccessoriesName);
            // Carbon fibre conducts: amber polyimide tape on the plate and white nylon spacers keep the board's pads and
            // solder off it. They hang below the board, so the bench, which seats a part by its lowest point, lifts it.
            // The tape is a group of its own at the middle of its strip: the workshop unrolls it along x (#199).
            var tape = k.Group(FlyZone.Core.DroneBuildView.InsulationName, parent: acc);
            if (holes.Length > 0)
            {
                foreach (var p in holes)
                    k.Solid("Spacer", $"Nylon hex spacer {Spacer}", () => PartMeshes.Plate(PartMeshes.Circle(SpacerHex, 6), Spacer, .2f,
                        PartMeshes.Circle(3, 12)), M.PlasticWhite, Mm(p.x, -Spacer, p.y), parent: acc);
                tape.localPosition = Mm(0, -Spacer - InsulationTape, 0);
                k.Solid("Tape", $"Insulating tape {l}x{w}", () => PartMeshes.Box(Mm(l + 8, InsulationTape, w + 8), 1, .05f), M.Kapton, parent: tape);
            }
            else
            {
                // No holes: the module sits on a pad of insulating tape itself.
                tape.localPosition = Mm(0, -InsulationTape * 4, 0);
                k.Solid("Tape", $"Insulating pad {l}x{w}", () => PartMeshes.Box(Mm(l + 4, InsulationTape * 4, w + 4), 1, .1f), M.Kapton, parent: tape);
            }
            // The parts that set its height: the regulator's coil and the current sensor.
            // Part of the body: it sets the board's height.
            k.Solid("Coil", $"Power board coil {h}", () => PartMeshes.Box(Mm(7, h - board, 7), .6f, .4f), M.PlasticDark, Mm(-l / 2 + 9, board, 0));
            k.Solid("Shunt", "Power board shunt", () => PartMeshes.Box(Mm(8, 1, 3), .1f, .1f), M.Steel, Mm(14 - l / 2 + 9, board, 0), parent: acc);
            Chip(k, acc, "Power board regulator", Mm(-l / 2 + 9, board, -9), new Vector2(3, 3), .8f);
            Components(k, "Power board " + part.id, new Vector2(l - 10, 14), board, 14, 7, acc, (new Vector2(0, 0), new Vector2(20, 12)), (new Vector2(-l / 2 + 9, 0), new Vector2(9, 9)));
            if (look.Module)
                // The 6-pin plug for the flight controller's POWER port.
                k.Solid("FcPlug", "Power module plug", () => PartMeshes.Socket(8, 4, 3.2f), M.Connector, Mm(l / 2 - 7, board, 0), Quaternion.Euler(0, 90, 0), acc);
            if (look.Xt30)
                foreach (int side in new[] { -1, 1 })
                    foreach (int i in new[] { -1, 1 })
                        k.Solid("Xt30", "Power board XT30", () => PartMeshes.Socket(10, 5, 5), M.Xt90, Mm(i * l / 4, board, side * (w / 2 - 5)), parent: acc);
            // The battery lead: two wires from the battery pads to an XT60 plug behind the board.
            foreach (int s in new[] { -1, 1 })
                k.Solid(s > 0 ? "PowerRed" : "PowerBlack", $"Power board lead {s} {l}", () => PartMeshes.Wire(3,
                        Mm(s * 5, board + 1, 0), Mm(s * 5, board + 3, 3), Mm(s * 4, 4, w / 2 + 6), Mm(s * 3.4f, 4, w / 2 + 18),
                        Mm(XtSize.Xt60.Contact(s > 0) * -1, 5.2f, w / 2 + 26), Mm(XtSize.Xt60.Contact(s > 0) * -1, 5.2f, w / 2 + 31)),
                    s > 0 ? M.WireRed : M.WireBlack, parent: acc);
            XtConnector(k, XtSize.Xt60, true, Mm(0, 5.2f, w / 2 + 30), Quaternion.LookRotation(Vector3.down, Vector3.forward), acc);
            // Solder on each ESC pad.
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < look.PadPairs; i++)
                    foreach (bool plus in new[] { true, false })
                    {
                        var p = Pad(side, i, plus);
                        k.Solid("PadSolder", "Power board pad solder", () => PartMeshes.Lathe(12,
                            new Vector2(1.6f, 0), new Vector2(1.3f, .6f), new Vector2(.6f, .9f)), M.Steel, Mm(p.x, board, p.y), parent: acc);
                    }
        }
    }
}
