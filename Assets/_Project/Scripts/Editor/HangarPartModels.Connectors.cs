using System.Collections.Generic;
using UnityEngine;

namespace FlyZone.EditorTools
{
    // The yellow XT power connectors. No bare metal sticks out of either half: a pack carries the female one, whose gold
    // sockets sit inside the plastic, and the drone's side the male one, whose pins stand inside a plastic shroud.
    static partial class HangarPartModels
    {
        /// <summary>Sizes of an XT connector in millimetres.</summary>
        internal readonly struct XtSize
        {
            public readonly string Name;
            public readonly float Scale;
            XtSize(string name, float scale) { Name = name; Scale = scale; }

            // XT60: SparkFun's drawing for PRT-10474, 15.7 × 8.1 × 15.9 mm.
            public static readonly XtSize Xt60 = new XtSize("XT60", 1);
            // XT90: Amass' XT90H-M data sheet gives 21.3 × 10.7 × 30.7 mm with the back cover. TODO(human): it gives no
            // detail sizes, so the rest is the XT60 enlarged to that width.
            public static readonly XtSize Xt90 = new XtSize("XT90", 21.3f / 15.735f);

            public float Width => 15.735f * Scale;
            public float Thickness => 8.128f * Scale;
            public float Length => 15.875f * Scale;
            /// <summary>Length of the half that goes into the shroud, and the depth of the shroud.</summary>
            public float Nose => 8.25f * Scale;
            public float Pin => 3.5f * Scale;
            public float Cover => Scale > 1 ? 9 : 0;
            /// <summary>Where a contact sits along the width. Plus is on the straight side, minus on the pointed side.</summary>
            public float Contact(bool plus) => (plus ? -3.7f : 3.3f) * Scale;
        }

        // Straight at one end (-x) and pointed at the other, so it cannot go in the wrong way round.
        static Vector2[] XtOutline(XtSize xt, float inset, bool groove = false)
        {
            float a = xt.Width / 2 - inset, b = xt.Thickness / 2 - inset, tip = (1.25f - .3f * inset) * xt.Scale, taper = a - 3.7f * xt.Scale;
            var points = new List<Vector2> { new Vector2(a, -tip), new Vector2(a, tip), new Vector2(taper, b), new Vector2(-a, b), new Vector2(-a, -b) };
            if (groove)
            {
                float half = 1.1f * xt.Scale, deep = 1.3f * xt.Scale;
                points.AddRange(new[] { new Vector2(-half, -b), new Vector2(-half, -b + deep), new Vector2(half, -b + deep), new Vector2(half, -b) });
            }
            points.Add(new Vector2(taper, -b));
            return points.ToArray();
        }

        /// <summary>One half of an XT connector. It starts at the given point, where the wires go in, and opens along +Y.</summary>
        static void XtConnector(Kit k, XtSize xt, bool male, Vector3 at, Quaternion rotation, Transform parent)
        {
            string name = xt.Name + (male ? " male" : " female");
            float s = xt.Scale, step = xt.Length - xt.Nose, wall = .7f * s;
            var plug = k.Group(male ? "XtMale" : "XtFemale", rotation, parent);
            plug.localPosition = at;
            if (xt.Cover > 0)
                k.Solid("Cover", name + " cover", () => PartMeshes.Plate(XtOutline(xt, .5f), xt.Cover, .8f), M.Xt90, parent: plug);
            float y = xt.Cover;
            k.Solid("Housing", name + " housing", () => PartMeshes.Plate(XtOutline(xt, 0), step, male ? 0 : .3f), M.Xt90, new Vector3(0, y, 0), parent: plug);
            if (male)
            {
                k.Solid("Shroud", name + " shroud", () => PartMeshes.Plate(XtOutline(xt, 0), xt.Nose, .15f, XtOutline(xt, wall - .1f)), M.Xt90, new Vector3(0, y + step, 0), parent: plug);
                foreach (bool plus in new[] { true, false })
                    k.Solid("Pin", name + " pin", () =>
                    {
                        // Split twice, so it springs in the socket.
                        var b = new PartMeshBuilder();
                        for (int q = 0; q < 4; q++)
                        {
                            var leaf = new List<Vector2> { Vector2.one * .25f * s };
                            for (int i = 0; i <= 4; i++)
                            {
                                float angle = (9 + i * 18) * Mathf.Deg2Rad;
                                leaf.Add(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * xt.Pin / 2);
                            }
                            b.Append(PartMeshes.Plate(leaf.ToArray(), xt.Nose - 1.2f * s, .25f), Vector3.zero, Quaternion.Euler(0, q * 90, 0));
                        }
                        return b;
                    }, M.Gold, new Vector3(xt.Contact(plus), y + step, 0), parent: plug);
            }
            else
            {
                float hole = xt.Pin + .9f * s;
                k.Solid("Nose", name + " nose", () => PartMeshes.Plate(XtOutline(xt, wall, groove: true), xt.Nose, .25f,
                    PartMeshes.Circle(hole, 24, new Vector2(xt.Contact(true), 0)), PartMeshes.Circle(hole, 24, new Vector2(xt.Contact(false), 0))),
                    M.Xt90, new Vector3(0, y + step, 0), parent: plug);
                k.Solid("Key", name + " key", () => PartMeshes.Box(new Vector3(1.25f * s, xt.Nose + s, 4 * s), .3f, .2f), M.Xt90, new Vector3(0, y + step, .4f * s), parent: plug);
                foreach (bool plus in new[] { true, false })
                {
                    // The socket ends just inside the plastic.
                    k.Solid("Socket", name + " socket", () => PartMeshes.Plate(PartMeshes.Circle(hole, 24), xt.Nose - .4f * s, 0, PartMeshes.Circle(xt.Pin, 24)), M.Gold,
                        new Vector3(xt.Contact(plus), y + step, 0), parent: plug);
                    k.Solid("SocketDepth", name + " socket depth", () => PartMeshes.Plate(PartMeshes.Circle(xt.Pin, 24), xt.Nose * .55f), M.Shadow,
                        new Vector3(xt.Contact(plus), y + step, 0), parent: plug);
                }
            }
            var plate = new Vector2(9, 4.6f) * s;
            k.Solid("Name", name + " name plain back", () => PartMeshes.Box(new Vector3(plate.x, .3f, plate.y), .4f, .1f).MapTop(plate.x, plate.y), M.Printed(xt.Name, () =>
            {
                var c = new PartCanvas(plate.x, plate.y, 256, 128, new Color(.8f, .62f, .05f));
                c.Text(xt.Name, Vector2.zero, plate.y * .62f, new Color(1, .86f, .25f), .17f, maxWidth: plate.x * .9f);
                return c;
            }), new Vector3(0, y + step / 2 + (male ? 1 : 0) * s, -xt.Thickness / 2 + .1f), Quaternion.LookRotation(Vector3.up, Vector3.back), plug);
        }
    }
}
