using System.Collections.Generic;
using System.Linq;
using FlyZone.Core;
using FlyZone.Core.Text;
using FlyZone.Hangar.Bench;
using FlyZone.Hangar.Cameras;
using FlyZone.Hangar.Parts;
using FlyZone.Hangar.Stands;
using UnityEditor;
using UnityEngine;
using static FlyZone.EditorTools.HangarLook;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// The garage round the assembly bench (#143): walls, a wooden workbench and, on the wall behind it, labelled
    /// shelves and pegs with every part of the catalog at real size. Metres; the bench stands at the origin, the learner
    /// looks along +Z. Primitives and painted patterns only.
    /// </summary>
    internal static class GarageBuilder
    {
        internal static readonly Vector3 RoomSize = new Vector3(5.7f, 2.75f, 5.4f);
        internal const float WallZ = .95f, BenchFrontZ = -.5f;
        internal const float Left = -2.85f, Right = 2.85f, FrontZ = WallZ - 5.4f;

        // The shelves stand clear of the largest propellers on the bench (a test checks it).
        internal const float ShelfFrontZ = .68f, ShelfLeft = -1.12f, ShelfWidth = 1.66f;
        internal static readonly float[] Boards = { 1.14f, 1.425f, 1.635f, 1.865f };
        const float Board = .022f, Rail = .044f;

        // From the bottom up: heavy things low. The propellers hang on the pegboard, over the shelves.
        static readonly string[][] Rows =
        {
            new[] { "battery", "gimbalCamera", "lidar" },
            new[] { "motor", "esc", "flightController" },
            new[] { "powerBoard", "camera", "receiver", "gnss", "companionComputer" },
            new[] { "propeller" },
        };

        // Flat boards lean on a ledge, so their faces can be read.
        static readonly string[] Leaning = { "esc", "powerBoard", "flightController", "receiver", "companionComputer" };
        const float LeanDegrees = 62, LedgeHeight = .085f, MatThick = .003f;

        static Material Wood => Patterned("Plywood", new Color(.8f, .66f, .48f), .25f, 1, 1024, GarageTextures.Planks, .004f);

        // ---- the room ----

        internal static void Room()
        {
            var root = new GameObject("Garage").transform;
            var floor = Patterned("GarageFloor", new Color(.42f, .44f, .46f), .5f, 2.4f, 1024, SurfaceTextures.Concrete, .002f);
            var blocks = Patterned("GarageBlocks", new Color(.74f, .76f, .76f), .25f, .8f, 512, GarageTextures.Blocks, .007f);
            var lower = Patterned("GarageBlocksLower", new Color(.2f, .36f, .42f), .4f, .8f, 512, GarageTextures.Blocks, .007f);
            var ceiling = Surface("GarageCeiling", new Color(.5f, .48f, .45f), .1f);
            var beam = Surface("GarageBeam", new Color(.4f, .27f, .16f), .2f);
            var trim = Surface("GarageTrim", new Color(.93f, .62f, .12f), .4f);
            var metal = Surface("GarageMetal", new Color(.3f, .32f, .35f), .55f, .75f);
            var tube = Surface("LightStrip", Color.white, .5f, 0, new Color(2.2f, 2.1f, 1.9f));

            float midZ = (WallZ + FrontZ) / 2, depth = WallZ - FrontZ, height = RoomSize.y;
            const float dado = .95f; // the darker paint at the bottom of the walls
            Metric(Box(root, "Floor", new Vector3(0, -.05f, midZ), new Vector3(RoomSize.x, .1f, depth), floor));
            void Wall(Vector3 at, Vector3 size)
            {
                // The key light comes from outside the room, so the walls let it through.
                NoShadow(Metric(Box(root, "Wall", new Vector3(at.x, (dado + height) / 2, at.z), new Vector3(size.x, height - dado, size.z), blocks)));
                NoShadow(Metric(Box(root, "WallLower", new Vector3(at.x, dado / 2, at.z), new Vector3(size.x, dado, size.z), lower)));
                var line = size + new Vector3(size.x < 1 ? .012f : 0, 0, size.z < 1 ? .012f : 0);
                Box(root, "PaintLine", new Vector3(at.x, dado, at.z), new Vector3(line.x, .035f, line.z), trim);
            }
            Wall(new Vector3(0, 0, WallZ + .1f), new Vector3(RoomSize.x, 0, .2f));
            Wall(new Vector3(Left - .1f, 0, midZ), new Vector3(.2f, 0, depth));
            Wall(new Vector3(Right + .1f, 0, midZ), new Vector3(.2f, 0, depth));
            NoShadow(Box(root, "Ceiling", new Vector3(0, height + .05f, midZ), new Vector3(RoomSize.x, .1f, depth), ceiling));
            for (float z = FrontZ + .4f; z < WallZ; z += .9f)
                NoShadow(Box(root, "Beam", new Vector3(0, height - .07f, z), new Vector3(RoomSize.x, .14f, .08f), beam));

            // Two tube lights over the bench.
            foreach (float x in new[] { -1.1f, 1.1f })
            {
                NoShadow(Box(root, "LampHousing", new Vector3(x, height - .2f, -.35f), new Vector3(1.25f, .05f, .16f), metal));
                foreach (float z in new[] { -.04f, .04f })
                    NoShadow(Rod(root, "LampTube", new Vector3(x - .57f, height - .24f, -.35f + z), new Vector3(x + .57f, height - .24f, -.35f + z), .028f, tube));
                var light = new GameObject("TubeLight").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.localPosition = new Vector3(x, height - .5f, -.35f);
                light.type = LightType.Point;
                light.color = new Color(1, .97f, .93f);
                light.intensity = 2.1f;
                light.range = 5;
            }
            Door(root, midZ);
            // Behind the learner: the front wall with the sectional door and its opener (#195).
            GarageDoorBuilder.Build(root, FrontZ, Left, Right, height, blocks, lower, trim);
            Window(root);
            Clutter(root);
        }

        // A rolling door in the right-hand wall, half open on a bright day.
        static void Door(Transform root, float z)
        {
            var slat = Surface("GarageDoor", new Color(.62f, .65f, .68f), .5f, .5f);
            var frame = Surface("GarageMetal", new Color(.3f, .32f, .35f), .55f, .75f);
            var day = Surface("GarageDaylight", Color.white, .1f, 0, new Color(1.5f, 1.75f, 2.1f));
            const float x = Right - .03f, width = 2.6f, top = 2.3f;
            z = -.75f;
            Box(root, "Daylight", new Vector3(x + .02f, .32f, z), new Vector3(.02f, .64f, width), day);
            for (float y = .68f; y < top; y += .115f)
                Box(root, "DoorSlat", new Vector3(x, y, z), new Vector3(.03f, .1f, width), slat);
            foreach (int s in new[] { -1, 1 })
                Box(root, "DoorPost", new Vector3(x - .02f, top / 2, z + s * (width / 2 + .05f)), new Vector3(.08f, top, .1f), frame);
            Box(root, "DoorBox", new Vector3(x - .1f, top + .12f, z), new Vector3(.26f, .28f, width + .2f), frame);
            var sun = new GameObject("DoorLight").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.transform.localPosition = new Vector3(Right - .5f, .5f, z);
            sun.type = LightType.Point;
            sun.color = new Color(.8f, .9f, 1);
            sun.intensity = 1.3f;
            sun.range = 3.2f;
        }

        static void Window(Transform root)
        {
            var sky = Surface("GarageDaylight", Color.white, .1f, 0, new Color(1.5f, 1.75f, 2.1f));
            var white = Surface("GarageWhite", new Color(.88f, .88f, .85f), .35f);
            const float x = Left + .02f, z = -.2f, y = 1.7f;
            Box(root, "WindowSky", new Vector3(x, y, z), new Vector3(.01f, .8f, 1.3f), sky);
            foreach (float at in new[] { -.67f, 0, .67f }) Box(root, "WindowFrame", new Vector3(x + .02f, y, z + at), new Vector3(.05f, .9f, .05f), white);
            foreach (float at in new[] { -.42f, 0, .42f }) Box(root, "WindowFrame", new Vector3(x + .02f, y + at, z), new Vector3(.05f, .05f, 1.39f), white);
        }

        // What collects along the walls of a garage: a tool chest, boxes, tyres, a poster.
        static void Clutter(Transform root)
        {
            var red = Surface("ToolRed", new Color(.72f, .1f, .08f), .6f, .3f);
            var metal = Surface("GarageMetal", new Color(.3f, .32f, .35f), .55f, .75f);
            var steel = Surface("Steel", new Color(.7f, .72f, .75f), .7f, .9f);
            var black = Surface("GarageRubber", new Color(.05f, .05f, .055f), .25f);
            var card = Surface("Cardboard", new Color(.68f, .5f, .32f), .1f);
            var tape = Surface("CardboardTape", new Color(.82f, .7f, .48f), .5f);
            var blue = Surface("Tray", new Color(.1f, .45f, .7f), .4f);

            var chest = Group(root, "ToolChest", new Vector3(-2.35f, 0, WallZ - .28f));
            Box(chest, "Case", new Vector3(0, .56f, 0), new Vector3(.78f, .92f, .48f), red);
            for (int i = 0; i < 6; i++)
            {
                float y = .2f + i * .145f;
                Box(chest, "Drawer", new Vector3(0, y, -.245f), new Vector3(.71f, .125f, .02f), red);
                Box(chest, "Pull", new Vector3(0, y + .035f, -.262f), new Vector3(.5f, .014f, .02f), steel);
            }
            foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
                Cyl(chest, "Wheel", new Vector3(sx * .32f, .05f, sz * .18f), new Vector3(.1f, .02f, .1f), black).localRotation = Quaternion.Euler(0, 0, 90);
            Box(chest, "Top", new Vector3(0, 1.03f, 0), new Vector3(.8f, .02f, .5f), black);
            var box = Group(chest, "ToolBox", new Vector3(-.08f, 1.04f, 0));
            Box(box, "Case", new Vector3(0, .09f, 0), new Vector3(.42f, .18f, .2f), blue);
            Box(box, "Lid", new Vector3(0, .2f, 0), new Vector3(.43f, .04f, .21f), metal);
            Rod(box, "Grip", new Vector3(-.1f, .25f, 0), new Vector3(.1f, .25f, 0), .02f, black);
            foreach (int s in new[] { -1, 1 }) Rod(box, "GripPost", new Vector3(s * .1f, .22f, 0), new Vector3(s * .1f, .25f, 0), .014f, metal);

            var poster = Picture("GaragePoster", GarageTextures.Poster, .25f);
            Sheet(root, "Poster", new Vector3(-2.35f, 1.78f, WallZ - .006f), new Vector2(420, 594) * 1.05f, "Garage poster", new Rect(0, 0, 1, 1), poster);

            void Carton(Vector3 at, Vector3 size, float turn)
            {
                var one = Group(root, "Carton", at);
                one.localRotation = Quaternion.Euler(0, turn, 0);
                Box(one, "Box", new Vector3(0, size.y / 2, 0), size, card);
                Box(one, "Tape", new Vector3(0, size.y / 2, 0), new Vector3(.05f, size.y + .002f, size.z + .002f), tape);
            }
            Carton(new Vector3(2.3f, 0, .6f), new Vector3(.6f, .42f, .5f), 8);
            Carton(new Vector3(2.27f, .42f, .62f), new Vector3(.46f, .34f, .4f), -11);
            Carton(new Vector3(2.33f, .76f, .62f), new Vector3(.34f, .22f, .28f), 5);

            // Tyres by the door: rings of a lathe, on top of each other.
            var tyre = PartMeshes.Get("Garage tyre", () => PartMeshes.Lathe(40, V(190, 0), V(285, 4), V(305, 30), V(308, 60), V(308, 120), V(305, 150), V(285, 176), V(190, 180),
                V(178, 160), V(178, 20), V(190, 0)));
            for (int i = 0; i < 3; i++)
                Model(root, "Tyre", tyre, black, new Vector3(2.44f - i * .02f, i * .181f, -.15f - i * .015f));
        }

        // ---- the workbench ----

        /// <summary>The wooden table with its underside, what lies on it and the tools on the wall behind it.</summary>
        internal static void Bench(Transform bench, float top)
        {
            var wood = Wood;
            var leg = Surface("BenchLegs", new Color(.16f, .28f, .34f), .5f, .4f);
            var red = Surface("ToolRed", new Color(.72f, .1f, .08f), .6f, .3f);
            var steel = Surface("Steel", new Color(.7f, .72f, .75f), .7f, .9f);
            var card = Surface("Cardboard", new Color(.68f, .5f, .32f), .1f);
            var blue = Surface("Tray", new Color(.1f, .45f, .7f), .4f);

            const float thick = .05f, front = BenchFrontZ, back = WallZ;
            var root = Group(bench, "Workbench", Vector3.zero);
            Metric(Box(root, "TableTop", new Vector3(0, top - thick / 2, (front + back) / 2), new Vector3(2.5f, thick, back - front), wood));
            Metric(Box(root, "LowerShelf", new Vector3(0, .17f, .2f), new Vector3(2.36f, .025f, 1.1f), wood));
            foreach (float x in new[] { -1.2f, 1.2f })
            foreach (float z in new[] { front + .06f, back - .1f })
                Box(root, "Leg", new Vector3(x, (top - thick) / 2, z), new Vector3(.07f, top - thick, .07f), leg);
            Box(root, "Apron", new Vector3(0, top - thick - .05f, front + .05f), new Vector3(2.4f, .1f, .03f), leg);
            // Drawers on the right, boxes on the left.
            Box(root, "Cabinet", new Vector3(.82f, .4f, .05f), new Vector3(.62f, .44f, .9f), red);
            for (int i = 0; i < 3; i++)
            {
                Box(root, "Drawer", new Vector3(.82f, .25f + i * .145f, front + .09f), new Vector3(.56f, .125f, .03f), red);
                Box(root, "Pull", new Vector3(.82f, .285f + i * .145f, front + .07f), new Vector3(.34f, .014f, .02f), steel);
            }
            Box(root, "Carton", new Vector3(-.75f, .31f, -.1f), new Vector3(.5f, .25f, .4f), card);
            Box(root, "Crate", new Vector3(-.15f, .28f, -.12f), new Vector3(.42f, .19f, .36f), blue);

            Mat(root, top);
            // Spare vibration dampers for cased flight controllers (#194): they come with the controller, not from the shelves.
            var dampers = Group(root, "DamperBox", new Vector3(-.6f, top, .42f));
            dampers.localRotation = Quaternion.Euler(0, -8, 0);
            dampers.localScale = Vector3.one * .001f;
            HangarPartModels.DamperBox(dampers);
            Lamp(bench, root, top);
            Soldering(root, top);
            Tools(root, top);
        }

        static void Mat(Transform root, float top)
        {
            var mat = Surface("CuttingMat", new Color(.07f, .26f, .2f), .25f);
            var grid = Surface("CuttingMatGrid", new Color(.28f, .52f, .4f), .25f);
            Box(root, "CuttingMat", new Vector3(0, top + .001f, 0), new Vector3(.94f, .002f, .64f), mat);
            for (float x = -.4f; x <= .401f; x += .1f)
                Box(root, "GridLine", new Vector3(x, top + .0021f, 0), new Vector3(.0015f, .0005f, .6f), grid);
            for (float z = -.3f; z <= .301f; z += .1f)
                Box(root, "GridLine", new Vector3(0, top + .0021f, z), new Vector3(.9f, .0005f, .0015f), grid);
        }

        // Desk lamp at the left, shining on the drone.
        static void Lamp(Transform bench, Transform root, float top)
        {
            var metal = Surface("LampMetal", new Color(.18f, .2f, .23f), .55f, .7f);
            var shade = Surface("LampShade", new Color(.95f, .55f, .1f), .5f, .2f);
            var glow = Surface("LampBulb", Color.white, .5f, 0, new Color(3, 2.6f, 2));
            var lamp = Group(root, "DeskLamp", new Vector3(-.95f, top, .12f));
            Cyl(lamp, "Base", new Vector3(0, .01f, 0), new Vector3(.14f, .01f, .14f), metal);
            Rod(lamp, "Arm", new Vector3(0, .02f, 0), new Vector3(-.07f, .26f, .02f), .016f, metal);
            Rod(lamp, "Arm", new Vector3(-.07f, .26f, .02f), new Vector3(.13f, .44f, -.06f), .016f, metal);
            Cyl(lamp, "Joint", new Vector3(-.07f, .26f, .02f), new Vector3(.035f, .014f, .035f), shade).localRotation = Quaternion.Euler(90, 0, 0);
            var head = Group(lamp, "Head", new Vector3(.14f, .43f, -.065f));
            var target = new Vector3(0, top + .15f, 0);
            head.rotation = Quaternion.LookRotation(target - (bench.position + lamp.localPosition + head.localPosition)) * Quaternion.Euler(90, 0, 0);
            Cyl(head, "Shade", new Vector3(0, .025f, 0), new Vector3(.1f, .035f, .1f), shade);
            Cyl(head, "Bulb", new Vector3(0, -.011f, 0), new Vector3(.07f, .005f, .07f), glow);
            var spot = new GameObject("LampLight").AddComponent<Light>();
            spot.transform.SetParent(head, false);
            spot.transform.localPosition = new Vector3(0, -.03f, 0);
            spot.transform.localRotation = Quaternion.Euler(90, 0, 0);
            spot.type = LightType.Spot;
            spot.color = new Color(1, .88f, .7f);
            spot.intensity = 2.6f;
            spot.range = 2.2f;
            spot.spotAngle = 80;
            spot.shadows = LightShadows.Soft;
        }

        // Soldering station, solder, wire spools, screw box and a mug, round the edge of the table.
        static void Soldering(Transform root, float top)
        {
            var dark = Surface("LampMetal", new Color(.18f, .2f, .23f), .55f, .7f);
            var steel = Surface("Steel", new Color(.7f, .72f, .75f), .7f, .9f);
            var blue = Surface("Tray", new Color(.1f, .45f, .7f), .4f);
            var yellow = Surface("SafetyYellow", new Color(.95f, .72f, .1f), .35f);
            var red = Surface("ToolRed", new Color(.72f, .1f, .08f), .6f, .3f);
            var white = Surface("GarageWhite", new Color(.88f, .88f, .85f), .35f);
            var black = Surface("GarageRubber", new Color(.05f, .05f, .055f), .25f);
            var screen = Surface("StationScreen", new Color(.02f, .06f, .04f), .8f, 0, new Color(.1f, .9f, .35f));

            var station = Group(root, "SolderingStation", new Vector3(.82f, top, .28f));
            station.localRotation = Quaternion.Euler(0, 14, 0);
            Box(station, "Case", new Vector3(0, .055f, 0), new Vector3(.14f, .11f, .16f), blue);
            Box(station, "Face", new Vector3(0, .055f, -.082f), new Vector3(.125f, .095f, .004f), dark);
            Box(station, "Screen", new Vector3(-.018f, .074f, -.0845f), new Vector3(.07f, .03f, .002f), screen);
            Cyl(station, "Knob", new Vector3(.04f, .03f, -.09f), new Vector3(.026f, .008f, .026f), white).localRotation = Quaternion.Euler(90, 0, 0);
            var holder = Group(root, "IronHolder", new Vector3(1.02f, top, .16f));
            Box(holder, "Foot", new Vector3(0, .012f, 0), new Vector3(.09f, .024f, .13f), dark);
            Rod(holder, "Coil", new Vector3(0, .05f, -.01f), new Vector3(0, .1f, .07f), .034f, steel);
            Rod(holder, "Iron", new Vector3(0, .095f, .062f), new Vector3(0, .17f, .18f), .02f, yellow);
            Cyl(holder, "Sponge", new Vector3(0, .027f, -.035f), new Vector3(.05f, .004f, .05f), yellow);

            // Spools of wire on a rod.
            var spools = Group(root, "Spools", new Vector3(.98f, top, -.2f));
            spools.localRotation = Quaternion.Euler(0, -18, 0);
            Rod(spools, "Rod", new Vector3(-.11f, .06f, 0), new Vector3(.11f, .06f, 0), .01f, steel);
            foreach (int s in new[] { -1, 1 }) Box(spools, "Side", new Vector3(s * .115f, .035f, 0), new Vector3(.008f, .07f, .07f), dark);
            var wires = new[] { red, black, yellow, blue };
            for (int i = 0; i < 4; i++)
            {
                float x = -.075f + i * .05f;
                Rod(spools, "Wire", new Vector3(x - .015f, .06f, 0), new Vector3(x + .015f, .06f, 0), .062f, wires[i]);
                foreach (int s in new[] { -1, 1 }) Rod(spools, "Flange", new Vector3(x + s * .016f - .0015f, .06f, 0), new Vector3(x + s * .016f + .0015f, .06f, 0), .08f, white);
            }

            // A box with compartments for screws and nuts.
            var sorter = Group(root, "ScrewBox", new Vector3(-.82f, top, -.28f));
            sorter.localRotation = Quaternion.Euler(0, 12, 0);
            Box(sorter, "Floor", new Vector3(0, .003f, 0), new Vector3(.26f, .006f, .17f), blue);
            for (int i = 0; i <= 4; i++) Box(sorter, "Wall", new Vector3(-.13f + i * .065f, .015f, 0), new Vector3(.003f, .03f, .17f), blue);
            for (int i = 0; i <= 2; i++) Box(sorter, "Wall", new Vector3(0, .015f, -.085f + i * .085f), new Vector3(.26f, .03f, .003f), blue);
            var heap = new System.Random(5);
            var gold = Surface("Brass", new Color(.8f, .6f, .25f), .65f, .9f);
            for (int i = 0; i < 56; i++)
            {
                int cell = i % 8;
                var at = new Vector3(-.0975f + cell % 4 * .065f + (float)(heap.NextDouble() - .5) * .04f, .008f + (float)heap.NextDouble() * .006f,
                    -.0425f + cell / 4 * .085f + (float)(heap.NextDouble() - .5) * .055f);
                var way = Quaternion.Euler(0, (float)heap.NextDouble() * 360, 0) * Vector3.forward * (cell % 3 == 0 ? .003f : .007f);
                Rod(sorter, "Screw", at - way, at + way, cell % 3 == 0 ? .008f : .004f, cell % 4 == 1 ? gold : cell % 4 == 2 ? black : steel);
            }

            var mug = Group(root, "Mug", new Vector3(-1.1f, top, -.22f));
            var cup = PartMeshes.Get("Garage mug", () => PartMeshes.Lathe(32, V(36, 0), V(40, 3), V(41, 90), V(40, 92), V(37.5f, 92), V(37, 88), V(36, 12), V(0, 10)));
            Model(mug, "Cup", cup, white, Vector3.zero);
            Model(mug, "Handle", PartMeshes.Get("Garage mug handle", () => PartMeshes.Wire(9, Mm(38, 74, 0), Mm(64, 72, 0), Mm(70, 48, 0), Mm(62, 24, 0), Mm(38, 22, 0))), white, Vector3.zero);
            Cyl(mug, "Tea", new Vector3(0, .07f, 0), new Vector3(.073f, .001f, .073f), Surface("Tea", new Color(.25f, .1f, .03f), .9f));

            var meter = Group(root, "Multimeter", new Vector3(.66f, top, -.3f));
            meter.localRotation = Quaternion.Euler(0, -24, 0);
            Box(meter, "Case", new Vector3(0, .018f, 0), new Vector3(.08f, .036f, .16f), yellow);
            Box(meter, "Face", new Vector3(0, .0365f, 0), new Vector3(.066f, .003f, .144f), dark);
            Box(meter, "Screen", new Vector3(0, .0385f, .044f), new Vector3(.052f, .002f, .034f), Surface("MeterScreen", new Color(.55f, .62f, .5f), .6f));
            Cyl(meter, "Dial", new Vector3(0, .042f, -.012f), new Vector3(.042f, .005f, .042f), black);
            Box(meter, "Pointer", new Vector3(0, .048f, -.006f), new Vector3(.005f, .002f, .026f), white);
        }

        // Hand tools on the pegboard, left and right of the drone and over the table.
        static void Tools(Transform root, float top)
        {
            var steel = Surface("Steel", new Color(.7f, .72f, .75f), .7f, .9f);
            var orange = Surface("LampShade", new Color(.95f, .55f, .1f), .5f, .2f);
            var red = Surface("ToolRed", new Color(.72f, .1f, .08f), .6f, .3f);
            var blue = Surface("Tray", new Color(.1f, .45f, .7f), .4f);
            var black = Surface("GarageRubber", new Color(.05f, .05f, .055f), .25f);
            var board = Patterned("Pegboard", new Color(.74f, .6f, .42f), .3f, .1f, 256, GarageTextures.Pegboard);
            const float z = WallZ - .02f;
            Metric(Box(root, "Pegboard", new Vector3((ShelfLeft + 1.78f) / 2, (top + 2.12f) / 2, WallZ - .006f), new Vector3(1.78f - ShelfLeft + .1f, 2.12f - top, .012f), board));

            float y = Boards[0] - .075f;
            // Screwdrivers in a row, big to small.
            for (int i = 0; i < 6; i++)
            {
                float x = -1.02f + i * .05f, size = 1 - i * .07f;
                Rod(root, "DriverHandle", new Vector3(x, y, z), new Vector3(x, y - .085f * size, z), .024f * size, i % 2 == 0 ? orange : red);
                Rod(root, "DriverShaft", new Vector3(x, y - .085f * size, z), new Vector3(x, y - .085f * size - .12f * size, z), .006f, steel);
            }
            // Open-ended wrenches.
            for (int i = 0; i < 5; i++)
            {
                float length = 170 - i * 18, width = 13 - i * 1.1f;
                var mesh = PartMeshes.Get($"Garage wrench {i}", () => Wrench(length, width));
                Model(root, "Wrench", mesh, steel, new Vector3(-.66f + i * .045f, y - .0005f * length, z - .004f)).localRotation = Quaternion.Euler(-90, 0, 0);
            }
            // Pliers: two handles and a jaw.
            for (int i = 0; i < 3; i++)
            {
                float x = .3f + i * .085f;
                var grip = i == 0 ? red : i == 1 ? blue : orange;
                foreach (int s in new[] { -1, 1 })
                {
                    Rod(root, "PliersGrip", new Vector3(x + s * .008f, y - .075f, z), new Vector3(x + s * .026f, y - .19f, z), .014f, grip);
                    Rod(root, "PliersJaw", new Vector3(x - s * .006f, y - .075f, z), new Vector3(x - s * .003f, y - .01f, z), .012f, steel);
                }
                Cyl(root, "PliersPin", new Vector3(x, y - .072f, z), new Vector3(.024f, .008f, .024f), steel).localRotation = Quaternion.Euler(90, 0, 0);
            }
            // Rolls of tape on a peg.
            var roll = PartMeshes.Get("Garage tape", () => PartMeshes.Lathe(36, V(28, 0), V(48, 0), V(48, 19), V(28, 19), V(28, 0)));
            foreach (var (x, colour) in new[] { (-.36f, black), (-.25f, blue) })
                Model(root, "Tape", roll, colour, new Vector3(x, y - .07f, z + .01f)).localRotation = Quaternion.Euler(-90, 0, 0);
        }

        // Flat, along z: a bar with a slanted open jaw at each end.
        static PartMeshBuilder Wrench(float length, float width)
        {
            var b = PartMeshes.Plate(PartMeshes.RoundedRect(width * .75f, length - width * 2, 2), 4, .8f);
            foreach (int s in new[] { -1, 1 })
            {
                // A ring with a gap, as points round the head.
                float r = width * 1.05f, gap = width * .42f;
                var head = new List<Vector2>();
                for (int a = 30; a <= 330; a += 15) head.Add(new Vector2(Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad)) * r);
                head.Add(new Vector2(-gap, r * .1f));
                head.Add(new Vector2(gap, r * .1f));
                head.Reverse();
                b.Append(PartMeshes.Plate(PartMeshes.Move(head.ToArray(), Vector2.zero, 15), 5, .6f), new Vector3(0, -.5f, s * (length / 2 - width)), Quaternion.Euler(0, s > 0 ? 0 : 180, 0));
            }
            return b;
        }

        // ---- the parts on the wall ----

        sealed class Item
        {
            public string Id;
            public int Tag;
            public ShelfPart Part;
            public Transform Model;
            public Vector3 Size; // as it lies or hangs
            public float Cell;   // width of its place
        }

        /// <summary>
        /// Shelves and pegs with every choice of every slot. Models are copies of the bench drone's own, so a part looks
        /// the same on the shelf and on the drone. Returns a stand per definition, in the given order, and its size for the camera.
        /// </summary>
        internal static (PartStand[] stands, Bounds[] places) Shelves(PartDefinition[] parts, AssemblyBench bench, Material hover)
        {
            var root = new GameObject("PartsWall").transform;
            var frame = Surface("CabinetEnamel", new Color(.10f, .22f, .29f), .42f, .32f);
            var led = Surface("ShelfLight", Color.white, .5f, 0, new Color(1.5f, 1.4f, 1.15f));
            var steel = Surface("Steel", new Color(.7f, .72f, .75f), .7f, .9f);
            var mat = Surface("ShelfFelt", new Color(.49f, .56f, .59f), .08f);
            var back = Surface("ShelfBack", new Color(.62f, .72f, .76f), .15f, 0, new Color(.08f, .11f, .13f));

            var tags = parts.SelectMany(p => p.data.choices.Select((c, i) => (i + 1, c.displayName))).ToArray();
            if (tags.Length > GarageTextures.TagColumns * GarageTextures.TagRows) throw new System.InvalidOperationException("More parts than the label sheet holds.");
            var paper = CrispPicture("ShelfTagsV2", () => GarageTextures.Tags(tags), .22f);
            var slots = parts.Select(p => p.data.slot).ToArray();
            var english = CrispPicture("ShelfSignsEnV2", () => Painted(Language.English, slots));
            var turkish = CrispPicture("ShelfSignsTrV2", () => Painted(Language.Turkish, slots));

            var arabic = GameTextBuilder.SignSheet(root, slots, GarageTextures.SignColumns, GarageTextures.SignRows);

            var items = new Dictionary<string, Item[]>();
            int tag = 0;
            foreach (var p in parts)
                items[p.data.slot] = p.data.choices.Select(c => Take(root, bench, p.data.slot, c, tag++)).ToArray();

            var stands = new PartStand[parts.Length];
            var places = new Bounds[parts.Length];
            var signs = new Renderer[parts.Length];
            void Stand(string slot, Bounds place, float signTop, bool lightsAll)
            {
                int i = System.Array.IndexOf(slots, slot);
                var stand = Group(root, slot, Vector3.zero).gameObject.AddComponent<PartStand>();
                float front = lightsAll ? place.min.z : WallZ - .02f;
                float signWidth = GarageTextures.SignMm.x / 1000, signHeight = GarageTextures.SignMm.y / 1000;
                signs[i] = Sheet(stand.transform, "Sign", new Vector3(place.center.x, signTop - signHeight / 2, front - .004f), GarageTextures.SignMm,
                    $"Garage sign v2 {i}", GarageTextures.Uv(i, GarageTextures.SignColumns, GarageTextures.SignRows), english);
                Box(stand.transform, "SignBack", new Vector3(place.center.x, signTop - signHeight / 2, front), new Vector3(signWidth, signHeight, .006f), steel);
                var strip = NoShadow(Box(stand.transform, "Light", new Vector3(place.center.x, signTop + .003f, front + .004f), new Vector3(lightsAll ? place.size.x - .012f : signWidth, .005f, .012f), led));
                var (eye, _, angle) = ViewOf(place);
                foreach (var item in items[slot])
                {
                    item.Part.transform.SetParent(stand.transform, true);
                    // Under the pointer it comes towards the eye until it is a third of the picture high, whatever its size.
                    var middleOf = HangarPartModels.WorldBounds(item.Model).center;
                    float size = Mathf.Max(item.Size.x, item.Size.y, item.Size.z), away = Vector3.Distance(eye, middleOf);
                    float near = Mathf.Clamp(size / .36f / (2 * Mathf.Tan(angle * Mathf.Deg2Rad / 2)), .16f + size / 2, away - .05f);
                    var there = Vector3.Lerp(eye, middleOf, near / away);
                    // Clear of the panels at both sides.
                    float wideAt = near * Mathf.Tan(angle * Mathf.Deg2Rad / 2) * Aspect, centre = eye.x + wideAt * FreeMiddle, aside = Mathf.Max(0, wideAt * Free - size / 2);
                    there.x = Mathf.Clamp(there.x, centre - aside, centre + aside);
                    item.Part.Configure(slot, item.Id, item.Model, there - middleOf, 60);
                }
                // Between the parts a click means the shelf.
                var hit = stand.gameObject.AddComponent<BoxCollider>();
                (hit.center, hit.size) = (new Vector3(place.center.x, place.center.y, WallZ - .02f), new Vector3(place.size.x, place.size.y, .02f));
                stand.Configure(parts[i], strip.GetComponent<Renderer>(), hover, items[slot].Select(x => x.Part).ToArray());
                (stands[i], places[i]) = (stand, place);
            }

            // Shelves.
            float middle = ShelfLeft + ShelfWidth / 2, depth = WallZ - ShelfFrontZ;
            foreach (float y in Boards)
            {
                Metric(Box(root, "Board", new Vector3(middle, y - Board / 2, ShelfFrontZ + depth / 2), new Vector3(ShelfWidth + .04f, Board, depth), frame));
                // Level with the board: whatever lies behind it can be seen. It carries the labels.
                Metric(Box(root, "Rail", new Vector3(middle, y - Rail / 2, ShelfFrontZ - .006f), new Vector3(ShelfWidth + .04f, Rail, .012f), frame));
            }
            // A cabinet: closed behind, its boards covered with felt.
            float lowest = Boards[0], highest = Boards[Boards.Length - 1];
            Box(root, "Back", new Vector3(middle, (lowest + highest) / 2, WallZ - .0145f), new Vector3(ShelfWidth, highest - lowest, .004f), back);
            for (int row = 0; row < Rows.Length - 1; row++)
                Box(root, "Mat", new Vector3(middle, Boards[row] + MatThick / 2, ShelfFrontZ + depth / 2 - .003f), new Vector3(ShelfWidth, MatThick, depth - .02f), mat);
            foreach (int s in new[] { -1, 1 })
            {
                float postX = middle + s * (ShelfWidth / 2 + .03f);
                float centreY = (lowest + highest - Rail) / 2;
                float height = highest - lowest + Rail;
                Box(root, "Side", new Vector3(postX, centreY, ShelfFrontZ + depth / 2),
                    new Vector3(.022f, height, depth), frame);
                // Folded front flanges cover the rail ends, outside the numbered tags.
                Box(root, "Flange", new Vector3(postX, centreY, ShelfFrontZ - .008f),
                    new Vector3(.05f, height, .016f), frame);
                foreach (float y in Boards)
                    Cyl(root, "RailBolt", new Vector3(postX, y - Rail / 2, ShelfFrontZ - .018f),
                        new Vector3(.014f, .004f, .014f), steel).localRotation = Quaternion.Euler(90, 0, 0);
            }
            for (int row = 0; row < Rows.Length; row++)
            {
                bool top = row == Rows.Length - 1;
                float floor = Boards[row], ceiling = top ? floor + .2f : Boards[row + 1] - Rail;
                var line = Rows[row].SelectMany(s => items[s]).ToArray();
                // The places share the board in proportion to what stands on them.
                float stretch = ShelfWidth / line.Sum(i => i.Cell), x = ShelfLeft;
                // A crowded board gets smaller tags, so neighbours never cover each other.
                float tagScale = Mathf.Min(1, stretch);
                foreach (var slot in Rows[row])
                {
                    float from = x;
                    bool leans = Leaning.Contains(slot);
                    // One sloping ledge for all the boards of the slot.
                    const float ledgeZ = ShelfFrontZ + .062f;
                    if (leans)
                    {
                        float width = items[slot].Sum(i => i.Cell) * stretch - .014f;
                        var slope = Quaternion.Euler(-LeanDegrees, 0, 0);
                        var foot = new Vector3(x + width / 2 + .007f, floor + MatThick, ledgeZ);
                        var ledge = Box(root, "Ledge", foot + slope * new Vector3(0, -.0035f, LedgeHeight / 2), new Vector3(width, .006f, LedgeHeight), mat);
                        ledge.localRotation = slope;
                    }
                    foreach (var item in items[slot])
                    {
                        float cell = item.Cell * stretch;
                        float tall = item.Size.y + (top ? .06f : .02f);
                        if (tall > ceiling - floor) throw new System.InvalidOperationException($"{item.Id} is too tall for its shelf ({item.Size.y:0.000} m).");
                        // All stand in line along the front of the board; the boards lean on their ledge, the propellers hang on pegs.
                        float behind = top ? WallZ - .02f - item.Size.z / 2 : leans ? ledgeZ : Mathf.Min(ShelfFrontZ + .035f + item.Size.z / 2, WallZ - .02f - item.Size.z / 2);
                        float low = floor + (top ? .05f : MatThick);
                        if (top) Rod(root, "Peg", new Vector3(x + cell / 2, low + item.Size.y / 2, WallZ), new Vector3(x + cell / 2, low + item.Size.y / 2, behind), .006f, steel);
                        Settle(item, new Vector3(x + cell / 2, low, behind), new Vector3(cell, ceiling - floor, depth),
                            paper, new Vector3(x + cell / 2, floor - Rail / 2, ShelfFrontZ - .0135f), labelScale: tagScale, leansAt: leans ? low : (float?)null);
                        x += cell;
                        // A low lip between neighbours.
                        if (!top && item != items[slot].Last())
                            Metric(Box(root, "Lip", new Vector3(x, floor + .014f, ShelfFrontZ + .075f), new Vector3(.004f, .028f, .15f), frame));
                    }
                    Stand(slot, MinMax(new Vector3(from, floor - Rail, ShelfFrontZ - .012f), new Vector3(x, ceiling, WallZ)), top ? floor + .165f : ceiling - .006f, !top);
                    if (x < ShelfLeft + ShelfWidth - .01f)
                        Metric(Box(root, "Divider", new Vector3(x, (floor + ceiling) / 2, ShelfFrontZ + depth / 2), new Vector3(.012f, ceiling - floor, depth), frame));
                }
            }

            // Frames hang on the pegboard, the largest on top, each with its label between the rear arms.
            var frames = items["frame"].OrderByDescending(i => i.Size.x).ToArray();
            var hung = new[] { frames.Skip(2).ToArray(), frames.Take(2).ToArray() };
            float left = ShelfLeft + ShelfWidth + .06f, wide = hung.Max(r => r.Sum(i => i.Cell)), level = .86f;
            const float bottom = .86f;
            foreach (var row in hung)
            {
                float tall = row.Max(i => i.Size.y), stretch = wide / row.Sum(i => i.Cell), x = left;
                foreach (var item in row)
                {
                    float cell = item.Cell * stretch, low = level + (tall - item.Size.y) / 2;
                    // Between the rear arms, or under a frame that is no larger than its label.
                    float labelled = item.Size.y < .3f ? low - .04f : low + item.Size.y * .13f;
                    Settle(item, new Vector3(x + cell / 2, low, WallZ - .02f - item.Size.z / 2), new Vector3(cell, tall + .05f, Mathf.Max(.06f, item.Size.z + .02f)),
                        paper, new Vector3(x + cell / 2, labelled, WallZ - .024f - item.Size.z), level, 1.6f);
                    float peg = low + item.Size.y * .5f;
                    Rod(root, "Peg", new Vector3(x + cell / 2, peg, WallZ), new Vector3(x + cell / 2, peg, WallZ - .03f), .006f, steel);
                    x += cell;
                }
                level += tall + .03f;
            }
            Stand("frame", MinMax(new Vector3(left, bottom, WallZ - .03f), new Vector3(left + wide, level + .05f, WallZ)), level + .05f, false);

            root.gameObject.AddComponent<WorkshopSign>().Configure(signs, english, turkish, arabic);
            root.gameObject.AddComponent<PartsWall>().Configure(bench, parts.SelectMany(p => items[p.data.slot].Select(i => i.Part)).ToArray());
            return (stands, places);
        }

        // What the bench panel and the info card leave free between them, as shares of half the screen's width (BenchPanel.uss, InfoCard.uss).
        internal const float Aspect = 16f / 9, FreeLeft = -.46f, FreeRight = .387f;
        const float Free = (FreeRight - FreeLeft) / 2 * .97f, FreeMiddle = (FreeRight + FreeLeft) / 2;

        /// <summary>
        /// The camera in front of one shelf, from a little above: the shelf fills the space between the bench panel and
        /// the info card.
        /// </summary>
        internal static (Vector3 at, Quaternion turn, float fieldOfView) ViewOf(Bounds place)
        {
            const float angle = 38;
            var turn = Quaternion.Euler(7, 0, 0);
            float half = Mathf.Max(place.size.y * .62f, place.size.x / 2 / (Aspect * Free));
            var front = new Vector3(place.center.x, place.center.y, place.min.z);
            var aside = Vector3.right * (FreeMiddle * half * Aspect);
            return (front - aside - turn * Vector3.forward * BenchFocusMath.Distance(half, angle), turn, angle);
        }

        static PartCanvas Painted(Language language, string[] slots)
        {
            var before = Loc.Current;
            Loc.Set(language);
            try { return GarageTextures.Signs(slots); }
            finally { Loc.Set(before); }
        }

        // A copy of the part's own model on the bench drone, turned the way it is shown on the shelf.
        static Item Take(Transform root, AssemblyBench bench, string slot, PartChoice choice, int tag)
        {
            var visual = bench.Mounts.Where(m => m.slot == slot).Select(m => m.referenceId == choice.id ? m.visual : m.variants.FirstOrDefault(v => v.partId == choice.id)?.visual)
                .FirstOrDefault(v => v) ?? throw new System.InvalidOperationException($"No model for {choice.id}.");
            var holder = Group(root, "Part_" + choice.id, Vector3.zero);
            var model = Group(holder, "Model", Vector3.zero);
            var mm = Group(model, "Millimetres", Vector3.zero);
            mm.localScale = Vector3.one * .001f;
            var copy = Object.Instantiate(visual, mm).transform;
            copy.name = "Visual";
            copy.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            copy.gameObject.SetActive(true);
            foreach (var glow in copy.GetComponentsInChildren<LightGlow>(true)) Object.DestroyImmediate(glow);
            // A part on the shelf is as it comes from the shop: the insulating tape under a power board and the damper under a
            // flight controller are fitted on the bench (#199, #194), so the shelf (and the quiz, which copies it) shows neither.
            var bare = new[] { HangarPartModels.RiserName, DroneBuildView.InsulationName, DroneBuildView.DamperName };
            foreach (var extra in copy.GetComponentsInChildren<Transform>(true).Where(t => bare.Contains(t.name)).ToArray())
                if (extra) Object.DestroyImmediate(extra.gameObject);
            // Wires between a motor and its ESC belong to the drone: they follow both parts and make no sense alone.
            foreach (var lead in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(s => s.gameObject)
                .Concat(copy.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Hole" && t.Find("Bullet")).Select(t => t.gameObject))
                .Concat(copy.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "MotorWire").Select(f => f.gameObject)).ToArray())
                if (lead) Object.DestroyImmediate(lead);
            bool hangs = slot == "frame" || slot == "propeller";
            var turn = hangs ? Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, 180, 0) // seen from above, the front up
                : Leaning.Contains(slot) ? Quaternion.Euler(-LeanDegrees, 0, 0) * Quaternion.Euler(0, 180, 0) : Quaternion.identity;
            mm.localRotation = turn;
            var size = HangarPartModels.WorldBounds(copy).size;
            if (slot == "propeller" && size.y > size.x)
            {
                mm.localRotation = Quaternion.Euler(0, 0, 90) * turn; // lies along the shelf
                size = HangarPartModels.WorldBounds(copy).size;
            }
            float label = GarageTextures.TagMm.x / 1000 + .008f;
            return new Item { Id = choice.id, Tag = tag, Model = model, Size = size, Cell = Mathf.Max(size.x + .016f, label), Part = holder.gameObject.AddComponent<ShelfPart>() };
        }

        // Puts a part in its place, its lowest point at `at`, its label in front of it.
        static void Settle(Item item, Vector3 at, Vector3 cell, Material paper, Vector3 label, float? from = null, float labelScale = 1, float? leansAt = null)
        {
            item.Part.transform.position = at;
            var bounds = HangarPartModels.WorldBounds(item.Model);
            // The model turns about its own middle.
            item.Model.GetChild(0).position += at - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            if (leansAt is float foot)
            {
                // Its back on the ledge, which rises from (foot, at.z): the part's point furthest back touches it.
                var outwards = Quaternion.Euler(-LeanDegrees, 0, 0) * Vector3.up;
                float gap = float.PositiveInfinity;
                foreach (var f in item.Model.GetComponentsInChildren<MeshFilter>())
                    foreach (var v in f.sharedMesh.vertices)
                        gap = Mathf.Min(gap, Vector3.Dot(f.transform.TransformPoint(v) - new Vector3(0, foot, at.z), outwards));
                item.Model.GetChild(0).position += Vector3.forward * (gap / -outwards.z);
            }
            var hit = item.Part.gameObject.AddComponent<BoxCollider>();
            float low = from ?? at.y;
            hit.center = new Vector3(0, low + cell.y / 2 - at.y, 0);
            hit.size = new Vector3(cell.x - .004f, cell.y, Mathf.Min(cell.z, .2f));
            Sheet(item.Part.transform, "Label", label - at, GarageTextures.TagMm * labelScale, $"Garage label v2 {item.Tag} {labelScale}",
                GarageTextures.Uv(item.Tag, GarageTextures.TagColumns, GarageTextures.TagRows), paper);
        }

        // ---- helpers ----

        static Vector2 V(float x, float y) => new Vector2(x, y);
        static Vector3 Mm(float x, float y, float z) => new Vector3(x, y, z);

        static Bounds MinMax(Vector3 min, Vector3 max)
        {
            var b = new Bounds();
            b.SetMinMax(min, max);
            return b;
        }

        static Transform Group(Transform parent, string name, Vector3 at)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = at;
            return group;
        }

        static Transform Metric(Transform box)
        {
            MetricUv.Apply(box.GetComponent<MeshFilter>());
            return box;
        }

        static Transform NoShadow(Transform t)
        {
            t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        // A generated mesh in millimetres.
        static Transform Model(Transform parent, string name, Mesh mesh, Material material, Vector3 at)
        {
            var t = Group(parent, name, at);
            t.localScale = Vector3.one * .001f;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return t;
        }

        // A flat sheet facing the learner that shows one part of a texture.
        static Renderer Sheet(Transform parent, string name, Vector3 at, Vector2 sizeMm, string key, Rect uv, Material material)
        {
            var mesh = PartMeshes.Get(key, () =>
            {
                var b = new PartMeshBuilder();
                float x = sizeMm.x / 2, y = sizeMm.y / 2;
                Vector3 tl = new Vector3(-x, y), tr = new Vector3(x, y), br = new Vector3(x, -y), bl = new Vector3(-x, -y);
                Vector2 utl = new Vector2(uv.xMin, uv.yMax), utr = uv.max, ubr = new Vector2(uv.xMax, uv.yMin), ubl = uv.min;
                b.Triangle(tl, tr, br, utl, utr, ubr);
                b.Triangle(tl, br, bl, utl, ubr, ubl);
                return b;
            });
            return Model(parent, name, mesh, material, at).GetComponent<Renderer>();
        }

        // Printed signs and labels need full resolution and high-quality compression so small lettering stays crisp.
        static Material CrispPicture(string name, System.Func<PartCanvas> paint, float smoothness = .35f)
        {
            var material = Picture(name, paint, smoothness);
            string path = AssetDatabase.GetAssetPath(material.GetTexture("_BaseMap"));
            if (!string.IsNullOrEmpty(path) && AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                if (importer.maxTextureSize < 4096 || importer.textureCompression != TextureImporterCompression.CompressedHQ
                    || importer.filterMode != FilterMode.Trilinear || importer.anisoLevel < 16)
                {
                    importer.maxTextureSize = 4096;
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                    importer.filterMode = FilterMode.Trilinear;
                    importer.anisoLevel = 16;
                    importer.SaveAndReimport();
                    material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
                }
            }
            return material;
        }
    }
}
