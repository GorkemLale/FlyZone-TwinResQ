using System.Linq;
using FlyZone.Hangar.Cameras;
using UnityEngine;

namespace FlyZone.EditorTools
{
    // The tools and small parts used on the bench, in millimetres: each stands at its own zero, +Y away from the drone.
    static partial class HangarPartModels
    {
        internal static WorkshopTools Workshop(Transform parent)
        {
            var root = new GameObject("Workshop Tools").transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * .001f;
            var tools = root.gameObject.AddComponent<WorkshopTools>();
            var k = new Kit(root);

            // M3 socket-head screw: the head's underside touches the part, the shaft is inside it when tight.
            var screw = k.Group("Screw");
            k.Solid("Head", "Workshop screw head", () =>
            {
                var hex = PartMeshes.Circle(2.6f, 6);
                var b = PartMeshes.Plate(PartMeshes.Circle(5.5f, 20), 3, .35f, hex);
                b.Append(PartMeshes.Plate(hex, 1), Vector3.zero);
                return b;
            }, M.Steel, parent: screw);
            k.Solid("Shaft", "Workshop screw shaft", () => Thread(3, 8), M.Steel, Mm(0, -8, 0), parent: screw);

            // M5-size nut with a flange, as on propeller shafts.
            var nut = k.Group("Nut");
            k.Solid("Nut", "Workshop nut", () => NutMesh(1), M.Aluminium, parent: nut);

            // A motor wire's bullet plug in its shrink tube, the wire leading away.
            var plug = k.Group("Connector");
            k.Solid("Pin", "Workshop bullet pin", () => PartMeshes.Lathe(14, V2(1.2f, -7), V2(1.75f, -6), V2(1.75f, 0)), M.Gold, parent: plug);
            k.Solid("Tube", "Workshop bullet tube", () => PartMeshes.Lathe(14, V2(2.2f, 0), V2(2.4f, .6f), V2(2.4f, 9), V2(1.9f, 11)), M.ShrinkBlack, parent: plug);

            // Hex driver: the tip sits in the screw's head.
            var driver = k.Group("HexDriver");
            k.Solid("Shaft", "Workshop driver shaft", () => PartMeshes.Plate(PartMeshes.Circle(2.5f, 6), 48, .2f), M.Steel, Mm(0, 1.2f, 0), parent: driver);
            k.Solid("Collar", "Workshop driver collar", () => PartMeshes.Lathe(24, V2(4, 0), V2(5, 1), V2(5, 6), V2(4.4f, 7)), M.AnodRed, Mm(0, 46, 0), parent: driver);
            Handle(k, driver, 52, 7.2f, 62);

            // Nut driver: a socket over the nut.
            var socket = k.Group("NutDriver");
            k.Solid("Socket", "Workshop socket", () =>
            {
                var b = PartMeshes.Plate(PartMeshes.Circle(12.5f, 24), 12, .5f, PartMeshes.Circle(9.4f, 6));
                b.Append(PartMeshes.Lathe(24, V2(6.2f, 0), V2(3, 5), V2(3, 34)), new Vector3(0, 11.5f, 0));
                return b;
            }, M.Steel, Mm(0, 1.4f, 0), parent: socket);
            Handle(k, socket, 44, 9, 62);

            // Flat arrow on the drone, pointing to the front (-Z).
            var front = k.Group("FrontArrow");
            k.Solid("Arrow", "Workshop front arrow", () => PartMeshes.Plate(new[]
            {
                V2(0, -13), V2(8, -2), V2(3, -2), V2(3, 12), V2(-3, 12), V2(-3, -2), V2(-8, -2),
            }, 1.2f, .2f), M.LedGreen, parent: front);

            // Three quarters of a ring with a head: clockwise seen from above.
            var turn = k.Group("TurnArrow");
            k.Solid("Arrow", "Workshop turn arrow", () => TurnArrow(24, 3.4f, 1.2f), M.LedGreen, parent: turn);

            // Block under a flat FPV frame, so that its screws can be reached from below: a post under the middle.
            var stand = k.Group("Stand");
            k.Solid("Foot", "Workshop stand foot", () => PartMeshes.Box(Mm(96, 8, 96), 10, 1.2f), M.PlasticDark, Mm(0, -160, 0), parent: stand);
            k.Solid("Post", "Workshop stand post", () => PartMeshes.Lathe(28, V2(17, 0), V2(10, 12), V2(8, 120), V2(13, 148)), M.Aluminium, Mm(0, -152, 0), parent: stand);
            k.Solid("Pad", "Workshop stand pad", () => PartMeshes.Box(Mm(34, 4, 34), 5, .8f), M.Foam, Mm(0, -4, 0), parent: stand);

            // A roll of polyimide tape, 50 mm wide, lying across the plate: its zero is where the tape leaves it. "Spin" turns.
            const float TapeRollDiameter = WorkshopTools.TapeRollDiameter, TapeRollWidth = WorkshopTools.TapeRollWidth;
            var roll = k.Group("TapeRoll");
            var spin = k.Group("Spin", parent: roll);
            spin.localPosition = Mm(0, TapeRollDiameter / 2, 0);
            k.Solid("Wound", "Workshop tape wound", () => PartMeshes.Plate(PartMeshes.Circle(TapeRollDiameter, 40), TapeRollWidth, .4f,
                PartMeshes.Circle(24, 32)), M.Kapton, Mm(0, 0, -TapeRollWidth / 2), Quaternion.Euler(90, 0, 0), spin);
            k.Solid("Core", "Workshop tape core", () => PartMeshes.Plate(PartMeshes.Circle(24.5f, 32), TapeRollWidth + 1, .3f,
                PartMeshes.Circle(20, 32)), M.Cardboard, Mm(0, 0, -TapeRollWidth / 2 - .5f), Quaternion.Euler(90, 0, 0), spin);

            // Scissors lying flat, the blades along +z from the pivot at zero; "BladeA" and "BladeB" turn about y to open.
            var scissors = k.Group("Scissors");
            foreach (int side in new[] { -1, 1 })
            {
                var half = k.Group(side < 0 ? "BladeA" : "BladeB", parent: scissors);
                half.localPosition = Mm(0, side < 0 ? 0 : 1.3f, 0);
                // Mirrored for the other blade, and walked the other way round so the outline keeps its winding.
                var blade = new[] { V2(-2.6f, -6), V2(3.4f, -6), V2(3.2f, 18), V2(.6f, 56), V2(-.4f, 56), V2(-2.6f, 10) }
                    .Select(v => new Vector2(v.x * side, v.y)).ToArray();
                if (side < 0) System.Array.Reverse(blade);
                k.Solid("Blade", $"Workshop scissor blade {side}", () => PartMeshes.Plate(blade, 1.2f, .15f), M.Steel, parent: half);
                // The handle is across the pivot from its blade: a shank from the pivot straight to the ring, which it runs into.
                var ring = V2(-side * 13, -34);
                var along = (Vector2.zero - ring).normalized;
                var across = new Vector2(along.y, -along.x) * side;
                var meets = ring + along * 9.5f;
                var shank = new[] { V2(0, -3) - across * 2.4f, meets - across * 3, meets + across * 3, V2(0, -3) + across * 2.4f };
                if (side < 0) System.Array.Reverse(shank); // counter-clockwise, like the blade's outline
                k.Solid("Shank", $"Workshop scissor shank {side}", () => PartMeshes.Plate(shank, 3, .4f), M.Orange, Mm(0, -.5f, 0), parent: half);
                k.Solid("Ring", $"Workshop scissor ring {side}", () => PartMeshes.Plate(PartMeshes.Circle(22, 28), 4, .6f, PartMeshes.Circle(14, 24)),
                    M.Orange, Mm(ring.x, -.5f, ring.y), parent: half);
            }
            k.Solid("Pivot", "Workshop scissor pivot", () => PartMeshes.Plate(PartMeshes.Circle(4.6f, 16), 3.6f, .3f), M.Steel, Mm(0, -.4f, 0), parent: scissors);

            (tools.tapeRoll, tools.scissors) = (roll.gameObject, scissors.gameObject);
            (tools.screw, tools.nut, tools.connector, tools.hexDriver, tools.nutDriver) =
                (screw.gameObject, nut.gameObject, plug.gameObject, driver.gameObject, socket.gameObject);
            (tools.frontArrow, tools.turnArrow, tools.stand) = (front.gameObject, turn.gameObject, stand.gameObject);
            foreach (Transform template in root) template.gameObject.SetActive(false);
            return tools;
        }

