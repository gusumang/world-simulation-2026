using System;

namespace Earth.Geo
{
    /// <summary>Deterministic fractal value noise in 3D (sample it on the unit sphere scaled by frequency).</summary>
    public static class SphereNoise
    {
        /// <summary>Result is in [-1, 1].</summary>
        public static double Fbm(double x, double y, double z, int octaves, int seed)
        {
            double sum = 0, amp = 1, norm = 0, freq = 1;
            for (var o = 0; o < octaves; o++)
            {
                sum += amp * Value(x * freq, y * freq, z * freq, seed + o * 101);
                norm += amp;
                amp *= 0.5;
                freq *= 2;
            }

            return norm == 0 ? 0 : sum / norm;
        }

        private static double Value(double x, double y, double z, int seed)
        {
            var x0 = (int)Math.Floor(x);
            var y0 = (int)Math.Floor(y);
            var z0 = (int)Math.Floor(z);
            var fx = Smooth(x - x0);
            var fy = Smooth(y - y0);
            var fz = Smooth(z - z0);
            double Lerp(double a, double b, double t) => a + (b - a) * t;
            var c00 = Lerp(Lattice(x0, y0, z0, seed), Lattice(x0 + 1, y0, z0, seed), fx);
            var c10 = Lerp(Lattice(x0, y0 + 1, z0, seed), Lattice(x0 + 1, y0 + 1, z0, seed), fx);
            var c01 = Lerp(Lattice(x0, y0, z0 + 1, seed), Lattice(x0 + 1, y0, z0 + 1, seed), fx);
            var c11 = Lerp(Lattice(x0, y0 + 1, z0 + 1, seed), Lattice(x0 + 1, y0 + 1, z0 + 1, seed), fx);
            return Lerp(Lerp(c00, c10, fy), Lerp(c01, c11, fy), fz);
        }

        private static double Smooth(double t) => t * t * (3 - 2 * t);

        private static double Lattice(int x, int y, int z, int seed)
        {
            unchecked
            {
                var h = (uint)seed * 374761393u + (uint)x * 668265263u + (uint)y * 2246822519u + (uint)z * 3266489917u;
                h = (h ^ (h >> 15)) * 2246822519u;
                h = (h ^ (h >> 13)) * 3266489917u;
                h ^= h >> 16;
                return h / (double)uint.MaxValue * 2.0 - 1.0;
            }
        }
    }
}
