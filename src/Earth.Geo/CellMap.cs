using System;
using System.Collections.Generic;

namespace Earth.Geo
{
    /// <summary>One region cell. The id is the core region id.</summary>
    public sealed class Cell
    {
        public string Id { get; set; } = "";

        /// <summary>Centre (the seed the cell grew from).</summary>
        public double Lat { get; set; }

        public double Lon { get; set; }

        public double AreaKm2 { get; set; }
    }

    /// <summary>The cell number of every pixel of the grid. 0 = ocean, k = Cells[k - 1]. Index = y * Width + x.</summary>
    public sealed class CellMap
    {
        public CellMap(int width, int height, ushort[] ids, IReadOnlyList<Cell> cells)
        {
            Width = width;
            Height = height;
            Ids = ids;
            Cells = cells;
        }

        public int Width { get; }

        public int Height { get; }

        public ushort[] Ids { get; }

        public IReadOnlyList<Cell> Cells { get; }

        /// <summary>The cell at a point; ocean = null.</summary>
        public string? RegionAt(double lat, double lon)
        {
            var (x, y) = GeoMath.ToPixel(lat, lon, Width, Height);
            var id = Ids[y * Width + x];
            return id == 0 ? null : Cells[id - 1].Id;
        }

        /// <summary>Like <see cref="RegionAt"/>, but a point in the water takes the cell of the nearest land pixel within <paramref name="maxSnapKm"/>.</summary>
        public string? Locate(double lat, double lon, double maxSnapKm)
        {
            var here = RegionAt(lat, lon);
            if (here != null)
            {
                return here;
            }

            var (cx, cy) = GeoMath.ToPixel(lat, lon, Width, Height);
            var rows = (int)Math.Ceiling(maxSnapKm / (Math.PI * GeoMath.EarthRadiusKm / Height));
            string? best = null;
            var bestKm = maxSnapKm;
            for (var y = Math.Max(0, cy - rows); y <= Math.Min(Height - 1, cy + rows); y++)
            {
                var rowLat = GeoMath.PixelCenter(0, y, Width, Height).Lat;
                var kmPerColumn = GeoMath.DistanceKm(rowLat, 0, rowLat, 360.0 / Width);
                var columns = (int)Math.Min(Width / 2, Math.Ceiling(maxSnapKm / Math.Max(kmPerColumn, 1e-9)));
                for (var dx = -columns; dx <= columns; dx++)
                {
                    var x = ((cx + dx) % Width + Width) % Width;
                    var id = Ids[y * Width + x];
                    if (id == 0)
                    {
                        continue;
                    }

                    var km = GeoMath.DistanceKm(lat, lon, rowLat, GeoMath.PixelCenter(x, y, Width, Height).Lon);
                    if (km < bestKm)
                    {
                        bestKm = km;
                        best = Cells[id - 1].Id;
                    }
                }
            }

            return best;
        }

        /// <summary>Pairs of cells that share at least <paramref name="minSharedEdges"/> pixel edges (up/down/left/right), A before B, in ordinal order.</summary>
        public IReadOnlyList<(string A, string B)> LandBorders(int minSharedEdges = 3)
        {
            var shared = new SortedDictionary<(ushort, ushort), int>();
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    var id = Ids[y * Width + x];
                    Count(shared, id, Ids[y * Width + (x + 1) % Width]);
                    if (y + 1 < Height)
                    {
                        Count(shared, id, Ids[(y + 1) * Width + x]);
                    }
                }
            }

            var pairs = new List<(string, string)>();
            foreach (var pair in shared)
            {
                if (pair.Value >= minSharedEdges)
                {
                    pairs.Add((Cells[pair.Key.Item1 - 1].Id, Cells[pair.Key.Item2 - 1].Id));
                }
            }

            return pairs;
        }

        private static void Count(SortedDictionary<(ushort, ushort), int> shared, ushort a, ushort b)
        {
            if (a == 0 || b == 0 || a == b)
            {
                return;
            }

            var key = a < b ? (a, b) : (b, a);
            shared.TryGetValue(key, out var n);
            shared[key] = n + 1;
        }
    }
}
