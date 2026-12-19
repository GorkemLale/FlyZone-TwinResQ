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
        public static float Sample(float x, float y, int period, int seed) => Sample(x, y, period, period, seed);

        /// <summary>As above with its own period along each axis, for stretched patterns such as bark.</summary>
        public static float Sample(float x, float y, int periodX, int periodY, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float tx = Smooth(x - x0);
            float ty = Smooth(y - y0);

            float a = Lattice(x0, y0, periodX, periodY, seed);
            float b = Lattice(x0 + 1, y0, periodX, periodY, seed);
            float c = Lattice(x0, y0 + 1, periodX, periodY, seed);
            float d = Lattice(x0 + 1, y0 + 1, periodX, periodY, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        private static float Smooth(float t)
        {
            return t * t * (3f - 2f * t);
        }

        private static float Lattice(int x, int y, int periodX, int periodY, int seed)
        {
            x = Mod(x, periodX);
            y = Mod(y, periodY);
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