        /// A nut with a flange, its underside at y = 0; M5 at size 1.
        static PartMeshBuilder NutMesh(float s)
        {
            var bore = PartMeshes.Circle(4.6f * s, 16);
            var b = PartMeshes.Plate(PartMeshes.Circle(9.6f * s, 24), 1.2f * s, .3f * s, bore);
            b.Append(PartMeshes.Plate(PartMeshes.Circle(8.8f * s, 6), 4 * s, .4f * s, bore), new Vector3(0, 1.2f * s, 0));
            return b;
        }

        static Vector2 V2(float x, float y) => new Vector2(x, y);

        // A fluted handle with a turning cap.
        static void Handle(Kit k, Transform parent, float from, float radius, float length)
        {
            k.Solid("Handle", $"Workshop handle {radius}x{length}", () =>
            {
                var outline = new Vector2[48];
                for (int i = 0; i < outline.Length; i++)
                {
                    float a = i * Mathf.PI * 2 / outline.Length;
                    outline[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius + .6f * Mathf.Cos(a * 8));
                }
                return PartMeshes.Plate(outline, length, .8f);
            }, M.Orange, Mm(0, from, 0), parent: parent);
            k.Solid("Cap", $"Workshop handle cap {radius}", () => PartMeshes.Lathe(24, V2(radius * .7f, 0), V2(radius * .8f, 1), V2(radius * .8f, 4), V2(radius * .6f, 5)),
                M.PlasticDark, Mm(0, from + length, 0), parent: parent);
        }

        static PartMeshBuilder Thread(float diameter, float length)
        {
            int rings = Mathf.RoundToInt(length / .5f);
            var profile = new Vector2[rings * 2 + 1];
            for (int i = 0; i < profile.Length; i++) profile[i] = new Vector2(diameter / 2 - (i % 2 == 0 ? .25f : 0), i * .25f);
            return PartMeshes.Lathe(14, profile);
        }

        static PartMeshBuilder TurnArrow(float radius, float width, float height)
        {
            const int steps = 40;
            const float sweep = 285;
            var b = new PartMeshBuilder();
            // Seen from above (x right, z up the page) angles fall when it turns clockwise.
            Vector2 At(float degrees, float r) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * r;
            for (int i = 0; i < steps; i++)
            {
                float a = 90 - sweep * i / steps, c = 90 - sweep * (i + 1) / steps;
                b.Append(PartMeshes.Plate(new[] { At(c, radius - width / 2), At(c, radius + width / 2), At(a, radius + width / 2), At(a, radius - width / 2) }, height), Vector3.zero);
            }
            float end = 90 - sweep;
            b.Append(PartMeshes.Plate(new[] { At(end - 24, radius), At(end, radius + width * 1.9f), At(end, radius - width * 1.9f) }, height), Vector3.zero);
            return b;
        }
    }
}
