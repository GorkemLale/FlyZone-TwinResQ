using UnityEngine;
using static FlyZone.EditorTools.HangarLook;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// The garage's front wall behind the learner (#195), with a single sectional door and its ceiling opener, as in an
    /// ordinary home garage. Metres, in the garage's space (the bench at the origin, the learner looking along +Z), so the
    /// door is at the room's -Z end. Typical sizes for a single door, no maker's design: 2.4 m wide, 2.2 m high, four
    /// steel panels on rollers in tracks that bend under the ceiling, a torsion spring over the opening, and an opener
    /// on a rail along the middle.
    /// </summary>
    internal static class GarageDoorBuilder
    {
        internal const float Width = 2.4f, Height = 2.2f;
        const int Panels = 4;
        const float Panel = Height / Panels, Thick = .045f;
        // The tracks: vertical beside the opening, bent with this radius, then level under the ceiling.
        const float TrackGap = .07f, Bend = .3f, LevelLength = 2.3f, TrackX = Width / 2 + .06f;
        // The opener: its rail, how far back the motor hangs, and the rail's height.
        const float RailY = 2.43f, MotorZ = 3.25f;

        /// <summary>Builds the wall, the door and the opener under the garage root. <paramref name="z"/> is the wall's inner face.</summary>
        internal static void Build(Transform root, float z, float left, float right, float height, Material blocks, Material lower, Material trim)
        {
            var door = new GameObject("SectionalDoor").transform;
            door.SetParent(root, false);
            Wall(root, z, left, right, height, blocks, lower, trim);
            Door(door, z);
            Tracks(door, z, height);
            Spring(door, z);
            var opener = new GameObject("DoorOpener").transform;
            opener.SetParent(root, false);
            Opener(opener, z, height);
        }

        // The block wall round the opening, with a steel frame on its edge.
        static void Wall(Transform root, float z, float left, float right, float height, Material blocks, Material lower, Material trim)
        {
            const float dado = .95f, thick = .2f;
            var frame = Surface("DoorFrame", new Color(.8f, .81f, .8f), .45f, .3f);
            float jamb = Width / 2 + .03f;
            void Piece(float x0, float x1, float y0, float y1)
            {
                if (x1 - x0 < .01f || y1 - y0 < .01f) return;
                float mid = Mathf.Clamp(dado, y0, y1);
                if (mid > y0) NoShadowBox(root, "WallLower", new Vector3((x0 + x1) / 2, (y0 + mid) / 2, z - thick / 2), new Vector3(x1 - x0, mid - y0, thick), lower);
                if (y1 > mid) NoShadowBox(root, "Wall", new Vector3((x0 + x1) / 2, (mid + y1) / 2, z - thick / 2), new Vector3(x1 - x0, y1 - mid, thick), blocks);
            }
            Piece(left, -jamb, 0, height);
            Piece(jamb, right, 0, height);
            Piece(-jamb, jamb, Height + .03f, height);
            foreach (float s in new[] { -1, 1 })
                Box(root, "PaintLine", new Vector3(s * (jamb + (right - jamb) / 2), dado, z - thick / 2), new Vector3(right - jamb + .012f, .035f, thick + .012f), trim);
            // Steel angle round the opening.
            foreach (float s in new[] { -1, 1 })
                Box(root, "DoorJamb", new Vector3(s * (jamb - .02f), (Height + .03f) / 2, z + .005f), new Vector3(.04f, Height + .03f, .01f), frame);
            Box(root, "DoorHeader", new Vector3(0, Height + .01f, z + .005f), new Vector3(2 * jamb, .04f, .01f), frame);
        }

        static void NoShadowBox(Transform parent, string name, Vector3 at, Vector3 size, Material material)
        {
            var box = Box(parent, name, at, size, material);
            box.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Four panels, seen from inside: stiffening ribs, hinges at the joints, rollers at their ends, a seal, a handle.
        static void Door(Transform door, float z)
        {
            var steel = Surface("DoorPanel", new Color(.86f, .87f, .86f), .45f, .25f);
            var rib = Surface("DoorRib", new Color(.76f, .77f, .77f), .4f, .25f);
            var joint = Surface("DoorJoint", new Color(.18f, .19f, .2f), .3f);
            var zinc = Surface("Galvanized", new Color(.66f, .68f, .7f), .55f, .8f);
            var rubber = Surface("GarageRubber", new Color(.05f, .05f, .055f), .25f);
            var nylon = Surface("RollerNylon", new Color(.92f, .92f, .88f), .5f);
            var day = Surface("GarageDaylight", Color.white, .1f, 0, new Color(1.5f, 1.75f, 2.1f));
            float face = z + Thick; // the inside face
            float wide = Width + .06f;
            for (int i = 0; i < Panels; i++)
            {
                float y0 = i * Panel, y = y0 + Panel / 2;
                Box(door, "Panel", new Vector3(0, y, z + Thick / 2), new Vector3(wide, Panel - .006f, Thick), steel);
                // Two ribs pressed into each panel, and a stile at each end.
                foreach (float at in new[] { .3f, .7f })
                    Box(door, "Rib", new Vector3(0, y0 + Panel * at, face + .003f), new Vector3(wide - .1f, .018f, .006f), rib);
                foreach (float s in new[] { -1, 1 })
                    Box(door, "Stile", new Vector3(s * (wide / 2 - .03f), y, face + .006f), new Vector3(.05f, Panel - .03f, .012f), zinc);
                if (i > 0) Box(door, "Joint", new Vector3(0, y0, z + Thick / 2), new Vector3(wide, .006f, Thick + .002f), joint);
            }
            // Windows in the top panel: daylight outside.
            for (int w = 0; w < 4; w++)
            {
                float x = (w - 1.5f) * .52f, y = Height - Panel / 2;
                Box(door, "Window", new Vector3(x, y, z + Thick / 2), new Vector3(.4f, .18f, Thick + .004f), day);
                Box(door, "WindowFrame", new Vector3(x, y, face + .006f), new Vector3(.44f, .22f, .008f), joint);
                Box(door, "Window", new Vector3(x, y, face + .011f), new Vector3(.4f, .18f, .002f), day);
            }
            // Hinges at every joint: three across, the end ones carry a roller into the track.
            for (int j = 1; j <= Panels; j++)
            {
                float y = j == Panels ? Height - .06f : j * Panel;
                if (j < Panels)
                    foreach (float x in new[] { -.75f, 0, .75f })
                    {
                        Box(door, "Hinge", new Vector3(x, y, face + .008f), new Vector3(.07f, .1f, .01f), zinc);
                        Rod(door, "HingePin", new Vector3(x - .03f, y, face + .016f), new Vector3(x + .03f, y, face + .016f), .01f, zinc);
                    }
                foreach (float s in new[] { -1, 1 }) Roller(door, s, y, face, zinc, nylon);
            }
            foreach (float s in new[] { -1, 1 }) Roller(door, s, .08f, face, zinc, nylon);
            // The bottom seal and the lifting handle with its lock.
            Box(door, "BottomSeal", new Vector3(0, .008f, z + Thick / 2), new Vector3(wide, .016f, Thick + .012f), rubber);
            Box(door, "BottomBracket", new Vector3(-(wide / 2 - .05f), .06f, face + .01f), new Vector3(.07f, .1f, .014f), zinc);
            Box(door, "BottomBracket", new Vector3(wide / 2 - .05f, .06f, face + .01f), new Vector3(.07f, .1f, .014f), zinc);
            Rod(door, "Handle", new Vector3(-.12f, .32f, face + .045f), new Vector3(.12f, .32f, face + .045f), .022f, zinc);
            foreach (float s in new[] { -1, 1 })
                Rod(door, "HandlePost", new Vector3(s * .11f, .32f, face), new Vector3(s * .11f, .32f, face + .045f), .016f, zinc);
            Box(door, "LockPlate", new Vector3(0, .46f, face + .005f), new Vector3(.08f, .12f, .01f), zinc);
            Rod(door, "LockHandle", new Vector3(0, .46f, face + .01f), new Vector3(0, .46f, face + .05f), .018f, rubber);
            Rod(door, "LockHandle", new Vector3(-.05f, .46f, face + .05f), new Vector3(.05f, .46f, face + .05f), .02f, rubber);
        }

        // A roller on a bracket at the panel's end, its wheel in the track.
        static void Roller(Transform door, float side, float y, float face, Material zinc, Material nylon)
        {
            float x = side * (Width / 2 + .03f);
            Box(door, "RollerBracket", new Vector3(x - side * .03f, y, face + .012f), new Vector3(.08f, .09f, .012f), zinc);
            Rod(door, "RollerStem", new Vector3(x - side * .01f, y, face + TrackGap - .02f), new Vector3(TrackX + side * .005f - side * .0f, y, face + TrackGap - .02f), .01f, zinc);
            var wheel = Cyl(door, "Roller", new Vector3(side * TrackX, y, face + TrackGap - .02f), new Vector3(.05f, .01f, .05f), nylon);
            wheel.localRotation = Quaternion.Euler(0, 0, 90);
        }

        // Each track is a C-channel: up beside the opening, round the bend, then level under the ceiling, hung from it at the back.
        static void Tracks(Transform door, float z, float height)
        {
            var zinc = Surface("Galvanized", new Color(.66f, .68f, .7f), .55f, .8f);
            float c = z + Thick + TrackGap - .02f; // the track's centre line, where the rollers run
            foreach (float s in new[] { -1, 1 })
            {
                float x = s * TrackX;
                Box(door, "Track", new Vector3(x, Height / 2, c), new Vector3(.03f, Height, .07f), zinc);
                // The jamb bracket that holds it to the wall, three of them.
                foreach (float y in new[] { .35f, 1.1f, 1.85f })
                    Box(door, "TrackBracket", new Vector3(x + s * .03f, y, (z + c) / 2), new Vector3(.03f, .06f, c - z), zinc);
                // The bend, in short straight pieces.
                const int steps = 6;
                Vector3 At(int i)
                {
                    float a = i * Mathf.PI / 2 / steps;
                    return new Vector3(x, Height + Bend * Mathf.Sin(a), c + Bend * (1 - Mathf.Cos(a)));
                }
                for (int i = 0; i < steps; i++)
                {
                    Vector3 a = At(i), b = At(i + 1);
                    var piece = Box(door, "TrackBend", (a + b) / 2, new Vector3(.03f, (b - a).magnitude + .004f, .07f), zinc);
                    piece.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                }
                var start = At(steps);
                var end = start + Vector3.forward * LevelLength;
                Box(door, "TrackLevel", (start + end) / 2, new Vector3(.03f, .07f, LevelLength), zinc);
                // Angle iron from the back of the track up to the ceiling, and a brace back to the wall.
                Box(door, "TrackHanger", new Vector3(x, (start.y + height) / 2, end.z - .05f), new Vector3(.035f, height - start.y, .035f), zinc);
                Rod(door, "TrackBrace", new Vector3(x, start.y, start.z + .6f), new Vector3(x, height - .02f, start.z + .25f), .02f, zinc);
            }
        }

        // A shaft over the opening with the torsion spring and a cable drum at each end; a lifting cable down to the bottom bracket.
        static void Spring(Transform door, float z)
        {
            var steel = Surface("SpringSteel", new Color(.12f, .12f, .13f), .65f, .7f);
            var zinc = Surface("Galvanized", new Color(.66f, .68f, .7f), .55f, .8f);
            var cable = Surface("DoorCable", new Color(.5f, .52f, .55f), .5f, .7f);
            float y = Height + .17f, c = z + .1f;
            Rod(door, "SpringShaft", new Vector3(-TrackX - .02f, y, c), new Vector3(TrackX + .02f, y, c), .025f, zinc);
            Rod(door, "TorsionSpring", new Vector3(-.65f, y, c), new Vector3(-.06f, y, c), .06f, steel);
            Rod(door, "TorsionSpring", new Vector3(.06f, y, c), new Vector3(.65f, y, c), .06f, steel);
            foreach (float x in new[] { -.65f, .65f }) Rod(door, "SpringCone", new Vector3(x - .02f, y, c), new Vector3(x + .02f, y, c), .07f, zinc);
            Box(door, "CentreBearing", new Vector3(0, y, (z + c) / 2), new Vector3(.12f, .15f, c - z), zinc);
            foreach (float s in new[] { -1, 1 })
            {
                float x = s * (TrackX - .03f);
                Rod(door, "CableDrum", new Vector3(x - .03f, y, c), new Vector3(x + .03f, y, c), .1f, zinc);
                Box(door, "EndBearing", new Vector3(s * (TrackX + .02f), y, (z + c) / 2), new Vector3(.01f, .14f, c - z), zinc);
                Rod(door, "LiftCable", new Vector3(x, y - .05f, c - .04f), new Vector3(x, .08f, z + Thick + .02f), .004f, cable);
            }
        }

        // The opener: a rail along the middle, a carriage with the arm to the top panel, the motor unit hung from the ceiling,
        // its release cord, two safety sensors by the floor and a push button on the wall.
        static void Opener(Transform opener, float z, float height)
        {
            var housing = Surface("OpenerHousing", new Color(.88f, .89f, .9f), .4f);
            var dark = Surface("OpenerDark", new Color(.16f, .17f, .19f), .4f, .3f);
            var lens = Surface("OpenerLens", new Color(.95f, .93f, .85f), .8f);
            var zinc = Surface("Galvanized", new Color(.66f, .68f, .7f), .55f, .8f);
            var red = Surface("ReleaseRed", new Color(.8f, .08f, .06f), .4f);
            var cord = Surface("ReleaseCord", new Color(.75f, .1f, .08f), .2f);
            var white = Surface("GarageWhite", new Color(.88f, .88f, .85f), .35f);
            var led = Surface("SensorLed", new Color(.2f, .9f, .3f), .5f, 0, new Color(.3f, 1.6f, .5f));

            float front = z + .03f, motor = z + MotorZ;
            Box(opener, "HeaderBracket", new Vector3(0, RailY, z + .015f), new Vector3(.1f, .08f, .03f), zinc);
            Box(opener, "Rail", new Vector3(0, RailY, (front + motor) / 2), new Vector3(.035f, .045f, motor - front), zinc);
            // The motor unit: a housing with a light lens underneath, hung from the ceiling on two perforated straps.
            var unit = new Vector3(0, RailY - .04f, motor + .2f);
            Box(opener, "MotorHousing", unit, new Vector3(.32f, .17f, .42f), housing);
            Box(opener, "HousingBase", unit + Vector3.down * .09f, new Vector3(.3f, .02f, .4f), dark);
            Box(opener, "LightLens", unit + new Vector3(0, -.105f, .04f), new Vector3(.2f, .015f, .18f), lens);
            Box(opener, "Vent", unit + new Vector3(0, .02f, .212f), new Vector3(.2f, .06f, .004f), dark);
            foreach (float s in new[] { -1, 1 })
            {
                var foot = unit + new Vector3(s * .12f, .085f, 0);
                var top = new Vector3(s * .25f, height, unit.z);
                var strap = Box(opener, "HangingStrap", (foot + top) / 2, new Vector3(.03f, (top - foot).magnitude, .004f), zinc);
                strap.localRotation = Quaternion.FromToRotation(Vector3.up, top - foot);
            }
            Box(opener, "CeilingPlate", new Vector3(0, height - .003f, unit.z), new Vector3(.58f, .006f, .06f), zinc);
            // The carriage near the door, with its bent arm down to the bracket on the top panel.
            var carriage = new Vector3(0, RailY - .045f, z + .55f);
            Box(opener, "Carriage", carriage, new Vector3(.07f, .05f, .14f), dark);
            var bracket = new Vector3(0, Height - .12f, z + Thick + .02f);
            Box(opener, "DoorBracket", bracket + Vector3.back * .01f, new Vector3(.08f, .1f, .02f), zinc);
            var bend = new Vector3(0, carriage.y - .12f, carriage.z - .12f);
            Rod(opener, "Arm", carriage + Vector3.down * .02f, bend, .022f, zinc);
            Rod(opener, "Arm", bend, bracket, .022f, zinc);
            // The red release cord with its handle.
            Rod(opener, "ReleaseCord", carriage + Vector3.down * .025f, carriage + Vector3.down * .5f, .005f, cord);
            Rod(opener, "ReleaseHandle", carriage + Vector3.down * .5f, carriage + Vector3.down * .6f, .03f, red);
            // Safety sensors facing each other across the opening, just above the floor.
            foreach (float s in new[] { -1, 1 })
            {
                var eye = new Vector3(s * (TrackX + .01f), .14f, z + .17f);
                Box(opener, "SafetySensor", eye, new Vector3(.05f, .06f, .07f), dark);
                Box(opener, "SensorLed", eye + new Vector3(-s * .026f, .015f, 0), new Vector3(.003f, .01f, .01f), led);
            }
            // The wall button beside the door, with its wire running up to the ceiling.
            var button = new Vector3(TrackX + .4f, 1.3f, z + .012f);
            Box(opener, "WallButton", button, new Vector3(.07f, .11f, .024f), white);
            Box(opener, "ButtonKey", button + new Vector3(0, .01f, .014f), new Vector3(.04f, .04f, .008f), dark);
            Rod(opener, "ButtonWire", button + Vector3.up * .055f, new Vector3(button.x, height, button.z), .008f, white);
        }
    }
}
