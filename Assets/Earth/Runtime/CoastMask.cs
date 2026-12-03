using System.Collections.Generic;
using UnityEngine;

namespace Earth.Unity
{
    /// <summary>
    /// Soft land masks for the globe's coast. Land = any cell, ocean = 0. R = lightly blurred (the coastline is its 0.5
    /// contour: smooth, rounded, tiny islands and thin straits vanish). G = widely blurred (the shallow-water band).
    /// Islands listed in keep-islands.csv are not rounded away. Only the picture changes; cell ownership and picking still use the cell id map.
    /// </summary>
    public static class CoastMask
    {
        /// <summary>Box blur half widths in texels (3 passes ~ Gaussian). 4096 px = 360 degrees.</summary>
        public const int CoastRadius = 5;
        public const int ShallowRadius = 22;

        /// <summary>
        /// width x height x 2 bytes (R, G), row 0 = north. Each pixel of <paramref name="keepPixels"/> names an island (the
        /// land connected to it, 8 neighbours) that stays sharp: its pixels are fully land in R instead of being rounded away.
        /// </summary>
        public static byte[] Build(ushort[] ids, int width, int height, IReadOnlyList<int> keepPixels, int coastRadius = CoastRadius, int shallowRadius = ShallowRadius)
        {
            var coast = Blur(ids, width, height, coastRadius);
            var shallow = Blur(ids, width, height, shallowRadius);
            KeepIslands(ids, width, height, keepPixels, coast);
            var bytes = new byte[width * height * 2];
            for (var i = 0; i < ids.Length; i++)
            {
                bytes[i * 2] = ToByte(coast[i]);
                bytes[i * 2 + 1] = ToByte(shallow[i]);
            }

            return bytes;
        }

        private static void KeepIslands(ushort[] ids, int width, int height, IReadOnlyList<int> keepPixels, float[] coast)
        {
            var seen = new HashSet<int>();
            var queue = new Queue<int>();
            foreach (var start in keepPixels)
            {
                if (ids[start] != 0 && seen.Add(start))
                {
                    queue.Enqueue(start);
                }
            }

            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                coast[p] = 1f;
                var x = p % width;
                var y = p / width;
                for (var dy = -1; dy <= 1; dy++)
                {
                    var ny = y + dy;
                    if (ny < 0 || ny >= height)
                    {
                        continue;
                    }

                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var next = ny * width + (x + dx + width) % width;
                        if (ids[next] != 0 && seen.Add(next))
                        {
                            queue.Enqueue(next);
                        }
                    }
                }
            }
        }

        private static byte ToByte(float v)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
        }

        private static float[] Blur(ushort[] ids, int width, int height, int radius)
        {
            var a = new float[ids.Length];
            for (var i = 0; i < ids.Length; i++)
            {
                a[i] = ids[i] == 0 ? 0f : 1f;
            }

            var b = new float[ids.Length];
            for (var pass = 0; pass < 3; pass++)
            {
                BlurX(a, b, width, height, radius);
                BlurY(b, a, width, height, radius);
            }

            return a;
        }

        private static int Wrap(int x, int width)
        {
            return ((x % width) + width) % width;
        }

        /// <summary>Running-sum box blur along x, wrapping across longitude +-180.</summary>
        private static void BlurX(float[] src, float[] dst, int width, int height, int radius)
        {
            var inv = 1f / (2 * radius + 1);
            for (var y = 0; y < height; y++)
            {
                var row = y * width;
                var sum = 0f;
                for (var k = -radius; k <= radius; k++)
                {
                    sum += src[row + Wrap(k, width)];
                }

                for (var x = 0; x < width; x++)
                {
                    dst[row + x] = sum * inv;
                    sum += src[row + Wrap(x + radius + 1, width)] - src[row + Wrap(x - radius, width)];
                }
            }
        }

        /// <summary>Running-sum box blur along y, clamped at the poles.</summary>
        private static void BlurY(float[] src, float[] dst, int width, int height, int radius)
        {
            var inv = 1f / (2 * radius + 1);
            for (var x = 0; x < width; x++)
            {
                var sum = 0f;
                for (var k = -radius; k <= radius; k++)
                {
                    sum += src[Mathf.Clamp(k, 0, height - 1) * width + x];
                }

                for (var y = 0; y < height; y++)
                {
                    dst[y * width + x] = sum * inv;
                    sum += src[Mathf.Min(y + radius + 1, height - 1) * width + x] - src[Mathf.Max(y - radius, 0) * width + x];
                }
            }
        }
    }
}
