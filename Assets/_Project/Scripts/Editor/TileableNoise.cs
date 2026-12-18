using UnityEngine;

namespace FlyZone.EditorTools
{
    /// <summary>
    /// Seeded, periodic value noise for builder-generated ground textures. A texture made from it
    /// repeats without visible seams because every octave wraps at the texture size.
    /// </summary>
    internal static class TileableNoise
    {
        /// <summary>
        /// One octave of value noise at (x, y) in lattice cells; wraps every <paramref name="period"/> cells.
        /// Returns a value in [0, 1].
        /// </summary>
        public static float Sample(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float tx = Smooth(x - x0);
            float ty = Smooth(y - y0);

            float a = Lattice(x0, y0, period, seed);
            float b = Lattice(x0 + 1, y0, period, seed);
            float c = Lattice(x0, y0 + 1, period, seed);
            float d = Lattice(x0 + 1, y0 + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        /// <summary>
        /// A size×size grid of fractal noise in [0, 1] (row-major), periodic in both directions.
        /// <paramref name="size"/> must be divisible by 2^(octaves-1) * <paramref name="baseCells"/>'s divisor rules:
        /// each octave uses <c>baseCells * 2^o</c> lattice cells across the texture.
        /// </summary>
        public static float[] Generate(int size, int baseCells, int octaves, int seed)
        {
            var values = new float[size * size];
            float totalWeight = 0f;
            for (int o = 0; o < octaves; o++)
            {
                totalWeight += 1f / (1 << o);
            }

            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float sum = 0f;
                    for (int o = 0; o < octaves; o++)
                    {
                        int cells = baseCells << o;
                        float scale = (float)cells / size;
                        sum += Sample(px * scale, py * scale, cells, seed + o * 101) / (1 << o);
                    }

                    values[py * size + px] = sum / totalWeight;
                }
            }

            return values;
        }

        private static float Smooth(float t)
        {
            return t * t * (3f - 2f * t);
        }

        private static float Lattice(int x, int y, int period, int seed)
        {
            x = Mod(x, period);
            y = Mod(y, period);
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        private static int Mod(int value, int period)
        {
            int m = value % period;
            return m < 0 ? m + period : m;
        }
    }
}
