using System;
using System.IO;
using System.IO.Compression;

namespace Earth.Stage
{
    /// <summary>
    /// The climate map (`biomes.gz`: gzip of width and height as int32 LE, then 8 bytes per pixel = the seven
    /// <see cref="Biome"/> shares + 0, summing to 255). Equirectangular like the cell map: row 0 = 90°N, column 0 = 180°W.
    /// </summary>
    public sealed class BiomeMap
    {
        public const int Stride = 8;

        private BiomeMap(int width, int height, byte[] pixels)
        {
            Width = width;
            Height = height;
            Pixels = pixels;
        }

        public int Width { get; }

        public int Height { get; }

        /// <summary>8 bytes per pixel, top row first.</summary>
        public byte[] Pixels { get; }

        /// <summary>Takes file contents, not a path (Unity reads them from StreamingAssets).</summary>
        public static BiomeMap Load(byte[] gz)
        {
            var raw = new MemoryStream();
            using (var zip = new GZipStream(new MemoryStream(gz), CompressionMode.Decompress))
            {
                zip.CopyTo(raw);
            }

            var bytes = raw.GetBuffer();
            var width = BitConverter.ToInt32(bytes, 0);
            var height = BitConverter.ToInt32(bytes, 4);
            var pixels = new byte[width * height * Stride];
            Buffer.BlockCopy(bytes, 8, pixels, 0, pixels.Length);
            return new BiomeMap(width, height, pixels);
        }

        /// <summary>The seven climate shares at a point (sum 1), mixed from the four nearest pixel centres; longitude wraps.</summary>
        public double[] Weights(double latDeg, double lonDeg)
        {
            var fx = (lonDeg + 180) / 360 * Width - 0.5;
            var fy = Math.Max(0, Math.Min(Height - 1, (90 - latDeg) / 180 * Height - 0.5));
            var x0 = (int)Math.Floor(fx);
            var y0 = (int)Math.Floor(fy);
            var tx = fx - x0;
            var ty = fy - y0;
            var y1 = Math.Min(y0 + 1, Height - 1);
            var weights = new double[7];
            Add(weights, x0, y0, (1 - tx) * (1 - ty));
            Add(weights, x0 + 1, y0, tx * (1 - ty));
            Add(weights, x0, y1, (1 - tx) * ty);
            Add(weights, x0 + 1, y1, tx * ty);
            return weights;
        }

        /// <summary>One climate drawn with the weights as chances; the hash is the draw (0 → the first climate with any share).</summary>
        public static Biome Pick(double[] weights, ulong hash)
        {
            var u = (hash >> 11) / (double)(1UL << 53);
            var total = 0.0;
            var last = 0;
            for (var i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0)
                {
                    continue;
                }

                total += weights[i];
                last = i;
                if (u < total)
                {
                    return (Biome)i;
                }
            }

            return (Biome)last;
        }

        private void Add(double[] weights, int x, int y, double share)
        {
            var at = (y * Width + ((x % Width) + Width) % Width) * Stride;
            for (var i = 0; i < 7; i++)
            {
                weights[i] += share * Pixels[at + i] / 255.0;
            }
        }
    }
}
