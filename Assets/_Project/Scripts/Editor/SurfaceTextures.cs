using System;
using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>A square tileable surface: colour per pixel plus a height in [0, 1] that its normal map comes from.</summary>
    internal sealed class SurfaceMap
    {
        public readonly int Size;
        public readonly Color[] Albedo;
        public readonly float[] Height;

        public SurfaceMap(int size)
        {
            Size = size;
            Albedo = new Color[size * size];
            Height = new float[size * size];
        }

        public int Index(int x, int y) => Wrap(y) * Size + Wrap(x);

        private int Wrap(int v)
        {
            v %= Size;
            return v < 0 ? v + Size : v;
        }

        /// <summary>
        /// Tangent-space normals as RGB, for a surface whose full height range is <paramref name="depth"/> times
        /// the tile's side. Differences wrap, so the normal map tiles like the colour does.
        /// </summary>
        public Color[] Normals(float depth)
        {
            var normals = new Color[Size * Size];
            float slope = depth * Size * 0.5f;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = (Height[Index(x + 1, y)] - Height[Index(x - 1, y)]) * slope;
                    float dy = (Height[Index(x, y + 1)] - Height[Index(x, y - 1)]) * slope;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    normals[y * Size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            return normals;
        }

        /// <summary>
        /// Scales each channel so its mean is 0.5: URP multiplies a detail map by two, so a 0.5 mean adds
        /// texture without shifting the material's own colour, also in the far mip levels.
        /// </summary>
        public SurfaceMap AsDetail()
        {
            Vector4 sum = Vector4.zero;
            foreach (Color c in Albedo)
            {
                sum += (Vector4)c;
            }

            Vector4 mean = sum / Albedo.Length;
            for (int i = 0; i < Albedo.Length; i++)
            {
                Color c = Albedo[i];
                Albedo[i] = new Color(c.r * 0.5f / mean.x, c.g * 0.5f / mean.y, c.b * 0.5f / mean.z, 1f);
            }

            return this;
        }
    }

    /// <summary>
    /// The training field's surfaces, painted in code: no imported images. Every generator is seeded and wraps at
    /// the texture edge. Colours are light tints, because the material's base colour multiplies them.
    /// </summary>
    internal static class SurfaceTextures
    {
        /// <summary>Grass seen from above: thousands of overlapping tapered blades, darker at the root.</summary>
        public static SurfaceMap GrassBlades(int size)
        {
            var map = Filled(size, new Color(0.30f, 0.34f, 0.26f));
            int blades = size * size / 14;
            Strokes(map, seed: 11, count: blades, length: size / 26f, width: Mathf.Max(1f, size / 400f), curl: 0.9f, random =>
            {
                float shade = Range(random, 0.62f, 1.0f);
                bool dry = random.NextDouble() < 0.07;
                return dry ? new Color(shade * 1.12f, shade * 1.02f, shade * 0.80f) : new Color(shade * Range(random, 0.86f, 1.02f), shade, shade * Range(random, 0.78f, 0.95f));
            });
            return map;
        }

        /// <summary>Large soft patches of lush, plain and slightly dry grass. Colour only; laid over many metres.</summary>
        public static SurfaceMap GrassPatches(int size)
        {
            return Paint(size, (u, v) =>
            {
                float dry = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.78f, Fbm(u, v, 5, 3, 21)));
                float lush = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48f, 0.80f, Fbm(u, v, 7, 3, 22)));
                float shade = Mathf.Lerp(0.80f, 1f, Fbm(u, v, 24, 4, 23));
                Color c = Color.Lerp(new Color(0.94f, 0.94f, 0.88f), new Color(1f, 0.92f, 0.80f), dry);
                c = Color.Lerp(c, new Color(0.80f, 0.88f, 0.78f), lush * 0.6f);
                return (c * shade, 0.5f);
            });
        }

        /// <summary>Cast slab: fine grain, pores, faint stains, and a joint along the tile edge (one slab per tile).</summary>
        public static SurfaceMap Concrete(int size)
        {
            return Paint(size, (u, v) =>
            {
                float stain = Fbm(u, v, 3, 4, 31);
                float grain = Fbm(u, v, size / 8, 2, 32);
                Stones(u, v, 80, 33, out float dome, out float id);
                float pore = id > 0.84f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.95f, dome)) : 0f;
                float shade = Mathf.Lerp(0.80f, 1f, stain) * Mathf.Lerp(0.88f, 1.02f, grain) * (1f - 0.25f * pore);
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float joint = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.0012f, 0.0042f, edge));
                shade *= 1f - 0.55f * joint;
                float warm = Fbm(u, v, 5, 2, 34);
                var c = new Color(shade, shade * Mathf.Lerp(0.975f, 1f, warm), shade * Mathf.Lerp(0.93f, 1f, warm));
                return (c, 0.6f + 0.25f * grain - 0.2f * pore - 0.6f * joint);
            });
        }

        /// <summary>Loose crushed stone: one domed, individually shaded stone per cell.</summary>
        public static SurfaceMap Gravel(int size)
        {
            return Paint(size, (u, v) =>
            {
                Stones(u, v, 44, 41, out float dome, out float id);
                Stones(u, v, 88, 42, out float smallDome, out float smallId);
                // Small stones fill the gaps between the large ones.
                bool gap = dome < 0.16f;
                float h = gap ? smallDome * 0.35f : 0.35f + 0.65f * dome;
                float tone = gap ? smallId * 0.8f : id;
                float shade = Mathf.Lerp(0.55f, 1f, tone) * Mathf.Lerp(0.55f, 1f, Mathf.Sqrt(h));
                float warm = Mathf.Repeat(tone * 7.3f, 1f);
                return (Color.Lerp(new Color(0.94f, 0.97f, 1f), new Color(1f, 0.93f, 0.82f), warm) * shade, h);
            });
        }

        /// <summary>Trodden earth: soft lumps, fine grit and a few half-buried pebbles.</summary>
        public static SurfaceMap Dirt(int size)
        {
            return Paint(size, (u, v) =>
            {
                float lump = Fbm(u, v, 6, 5, 51);
                float grit = Fbm(u, v, size / 8, 2, 52);
                Stones(u, v, 46, 53, out float dome, out float id);
                float pebble = id > 0.86f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.6f, dome)) : 0f;
                float shade = Mathf.Lerp(0.66f, 1f, lump) * Mathf.Lerp(0.82f, 1.05f, grit);
                Color c = Color.Lerp(new Color(shade, shade * 0.97f, shade * 0.93f), new Color(0.95f, 0.93f, 0.88f), pebble * 0.45f);
                return (c, lump * 0.5f + grit * 0.15f + pebble * 0.3f);
            });
        }

        /// <summary>Trowelled wall render: shallow waves and grain, with very faint weathering.</summary>
        public static SurfaceMap Plaster(int size)
        {
            return Paint(size, (u, v) =>
            {
                float wave = Fbm(u, v, 9, 4, 61);
                float grain = Fbm(u, v, size / 6, 2, 62);
                float shade = Mathf.Lerp(0.88f, 1f, Fbm(u, v, 3, 3, 63)) * Mathf.Lerp(0.93f, 1.02f, grain);
                return (new Color(shade, shade, shade * 0.985f), wave * 0.6f + grain * 0.4f);
            });
        }

        /// <summary>Barrel roof tiles: 8 columns by 6 rows, each row lapping over the one below. Up-slope is +v.</summary>
        public static SurfaceMap RoofTiles(int size)
        {
            const int columns = 8;
            const int rows = 6;
            return Paint(size, (u, v) =>
            {
                float x = Mathf.Repeat(u * columns, 1f);
                float y = Mathf.Repeat(v * rows, 1f);
                float id = Hash(Mathf.FloorToInt(u * columns), Mathf.FloorToInt(v * rows), 71);
                float barrel = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(x * 2f - 1f), 2.4f)));
                float height = barrel * 0.7f + (1f - y) * 0.3f;
                float under = Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(0f, 0.10f, 1f - y));
                float shade = Mathf.Lerp(0.74f, 1f, id) * Mathf.Lerp(0.5f, 1f, barrel) * under * Mathf.Lerp(0.88f, 1f, Fbm(u, v, 40, 2, 72));
                return (new Color(shade, shade * Mathf.Lerp(0.90f, 1f, id), shade * Mathf.Lerp(0.86f, 1f, id)), height);
            });
        }

        /// <summary>Flat shingles in running bond: 6 columns by 8 rows. Up-slope is +v.</summary>
        public static SurfaceMap Shingles(int size)
        {
            const int columns = 6;
            const int rows = 8;
            return Paint(size, (u, v) =>
            {
                int row = Mathf.FloorToInt(v * rows);
                float across = u * columns + (row % 2) * 0.5f;
                float x = Mathf.Repeat(across, 1f);
                float y = Mathf.Repeat(v * rows, 1f);
                float id = Hash(Mathf.FloorToInt(across) % columns, row, 81);
                float gap = Mathf.InverseLerp(0f, 0.05f, Mathf.Min(x, 1f - x));
                float under = Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(0f, 0.12f, 1f - y));
                float shade = Mathf.Lerp(0.68f, 1f, id) * Mathf.Lerp(0.6f, 1f, gap) * under * Mathf.Lerp(0.82f, 1f, Fbm(u, v, 48, 2, 82));
                return (new Color(shade, shade, shade), gap * 0.4f + (1f - y) * 0.6f);
            });
        }

        /// <summary>Pressed steel sheet: four trapezoid ribs along v, with light grime in the valleys.</summary>
        public static SurfaceMap Corrugated(int size)
        {
            const int ribs = 4;
            return Paint(size, (u, v) =>
            {
                float x = Mathf.Abs(Mathf.Repeat(u * ribs, 1f) * 2f - 1f);
                float rib = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.62f, x));
                float grime = Noise(u, v, 24, 3, 91) * 0.6f + Fbm(u, v, 8, 3, 92) * 0.4f;
                float shade = Mathf.Lerp(0.80f, 1f, rib) * Mathf.Lerp(0.86f, 1f, grime);
                return (new Color(shade, shade * 0.995f, shade * 0.98f), rib);
            });
        }

        /// <summary>Furrowed bark running along v.</summary>
        public static SurfaceMap Bark(int size)
        {
            return Paint(size, (u, v) =>
            {
                float bend = (Noise(u, v, 4, 4, 101) - 0.5f) * 0.12f;
                float furrow = Noise(u + bend, v, 26, 5, 102) * 0.5f + Noise(u + bend, v, 60, 12, 103) * 0.3f + Fbm(u, v, 48, 2, 104) * 0.2f;
                float h = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.75f, furrow));
                float shade = Mathf.Lerp(0.55f, 1f, h);
                return (new Color(shade, shade * 0.97f, shade * 0.93f), h);
            });
        }

        /// <summary>A tree crown's skin: overlapping leaves with dark gaps between clumps.</summary>
        public static SurfaceMap Leaves(int size)
        {
            var map = Filled(size, new Color(0.34f, 0.38f, 0.32f));
            Strokes(map, seed: 111, count: size * size / 90, length: size / 18f, width: size / 64f, curl: 0.25f, random =>
            {
                float shade = Range(random, 0.55f, 1f);
                return new Color(shade * Range(random, 0.85f, 1.05f), shade, shade * Range(random, 0.75f, 0.95f));
            });
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float clump = Fbm((float)x / size, (float)y / size, 6, 2, 112);
                    map.Albedo[y * size + x] = Opaque(map.Albedo[y * size + x] * Mathf.Lerp(0.62f, 1.12f, clump));
                }
            }

            return map;
        }

        /// <summary>Rolled asphalt: fine dark binder with paler chips.</summary>
        public static SurfaceMap Asphalt(int size)
        {
            return Paint(size, (u, v) =>
            {
                Stones(u, v, 72, 121, out float dome, out float id);
                float chip = id > 0.55f ? dome : dome * 0.4f;
                float shade = Mathf.Lerp(0.62f, 1f, chip) * Mathf.Lerp(0.85f, 1f, Fbm(u, v, 4, 3, 122));
                return (new Color(shade, shade, shade), chip);
            });
        }

        // ---- see-through cards for the trees, and the grass blades' colours ----

        /// <summary>A spray of leaves on a transparent ground, kept inside the card so its edges never show.</summary>
        public static SurfaceMap LeafSpray(int size)
        {
            SurfaceMap map = Filled(size, new Color(0.60f, 0.66f, 0.52f, 0f));
            var random = new System.Random(131);
            for (int i = 0; i < 150; i++)
            {
                float around = Range(random, 0f, Mathf.PI * 2f);
                float out01 = Mathf.Sqrt((float)random.NextDouble());
                float x = size * (0.5f + Mathf.Cos(around) * out01 * 0.33f);
                float y = size * (0.5f + Mathf.Sin(around) * out01 * 0.33f);
                float shade = Range(random, 0.62f, 1f);
                var colour = new Color(shade * Range(random, 0.84f, 1.02f), shade, shade * Range(random, 0.72f, 0.90f));
                Stroke(map, x, y, around + Range(random, -0.9f, 0.9f), Range(random, -0.3f, 0.3f), size * Range(random, 0.09f, 0.14f),
                    size * 0.026f, Range(random, 0f, 0.45f), colour);
            }

            return map;
        }

        /// <summary>A pine branch on a transparent ground: the trunk end is at v = 0, the tip at v = 1.</summary>
        public static SurfaceMap PineBranch(int size)
        {
            SurfaceMap map = Filled(size, new Color(0.55f, 0.62f, 0.50f, 0f));
            var random = new System.Random(141);
            const float up = Mathf.PI * 0.5f;
            float middle = size * 0.5f;
            for (int i = 0; i < 26; i++)
            {
                float along = 0.02f + 0.86f * i / 25f;
                float side = i % 2 == 0 ? 1f : -1f;
                float reach = size * Mathf.Lerp(0.44f, 0.10f, along) * Range(random, 0.85f, 1f);
                Twig(map, random, middle, size * along, up - side * Range(random, 0.85f, 1.05f), reach);
            }

            Twig(map, random, middle, 0f, up, size * 0.96f);
            return map;
        }

        private static void Twig(SurfaceMap map, System.Random random, float x, float y, float angle, float reach)
        {
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            int needles = Mathf.CeilToInt(reach / map.Size * 130f);
            float length = map.Size * 0.055f;
            for (int n = 0; n < needles; n++)
            {
                float t = (float)n / needles;
                float lean = (n % 2 == 0 ? 1f : -1f) * Range(random, 0.45f, 0.75f);
                float shade = Range(random, 0.58f, 1f);
                Stroke(map, x + cos * reach * t, y + sin * reach * t, angle + lean, -lean * 0.4f, Mathf.Min(length, reach * (1f - t) + length * 0.4f),
                    map.Size * 0.0045f, Range(random, 0.1f, 0.45f), new Color(shade * 0.88f, shade, shade * 0.86f));
            }
        }

        /// <summary>Blade colours: v runs from the shaded root to the light tip, u picks one blade's own tint.</summary>
        public static SurfaceMap BladeRamp(int size)
        {
            return Paint(size, (u, v) =>
            {
                float id = Hash(Mathf.FloorToInt(u * 16f), 0, 151);
                float dry = Hash(Mathf.FloorToInt(u * 16f), 0, 152) > 0.86f ? 1f : 0f;
                float shade = Mathf.Lerp(0.78f, 1f, Mathf.SmoothStep(0f, 1f, v * 1.4f)) * Mathf.Lerp(0.88f, 1f, id);
                Color c = Color.Lerp(new Color(0.92f, 0.97f, 0.86f), new Color(1f, 0.92f, 0.80f), dry * v);
                return (c * shade, 0.5f);
            });
        }

        // ---- building blocks ----

        internal static SurfaceMap Paint(int size, Func<float, float, (Color Colour, float Height)> pixel)
        {
            var map = new SurfaceMap(size);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var (colour, height) = pixel((float)x / size, (float)y / size);
                    map.Albedo[y * size + x] = Opaque(colour);
                    map.Height[y * size + x] = Mathf.Clamp01(height);
                }
            }

            return map;
        }

        private static SurfaceMap Filled(int size, Color colour)
        {
            var map = new SurfaceMap(size);
            for (int i = 0; i < map.Albedo.Length; i++)
            {
                map.Albedo[i] = colour;
            }

            return map;
        }

        /// <summary>
        /// Lays tapered strokes (blades or leaves) on the map. A stroke rises from root to tip and hides whatever is
        /// lower, so the strokes overlap like real blades. Lengths and widths are in pixels.
        /// </summary>
        private static void Strokes(SurfaceMap map, int seed, int count, float length, float width, float curl, Func<System.Random, Color> colour)
        {
            var random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float x = Range(random, 0f, map.Size);
                float y = Range(random, 0f, map.Size);
                float angle = Range(random, 0f, Mathf.PI * 2f);
                float turn = Range(random, -curl, curl);
                float reach = length * Range(random, 0.55f, 1.25f);
                float root = Range(random, 0f, 0.45f);
                Stroke(map, x, y, angle, turn, reach, width, root, colour(random));
            }
        }

        private static void Stroke(SurfaceMap map, float x, float y, float angle, float turn, float reach, float width, float root, Color colour)
        {
            int steps = Mathf.CeilToInt(reach * 1.5f);
            for (int s = 0; s <= steps; s++)
            {
                float t = (float)s / steps;
                float a = angle + turn * t;
                float cos = Mathf.Cos(a);
                float sin = Mathf.Sin(a);
                float cx = x + cos * reach * t;
                float cy = y + sin * reach * t;
                float half = width * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.25f, 1f, t)) + 0.35f;
                float h = root + 0.55f * t;
                Color shaded = Opaque(colour * Mathf.Lerp(0.62f, 1f, t));
                for (float w = -half; w <= half; w += 0.7f)
                {
                    int index = map.Index(Mathf.RoundToInt(cx - sin * w), Mathf.RoundToInt(cy + cos * w));
                    // The midrib stands proud of the edges, which is what catches the light.
                    float ridge = h - 0.08f * Mathf.Abs(w) / half;
                    if (ridge >= map.Height[index])
                    {
                        map.Height[index] = ridge;
                        map.Albedo[index] = shaded;
                    }
                }
            }
        }

        /// <summary>Jittered cells: <paramref name="dome"/> is 0 at a cell's border and rises to its middle.</summary>
        private static void Stones(float u, float v, int cells, int seed, out float dome, out float id)
        {
            float x = u * cells;
            float y = v * cells;
            int cx = Mathf.FloorToInt(x);
            int cy = Mathf.FloorToInt(y);
            float first = float.MaxValue;
            float second = float.MaxValue;
            id = 0f;
            for (int j = cy - 1; j <= cy + 1; j++)
            {
                for (int i = cx - 1; i <= cx + 1; i++)
                {
                    int wi = (i + cells) % cells;
                    int wj = (j + cells) % cells;
                    float dx = i + Hash(wi, wj, seed) - x;
                    float dy = j + Hash(wi, wj, seed + 1) - y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < first)
                    {
                        second = first;
                        first = d;
                        id = Hash(wi, wj, seed + 2);
                    }
                    else if (d < second)
                    {
                        second = d;
                    }
                }
            }

            dome = Mathf.Clamp01((second - first) * 1.4f);
        }

        private static float Noise(float u, float v, int cellsU, int cellsV, int seed)
        {
            return TileableNoise.Sample(u * cellsU, v * cellsV, cellsU, cellsV, seed);
        }

        internal static float Fbm(float u, float v, int cells, int octaves, int seed)
        {
            float sum = 0f;
            float total = 0f;
            for (int o = 0; o < octaves; o++)
            {
                float weight = 1f / (1 << o);
                sum += weight * Noise(u, v, cells << o, cells << o, seed + o * 101);
                total += weight;
            }

            return sum / total;
        }

        private static float Hash(int x, int y, int seed) => TileableNoise.Sample(x, y, 1 << 20, seed);

        private static Color Opaque(Color c) => new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);

        private static float Range(System.Random random, float min, float max) => TrainingFieldDressing.Range(random, min, max);
    }
}
