using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Earth.Geo
{
    /// <summary>
    /// Turns the rail's temporary region names into cell ids (data/history/graphics/rail-regions.csv:
    /// region,kind,latMin,latMax,lonMin,lonMax,note; a region may have several rows, their boxes are joined; lonMin &gt; lonMax
    /// crosses the date line). kind land = cells whose centre is in a box, or the cell at the first box's centre if none;
    /// sea = cells with a coast pixel on the water inside a box; world = no cells (the whole world). A land or sea region that
    /// gets no cell is left out of the result.
    /// </summary>
    public static class RailRegions
    {
        public static SortedDictionary<string, List<string>> Cells(string regionsCsv, CellMap map, double maxSnapKm = 300)
        {
            var boxes = new SortedDictionary<string, (string Kind, List<double[]> Boxes)>(StringComparer.Ordinal);
            foreach (var raw in regionsCsv.Split('\n').Skip(1))
            {
                var f = raw.TrimEnd('\r').Split(',');
                if (f.Length < 6 || f[0].Length == 0)
                {
                    continue;
                }

                if (!boxes.TryGetValue(f[0], out var entry))
                {
                    entry = (f[1], new List<double[]>());
                    boxes[f[0]] = entry;
                }

                if (f[2].Length > 0)
                {
                    entry.Boxes.Add(f.Skip(2).Take(4).Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray());
                }
            }

            var result = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var pair in boxes)
            {
                var found = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var b in pair.Value.Boxes)
                {
                    if (pair.Value.Kind == "sea")
                    {
                        Coast(map, b, found);
                    }
                    else
                    {
                        found.UnionWith(map.Cells.Where(c => Inside(b, c.Lat, c.Lon)).Select(c => c.Id));
                    }
                }

                if (pair.Value.Kind == "land" && found.Count == 0 && pair.Value.Boxes.Count > 0)
                {
                    var b = pair.Value.Boxes[0];
                    var centreLon = b[2] <= b[3] ? (b[2] + b[3]) / 2 : (b[2] + b[3] + 360) / 2 - 180;
                    var cell = map.Locate((b[0] + b[1]) / 2, centreLon, maxSnapKm);
                    if (cell != null)
                    {
                        found.Add(cell);
                    }
                }

                if (found.Count > 0 || pair.Value.Kind == "world")
                {
                    result[pair.Key] = found.ToList();
                }
            }

            return result;
        }

        /// <summary>
        /// The cells of each ownership entry (same order as <paramref name="entries"/>). Where entries of different regions
        /// would own one cell in overlapping years, the region with the fewest cells (then ordinal order) keeps it.
        /// </summary>
        public static List<List<string>> Ownership(SortedDictionary<string, List<string>> cells, IReadOnlyList<(string Region, double From, double? To)> entries)
        {
            var result = entries.Select(_ => new List<string>()).ToList();
            var placed = new Dictionary<string, List<(double From, double To)>>(StringComparer.Ordinal);
            var order = Enumerable.Range(0, entries.Count).Where(i => cells.ContainsKey(entries[i].Region))
                .OrderBy(i => cells[entries[i].Region].Count).ThenBy(i => entries[i].Region, StringComparer.Ordinal);
            foreach (var i in order)
            {
                var (from, to) = (entries[i].From, entries[i].To ?? double.PositiveInfinity);
                foreach (var cell in cells[entries[i].Region])
                {
                    if (!placed.TryGetValue(cell, out var spans))
                    {
                        spans = new List<(double, double)>();
                        placed[cell] = spans;
                    }

                    if (spans.All(s => to <= s.From || from >= s.To))
                    {
                        spans.Add((from, to));
                        result[i].Add(cell);
                    }
                }
            }

            return result;
        }

        private static bool Inside(double[] b, double lat, double lon)
        {
            var inLon = b[2] <= b[3] ? lon >= b[2] && lon <= b[3] : lon >= b[2] || lon <= b[3];
            return lat >= b[0] && lat <= b[1] && inLon;
        }

        private static void Coast(CellMap map, double[] b, SortedSet<string> found)
        {
            var (x0, y0) = GeoMath.ToPixel(b[1], b[2], map.Width, map.Height);
            var (x1, y1) = GeoMath.ToPixel(b[0], b[3], map.Width, map.Height);
            if (x1 < x0)
            {
                x1 += map.Width;
            }

            ushort At(int x, int y) => map.Ids[y * map.Width + (x % map.Width)];
            for (var y = y0; y <= y1; y++)
            {
                for (var x = x0; x <= x1; x++)
                {
                    var id = At(x, y);
                    if (id == 0)
                    {
                        continue;
                    }

                    if ((x > x0 && At(x - 1, y) == 0) || (x < x1 && At(x + 1, y) == 0) || (y > y0 && At(x, y - 1) == 0) || (y < y1 && At(x, y + 1) == 0))
                    {
                        found.Add(map.Cells[id - 1].Id);
                    }
                }
            }
        }
    }
}
