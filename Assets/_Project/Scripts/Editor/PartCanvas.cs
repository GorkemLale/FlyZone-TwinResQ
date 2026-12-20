using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Paints the printed face of a part (labels, port names, arrows) in millimetres, smooth-edged, and saves it as
    /// a texture. The origin is the middle of the face, x to the right and y up. Text uses a small stroke font, so
    /// no font file is needed.
    /// </summary>
    internal sealed class PartCanvas
    {
        internal const string Folder = "Assets/_Project/Art/Textures/Hangar";

        readonly int width, height;
        readonly Color[] pixels;
        readonly Vector2 sizeMm, scale; // pixels per millimetre

        public PartCanvas(float widthMm, float heightMm, int width, int height, Color background)
        {
            this.width = width;
            this.height = height;
            sizeMm = new Vector2(widthMm, heightMm);
            scale = new Vector2(width / widthMm, height / heightMm);
            pixels = Enumerable.Repeat(background, width * height).ToArray();
        }

        internal Color[] Pixels => pixels;

        /// <summary>A square surface pattern as a canvas, to be stored as a texture.</summary>
        public static PartCanvas Of(int size, Color[] colours)
        {
            var canvas = new PartCanvas(1, 1, size, size, Color.black);
            colours.CopyTo(canvas.pixels, 0);
            return canvas;
        }

        public void Line(Vector2 a, Vector2 b, float thickness, Color color)
        {
            float r = thickness / 2;
            Paint(Vector2.Min(a, b) - Vector2.one * r, Vector2.Max(a, b) + Vector2.one * r, color, p =>
            {
                var ab = b - a;
                float t = ab.sqrMagnitude < 1e-8f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                return Vector2.Distance(p, a + ab * t) - r;
            });
        }

        public void Dot(Vector2 centre, float diameter, Color color) => Line(centre, centre, diameter, color);

        public void Ring(Vector2 centre, float diameter, float thickness, Color color)
        {
            var half = Vector2.one * (diameter + thickness) / 2;
            Paint(centre - half, centre + half, color, p => Mathf.Abs(Vector2.Distance(p, centre) - diameter / 2) - thickness / 2);
        }

        public void Rect(Vector2 centre, Vector2 size, Color color, float corner = 0) =>
            Paint(centre - size / 2, centre + size / 2, color, p => Box(p - centre, size / 2, corner));

        public void Frame(Vector2 centre, Vector2 size, float thickness, Color color, float corner = 0) =>
            Paint(centre - size / 2 - Vector2.one * thickness, centre + size / 2 + Vector2.one * thickness, color,
                p => Mathf.Abs(Box(p - centre, size / 2, corner)) - thickness / 2);

        static float Box(Vector2 p, Vector2 half, float corner)
        {
            var d = new Vector2(Mathf.Abs(p.x) - half.x + corner, Mathf.Abs(p.y) - half.y + corner);
            return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0) - corner;
        }

        /// <summary>A filled polygon, any winding.</summary>
        public void Polygon(Color color, params Vector2[] points)
        {
            var min = points.Aggregate(Vector2.Min);
            var max = points.Aggregate(Vector2.Max);
            Paint(min, max, color, p =>
            {
                bool inside = false;
                float edge = float.MaxValue;
                for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
                {
                    Vector2 a = points[i], b = points[j], ab = b - a;
                    edge = Mathf.Min(edge, Vector2.Distance(p, a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude))));
                    if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                }
                return inside ? -edge : edge;
            });
        }

        /// <summary>Centred text; the size is the height of a capital letter. Quarter turns read upwards.</summary>
        public void Text(string text, Vector2 centre, float size, Color color, float weight = .15f, bool upwards = false, float maxWidth = 0)
        {
            float unit = size / 6;
            float total = text.Sum(Advance) - Gap;
            float squeeze = maxWidth > 0 ? Mathf.Min(1, maxWidth / (total * unit)) : 1;
            float x = -total / 2;
            foreach (char c in text.ToUpperInvariant())
            {
                Marked.TryGetValue(c, out var mark);
                var strokes = Glyph(c).Split('|').Select(s => (s, drop: 3))
                    .Concat((mark.over ?? "").Split('|').Select(s => (s, 3))).Concat((mark.under ?? "").Split('|').Select(s => (s, 5)));
                foreach (var (stroke, drop) in strokes)
                {
                    var points = stroke.Split(',').Where(s => s.Length == 2)
                        .Select(s => new Vector2((x + s[0] - '0') * unit * squeeze, (s[1] - '0' - drop) * unit)).ToArray();
                    for (int i = 0; i < points.Length; i++)
                        points[i] = centre + (upwards ? new Vector2(-points[i].y, points[i].x) : points[i]);
                    for (int i = 0; i + 1 < points.Length; i++) Line(points[i], points[i + 1], size * weight, color);
                }
                x += Advance(c);
            }
        }

        const float Gap = 2;
        static float Advance(char c) => (c == 'I' || c == 'i' || c == 'İ' || c == 'ı' || c == '1' ? 3 : c == '.' || c == '\'' ? 1 : 4) + Gap;

        // Strokes on a 4 wide, 6 high grid: "xy" points joined by lines, strokes parted by "|".
        static readonly Dictionary<char, string> Strokes = new Dictionary<char, string>
        {
            ['A'] = "00,05,16,36,45,40|03,43", ['B'] = "00,06,36,45,44,33,03|33,42,41,30,00", ['C'] = "45,36,16,05,01,10,30,41",
            ['D'] = "00,06,26,44,42,20,00", ['E'] = "46,06,00,40|03,33", ['F'] = "46,06,00|03,33",
            ['G'] = "45,36,16,05,01,10,30,41,43,23", ['H'] = "00,06|40,46|03,43", ['I'] = "06,26|16,10|00,20", ['J'] = "46,41,30,10,01",
            ['K'] = "00,06|46,03,40", ['L'] = "06,00,40", ['M'] = "00,06,23,46,40", ['N'] = "00,06,40,46",
            ['O'] = "01,05,16,36,45,41,30,10,01", ['P'] = "00,06,36,45,44,33,03", ['Q'] = "01,05,16,36,45,41,30,10,01|22,40",
            ['R'] = "00,06,36,45,44,33,03|23,40", ['S'] = "45,36,16,05,04,13,33,42,41,30,10,01", ['T'] = "06,46|26,20",
            ['U'] = "06,01,10,30,41,46", ['V'] = "06,20,46", ['W'] = "06,10,23,30,46", ['X'] = "00,46|06,40", ['Y'] = "06,23,46|23,20",
            ['Z'] = "06,46,00,40", ['0'] = "01,05,16,36,45,41,30,10,01", ['1'] = "05,16,10|00,20", ['2'] = "05,16,36,45,44,00,40",
            ['3'] = "05,16,36,45,44,33,42,41,30,10,01|13,33", ['4'] = "30,36,02,42", ['5'] = "46,06,03,33,42,41,30,10,01",
            ['6'] = "45,36,16,05,01,10,30,41,42,33,03", ['7'] = "06,46,10", ['8'] = "13,04,05,16,36,45,44,33,13,02,01,10,30,41,42,33",
            ['9'] = "01,10,30,41,45,36,16,05,04,13,43", ['/'] = "00,46", ['-'] = "13,33", ['+'] = "13,33|24,22", ['.'] = "00,00", ['\''] = "06,04",
        };

        // Turkish letters: a plain one with a mark over it (rows 7 and 8) or under it (two rows lower, see Text).
        static readonly Dictionary<char, (char letter, string over, string under)> Marked = new Dictionary<char, (char, string, string)>
        {
            ['Ç'] = ('C', "", "22,21,10"), ['Ğ'] = ('G', "08,17,37,48", ""), ['İ'] = ('I', "18,18", ""), ['ı'] = ('I', "", ""),
            ['Ö'] = ('O', "18,18|38,38", ""), ['Ş'] = ('S', "", "22,21,10"), ['Ü'] = ('U', "18,18|38,38", ""),
        };

        static char Plain(char c) => Marked.TryGetValue(c, out var m) ? m.letter : c;
        static string Glyph(char c) => Strokes.TryGetValue(Plain(c), out var strokes) ? strokes : "";

        /// <summary>Whether every character of the text can be drawn (a space draws nothing).</summary>
        internal static bool CanWrite(string text) => text.ToUpperInvariant().All(c => c == ' ' || Strokes.ContainsKey(Plain(c)));

        // Blends the colour in where the signed distance (mm, negative inside) is below zero, over one pixel.
        void Paint(Vector2 min, Vector2 max, Color color, System.Func<Vector2, float> distance)
        {
            float pixel = (1 / scale.x + 1 / scale.y) / 2;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((min.x + sizeMm.x / 2) * scale.x) - 1), x1 = Mathf.Min(width - 1, Mathf.CeilToInt((max.x + sizeMm.x / 2) * scale.x) + 1);
            int y0 = Mathf.Max(0, Mathf.FloorToInt((min.y + sizeMm.y / 2) * scale.y) - 1), y1 = Mathf.Min(height - 1, Mathf.CeilToInt((max.y + sizeMm.y / 2) * scale.y) + 1);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if (x <= 1 && y >= height - 2) continue; // keep PlainUv (0, 1) at the plain background colour
                var p = new Vector2((x + .5f) / scale.x - sizeMm.x / 2, (y + .5f) / scale.y - sizeMm.y / 2);
                float cover = Mathf.Clamp01(.5f - distance(p) / pixel) * color.a;
                if (cover <= 0) continue;
                int i = y * width + x;
                float alpha = pixels[i].a + (1 - pixels[i].a) * cover;
                pixels[i] = Color.Lerp(pixels[i], new Color(color.r, color.g, color.b), cover);
                pixels[i].a = alpha;
            }
        }

        // ---- storage ----

        static HashSet<string> written; // null outside a full build

        public static void BeginBuild() => written = new HashSet<string>();
        public static void EndBuild() => written = null;

        internal static string TexturePath(string name) => $"{Folder}/HT_{name}.png";

        /// <summary>The stored texture, painted when it is missing (or once per full build).</summary>
        public static Texture2D Texture(string name, System.Func<PartCanvas> paint, bool repeat = false, bool normal = false)
        {
            string path = TexturePath(name);
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null && (written == null || !written.Add(name))) return existing;
            written?.Add(name);

            var canvas = paint();
            var texture = new Texture2D(canvas.width, canvas.height, TextureFormat.RGB24, false);
            texture.SetPixels(canvas.pixels);
            var png = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);
            TrainingFieldAssets.EnsureFolder(Folder);
            if (existing != null && File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(png)) return existing;
            File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normal;
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.anisoLevel = 8;
            importer.mipmapEnabled = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>2×2 twill: each tow passes over two and under two, shifted by one per row. Tiles.</summary>
        public static PartCanvas Weave(bool normals)
        {
            const int size = 256, tows = 8;
            var canvas = new PartCanvas(1, 1, size, size, Color.black);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) / size * tows, v = (y + .5f) / size * tows;
                int i = (int)u, j = (int)v;
                int phase = ((i - j) % 4 + 4) % 4;
                bool warp = phase < 2; // the tow along v lies on top here
                float across = (warp ? u - i : v - j) * 2 - 1;
                // Distance along the float of two cells, for the dip at its ends.
                float run = warp ? 1 - phase + (v - j) : phase - 2 + (u - i);
                float along = Mathf.Clamp(run, 0, 2) - 1;
                if (normals)
                {
                    float nx = across * .35f, ny = along * Mathf.Abs(along) * .25f;
                    var n = (warp ? new Vector3(nx, ny, 1) : new Vector3(ny, nx, 1)).normalized;
                    canvas.pixels[y * size + x] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f);
                }
                else
                {
                    float fibre = TileableNoise.Sample(warp ? x : y, warp ? j : i, size, 5) * .16f;
                    float shade = (warp ? .72f : 1f) * (1 - .22f * Mathf.Pow(Mathf.Abs(across), 4)) * (1 - fibre);
                    canvas.pixels[y * size + x] = new Color(shade, shade, shade);
                }
            }
            return canvas;
        }
    }
}
