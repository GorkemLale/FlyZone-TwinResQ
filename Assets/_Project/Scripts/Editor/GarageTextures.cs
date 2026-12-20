using System.Linq;
using FlyZone.UI;
using FlyZone.Core.Text;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>The garage's surfaces, signs and labels, painted in code: no imported images.</summary>
    internal static class GarageTextures
    {
        /// <summary>Sanded planks, the grain along x: one square metre, five planks wide.</summary>
        internal static SurfaceMap Planks(int size) => SurfaceTextures.Paint(size, (u, v) =>
        {
            const int planks = 5;
            int plank = Mathf.Min(planks - 1, (int)(v * planks));
            float across = v * planks - plank;
            // Each plank has its own tone and its own stretch of grain; the lines wander a little along the plank.
            float tone = Noise(plank, 0, planks, 1, 71);
            float wander = SurfaceTextures.Fbm(u, plank / (float)planks, 5, 2, 72 + plank) * .06f;
            float grain = Noise(u * 6 + plank * 2, (v + wander) * 130, 6, 130, 73);
            float fine = Noise(u * 24, v * 420, 24, 420, 74);
            float ring = Mathf.Abs(Mathf.Sin((across + wander * 6 + .22f * Noise(u * 3, plank, 3, planks, 75)) * 19));
            float shade = Mathf.Lerp(.74f, 1, tone) * Mathf.Lerp(.84f, 1.04f, grain) * Mathf.Lerp(.92f, 1.03f, fine) * Mathf.Lerp(.9f, 1, ring);
            float seam = Mathf.Min(across, 1 - across) * .2f; // metres
            float gap = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.0008f, .0028f, seam));
            shade *= 1 - .6f * gap;
            return (new Color(shade, shade * Mathf.Lerp(.9f, .96f, tone), shade * Mathf.Lerp(.74f, .86f, tone)), .7f + .12f * grain - .7f * gap);
        });

        /// <summary>Painted concrete blocks in running bond, 400 × 200 mm: a tile 0.8 m square.</summary>
        internal static SurfaceMap Blocks(int size) => SurfaceTextures.Paint(size, (u, v) =>
        {
            float row = v * 4;
            int r = (int)row;
            float x = Mathf.Repeat(u * 2 + (r % 2) * .5f, 1), y = row - r;
            float edge = Mathf.Min(Mathf.Min(x, 1 - x) * .4f, Mathf.Min(y, 1 - y) * .2f); // metres
            // Slight variation in the painted mortar edge, continuous across tiles.
            float wear = .002f * (SurfaceTextures.Fbm(u, v, 36, 3, 83) - .5f);
            float joint = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.002f, .008f, edge + wear));
            float grain = SurfaceTextures.Fbm(u, v, 60, 3, 81), stain = SurfaceTextures.Fbm(u, v, 3, 3, 82);
            float shade = Mathf.Lerp(.9f, 1, stain) * Mathf.Lerp(.93f, 1.02f, grain) * (1 - .11f * joint);
            return (new Color(shade, shade, shade), .75f + .16f * grain - .45f * joint);
        });

        /// <summary>Hardboard with a hole every 25 mm: a tile 0.1 m square.</summary>
        internal static SurfaceMap Pegboard(int size) => SurfaceTextures.Paint(size, (u, v) =>
        {
            float x = Mathf.Repeat(u * 4, 1) - .5f, y = Mathf.Repeat(v * 4, 1) - .5f;
            float r = Mathf.Sqrt(x * x + y * y) * 25; // millimetres
            float hole = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.2f, 2.9f, r));
            float shade = Mathf.Lerp(.95f, 1.02f, SurfaceTextures.Fbm(u, v, 16, 2, 91)) * (1 - .82f * hole);
            return (new Color(shade, shade, shade), 1 - hole);
        });

        static float Noise(float x, float y, int periodX, int periodY, int seed) => TileableNoise.Sample(x, y, periodX, periodY, seed);

        // ---- signs ----

        internal const int SignColumns = 3, SignRows = 4, TagColumns = 6, TagRows = 8;
        internal static readonly Vector2 SignMm = new Vector2(250, 40), TagMm = new Vector2(100, 33);

        static Vector2 Cell(int i, int columns, int rows, Vector2 size) =>
            new Vector2((i % columns - (columns - 1) / 2f) * size.x, ((rows - 1) / 2f - i / columns) * size.y);

        /// <summary>Where cell i of a sheet lies in its texture.</summary>
        internal static Rect Uv(int i, int columns, int rows) =>
            new Rect(i % columns / (float)columns, (rows - 1 - i / columns) / (float)rows, 1f / columns, 1f / rows);

        /// <summary>What a shelf's sign says, in the language that is set.</summary>
        internal static string SignText(string slot) => GarageSigns.Text(slot);

        /// <summary>The shelves' signs on one sheet, in the language that is set: white on dark blue enamel.</summary>
        internal static PartCanvas Signs(string[] slots)
        {
            var sheet = new PartCanvas(SignMm.x * SignColumns, SignMm.y * SignRows, 2048, 4 * 109, new Color(.05f, .12f, .2f));
            for (int i = 0; i < slots.Length; i++)
            {
                var at = Cell(i, SignColumns, SignRows, SignMm);
                sheet.Frame(at, SignMm - Vector2.one * 7, 1.1f, new Color(.96f, .65f, .14f), 4);
                sheet.Text(SignText(slots[i]), at, 15, new Color(.97f, .98f, 1), .17f, maxWidth: SignMm.x - 26);
            }
            return sheet;
        }

        /// <summary>The parts' labels on one sheet: the number key that picks the part, and its name in two lines.</summary>
        internal static PartCanvas Tags((int number, string name)[] tags)
        {
            var sheet = new PartCanvas(TagMm.x * TagColumns, TagMm.y * TagRows, 2048, 901, new Color(.96f, .95f, .9f));
            var ink = new Color(.09f, .1f, .12f);
            for (int i = 0; i < tags.Length; i++)
            {
                var at = Cell(i, TagColumns, TagRows, TagMm);
                sheet.Rect(at + new Vector2(-39, 0), new Vector2(22, 33), new Color(.95f, .6f, .1f));
                sheet.Text(tags[i].number.ToString(), at + new Vector2(-39, 0), 17, ink, .2f);
                var (first, second) = Split(Writable(tags[i].name));
                sheet.Text(first, at + new Vector2(11, second.Length > 0 ? 7 : 0), 8.6f, ink, .17f, maxWidth: 72);
                sheet.Text(second, at + new Vector2(11, -7.5f), 8.6f, ink, .17f, maxWidth: 72);
            }
            return sheet;
        }

        internal static string Writable(string text) => new string(text.Select(c => PartCanvas.CanWrite(c.ToString()) ? c : ' ').ToArray());

        /// <summary>Two lines of about the same length.</summary>
        internal static (string first, string second) Split(string name)
        {
            var words = name.Split(' ').Where(w => w.Length > 0).ToArray();
            string First(int n) => string.Join(" ", words.Take(n));
            string Rest(int n) => string.Join(" ", words.Skip(n));
            if (words.Length < 2) return (First(1), "");
            int best = Enumerable.Range(1, words.Length - 1).OrderBy(n => Mathf.Max(First(n).Length, Rest(n).Length)).First();
            return (First(best), Rest(best));
        }

        /// <summary>A workshop poster: the drone from above and which way each propeller turns, as the pre-flight check shows it.</summary>
        internal static PartCanvas Poster()
        {
            var blue = new Color(.07f, .22f, .4f);
            var line = new Color(.85f, .93f, 1);
            var accent = new Color(1, .68f, .2f);
            var c = new PartCanvas(420, 594, 840, 1188, blue);
            for (int x = -200; x <= 200; x += 20) c.Line(new Vector2(x, -290), new Vector2(x, 290), .4f, new Color(.2f, .38f, .58f));
            for (int y = -280; y <= 280; y += 20) c.Line(new Vector2(-205, y), new Vector2(205, y), .4f, new Color(.2f, .38f, .58f));
            c.Frame(Vector2.zero, new Vector2(396, 570), 2, line);
            c.Text("FLYZONE", new Vector2(0, 245), 34, line, .16f);
            c.Text("ZD550", new Vector2(0, 205), 15, accent);
            for (int i = 0; i < 4; i++)
            {
                var dir = new Vector2(i % 3 == 0 ? 1 : -1, i < 2 ? 1 : -1);
                var motor = dir * 95 + Vector2.up * 10;
                c.Line(Vector2.up * 10, motor, 7, line);
                c.Ring(motor, 112, 1.6f, line);
                c.Dot(motor, 24, line);
                c.Dot(motor, 15, blue);
                // Front left and rear right turn clockwise.
                bool clockwise = dir.x * dir.y < 0;
                for (int k = 0; k < 2; k++)
                {
                    float a = (k * 180 + 40) * Mathf.Deg2Rad, s = clockwise ? -1 : 1;
                    var tip = motor + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 56;
                    var along = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * s;
                    var side = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    c.Polygon(accent, tip + along * 14, tip + side * 8 - along * 3, tip - side * 8 - along * 3);
                }
            }
            c.Rect(Vector2.up * 10, new Vector2(62, 84), line, 8);
            c.Polygon(accent, new Vector2(0, 40), new Vector2(13, 14), new Vector2(-13, 14));
            c.Line(new Vector2(-95, -165), new Vector2(95, -165), 1.4f, line);
            foreach (int s in new[] { -1, 1 }) c.Line(new Vector2(95 * s, -158), new Vector2(95 * s, -172), 1.4f, line);
            c.Text("550 MM", new Vector2(0, -182), 13, line);
            c.Text("3.0 KG   6S   14 X 4.8", new Vector2(0, -232), 13, line);
            return c;
        }
    }
}
