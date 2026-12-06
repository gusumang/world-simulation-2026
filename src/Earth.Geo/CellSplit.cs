using System.Collections.Generic;
using System.Linq;

namespace Earth.Geo
{
    /// <summary>
    /// Moves parts of existing cells to other (possibly new) cells without touching the rest of the map. Used to cut a cell
    /// along a country border (docs/superpowers/plans/2026-11-17-korea-cell-split.md). Only changed cells get a new centre and area.
    /// </summary>
    public static class CellSplit
    {
        /// <summary>
        /// Each move takes the pixels of cell From that are set in Mask and gives them to cell To (a new id is appended to the cell list).
        /// Each point paints the pixel at that position (ocean allowed) with cell To.
        /// </summary>
        public static CellMap Split(CellMap map, IReadOnlyList<(string From, bool[] Mask, string To)> moves, IReadOnlyList<(double Lat, double Lon, string To)> points)
        {
            var cells = map.Cells.ToList();
            var number = cells.Select((c, i) => (c.Id, N: (ushort)(i + 1))).ToDictionary(t => t.Id, t => t.N);
            ushort Number(string id)
            {
                if (!number.TryGetValue(id, out var n))
                {
                    cells.Add(new Cell { Id = id });
                    n = (ushort)cells.Count;
                    number[id] = n;
                }

                return n;
            }

            var ids = (ushort[])map.Ids.Clone();
            var changed = new HashSet<ushort>();
            foreach (var (from, mask, to) in moves)
            {
                var f = number[from];
                var t = Number(to);
                changed.Add(f);
                changed.Add(t);
                for (var p = 0; p < ids.Length; p++)
                {
                    if (map.Ids[p] == f && ids[p] == f && mask[p])
                    {
                        ids[p] = t;
                    }
                }
            }

            foreach (var (lat, lon, to) in points)
            {
                var t = Number(to);
                var (x, y) = GeoMath.ToPixel(lat, lon, map.Width, map.Height);
                changed.Add(ids[y * map.Width + x]);
                ids[y * map.Width + x] = t;
                changed.Add(t);
            }

            changed.Remove(0);

            // Pixels of each changed cell, found in one scan of the map.
            var pixels = changed.ToDictionary(n => n, _ => new List<int>());
            for (var p = 0; p < ids.Length; p++)
            {
                if (pixels.TryGetValue(ids[p], out var list))
                {
                    list.Add(p);
                }
            }

            // Area and area-weighted direction of each changed cell, then the cell's own pixel nearest to that direction.
            foreach (var n in changed)
            {
                var (x, y, z, area) = (0.0, 0.0, 0.0, 0.0);
                var directions = pixels[n].Select(p =>
                {
                    var (lat, lon) = GeoMath.PixelCenter(p % map.Width, p / map.Width, map.Width, map.Height);
                    return (Lat: lat, Lon: lon, Dir: GeoMath.ToDirection(lat, lon), Area: GeoMath.PixelAreaKm2(p / map.Width, map.Width, map.Height));
                }).ToList();
                foreach (var d in directions)
                {
                    x += d.Dir.X * d.Area;
                    y += d.Dir.Y * d.Area;
                    z += d.Dir.Z * d.Area;
                    area += d.Area;
                }

                var best = directions.OrderByDescending(d => d.Dir.X * x + d.Dir.Y * y + d.Dir.Z * z).First();
                cells[n - 1] = new Cell { Id = cells[n - 1].Id, Lat = best.Lat, Lon = best.Lon, AreaKm2 = area };
            }

            return new CellMap(map.Width, map.Height, ids, cells);
        }
    }
}
