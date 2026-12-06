using System;
using System.Collections.Generic;
using System.Linq;

namespace Earth.Geo
{
    public sealed class CellOptions
    {
        public int TargetCells { get; set; } = 300;

        public int LloydIterations { get; set; } = 8;

        /// <summary>Cells smaller than the mean area times this are dissolved into their neighbours.</summary>
        public double MinAreaRatio { get; set; } = 0.2;
    }

    /// <summary>
    /// Splits the land into cells of similar size (docs/superpowers/plans/2026-11-14-graphics-1a-region-cells.md, Task 3).
    /// Cells grow from seeds over land only, so a cell does not cross the sea unless it is an island without a seed.
    /// No randomness: the same mask gives the same cells.
    /// </summary>
    public static class CellGenerator
    {
        public static CellMap Generate(LandMask mask, CellOptions options)
        {
            var grid = new Grid(mask);
            var seeds = FibonacciSeeds(mask, options.TargetCells);
            for (var i = 0; i < options.LloydIterations; i++)
            {
                seeds = grid.Recentre(seeds, grid.Assign(seeds, false));
            }

            var owner = grid.Assign(seeds, true);
            var areas = grid.Areas(owner, seeds.Count);
            var minArea = areas.Average() * options.MinAreaRatio;
            if (areas.Any(a => a < minArea))
            {
                seeds = seeds.Where((s, i) => areas[i] >= minArea).ToList();
                owner = grid.Assign(seeds, true);
                areas = grid.Areas(owner, seeds.Count);
            }

            // Number the cells north to south, then west to east.
            var centres = seeds.Select(s => GeoMath.PixelCenter(s % mask.Width, s / mask.Width, mask.Width, mask.Height)).ToList();
            var order = Enumerable.Range(0, seeds.Count).OrderByDescending(i => centres[i].Lat).ThenBy(i => centres[i].Lon).ToList();
            var number = new ushort[seeds.Count];
            var cells = new List<Cell>();
            for (var n = 0; n < order.Count; n++)
            {
                number[order[n]] = (ushort)(n + 1);
                cells.Add(new Cell { Id = "r" + n.ToString("D3"), Lat = centres[order[n]].Lat, Lon = centres[order[n]].Lon, AreaKm2 = areas[order[n]] });
            }

            var ids = new ushort[owner.Length];
            for (var p = 0; p < owner.Length; p++)
            {
                ids[p] = owner[p] < 0 ? (ushort)0 : number[owner[p]];
            }

            return new CellMap(mask.Width, mask.Height, ids, cells);
        }

        /// <summary>Fibonacci lattice points that fall on land; the lattice grows until there are enough.</summary>
        private static List<int> FibonacciSeeds(LandMask mask, int target)
        {
            var goldenAngle = 180.0 * (3.0 - Math.Sqrt(5.0));
            for (var n = target * 3; ; n += 10)
            {
                var seeds = new List<int>();
                for (var i = 0; i < n; i++)
                {
                    var lat = Math.Asin(1.0 - 2.0 * (i + 0.5) / n) * 180.0 / Math.PI;
                    var lon = (i * goldenAngle) % 360.0 - 180.0;
                    var (x, y) = GeoMath.ToPixel(lat, lon, mask.Width, mask.Height);
                    var pixel = y * mask.Width + x;
                    if (mask.Land[pixel] && !seeds.Contains(pixel))
                    {
                        seeds.Add(pixel);
                    }
                }

                if (seeds.Count >= target || n > mask.Land.Length)
                {
                    return seeds;
                }
            }
        }

        internal sealed class Grid
        {
            private readonly LandMask _mask;
            private readonly int _w;
            private readonly int _h;
            private readonly double[] _horizontal;   // cost to the left/right neighbour, per row
            private readonly double[] _diagonal;     // cost between row y and row y + 1, one column over
            private readonly double _vertical;
            private readonly double[] _rowArea;
            private readonly double[] _sinLat;
            private readonly double[] _cosLat;
            private readonly double[] _sinLon;
            private readonly double[] _cosLon;

            public Grid(LandMask mask)
            {
                _mask = mask;
                _w = mask.Width;
                _h = mask.Height;
                _horizontal = new double[_h];
                _diagonal = new double[_h];
                _rowArea = new double[_h];
                _sinLat = new double[_h];
                _cosLat = new double[_h];
                _sinLon = new double[_w];
                _cosLon = new double[_w];
                var step = 360.0 / _w;
                for (var y = 0; y < _h; y++)
                {
                    var lat = GeoMath.PixelCenter(0, y, _w, _h).Lat;
                    _horizontal[y] = GeoMath.DistanceKm(lat, 0, lat, step);
                    _diagonal[y] = GeoMath.DistanceKm(lat, 0, lat - 180.0 / _h, step);
                    _rowArea[y] = GeoMath.PixelAreaKm2(y, _w, _h);
                    _sinLat[y] = Math.Sin(lat * Math.PI / 180.0);
                    _cosLat[y] = Math.Cos(lat * Math.PI / 180.0);
                }

                for (var x = 0; x < _w; x++)
                {
                    var lon = GeoMath.PixelCenter(x, 0, _w, _h).Lon * Math.PI / 180.0;
                    _sinLon[x] = Math.Sin(lon);
                    _cosLon[x] = Math.Cos(lon);
                }

                _vertical = GeoMath.DistanceKm(0, 0, 180.0 / _h, 0);
            }

            /// <summary>
            /// Seed index per pixel (-1 = ocean, or land the spread did not reach when <paramref name="attachIslands"/> is
            /// false). Shortest land path from all seeds at once; ties go to the lower seed index. <paramref name="step"/>
            /// (seed, from, to, km) replaces the km cost of one step; infinity = cannot go.
            /// </summary>
            public int[] Assign(List<int> seeds, bool attachIslands, Func<int, int, int, double, double>? step = null)
            {
                var owner = new int[_w * _h];
                var dist = new double[_w * _h];
                for (var p = 0; p < owner.Length; p++)
                {
                    owner[p] = -1;
                    dist[p] = double.PositiveInfinity;
                }

                var heap = new Heap();
                for (var s = 0; s < seeds.Count; s++)
                {
                    dist[seeds[s]] = 0;
                    owner[seeds[s]] = s;
                    heap.Push(0, s, seeds[s]);
                }

                while (heap.Count > 0)
                {
                    var (d, seed, pixel) = heap.Pop();
                    if (d > dist[pixel] || owner[pixel] != seed)
                    {
                        continue;
                    }

                    var x = pixel % _w;
                    var y = pixel / _w;
                    for (var dy = -1; dy <= 1; dy++)
                    {
                        var ny = y + dy;
                        if (ny < 0 || ny >= _h)
                        {
                            continue;
                        }

                        for (var dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dy == 0)
                            {
                                continue;
                            }

                            var next = ny * _w + (x + dx + _w) % _w;
                            if (!_mask.Land[next])
                            {
                                continue;
                            }

                            var cost = dy == 0 ? _horizontal[y] : dx == 0 ? _vertical : _diagonal[Math.Min(y, ny)];
                            if (step != null)
                            {
                                cost = step(seed, pixel, next, cost);
                                if (double.IsPositiveInfinity(cost))
                                {
                                    continue;
                                }
                            }

                            var nd = d + cost;
                            if (nd < dist[next] || (nd == dist[next] && seed < owner[next]))
                            {
                                dist[next] = nd;
                                owner[next] = seed;
                                heap.Push(nd, seed, next);
                            }
                        }
                    }
                }

                if (attachIslands)
                {
                    AttachUnreached(owner, seeds);
                }

                return owner;
            }

            /// <summary>Land the spread could not reach (islands without a seed) joins the cell of the nearest seed.</summary>
            private void AttachUnreached(int[] owner, List<int> seeds)
            {
                var sx = new double[seeds.Count];
                var sy = new double[seeds.Count];
                var sz = new double[seeds.Count];
                for (var s = 0; s < seeds.Count; s++)
                {
                    (sx[s], sy[s], sz[s]) = Direction(seeds[s]);
                }

                for (var p = 0; p < owner.Length; p++)
                {
                    if (!_mask.Land[p] || owner[p] >= 0)
                    {
                        continue;
                    }

                    var (x, y, z) = Direction(p);
                    var best = -2.0;
                    for (var s = 0; s < seeds.Count; s++)
                    {
                        var dot = x * sx[s] + y * sy[s] + z * sz[s];
                        if (dot > best)
                        {
                            best = dot;
                            owner[p] = s;
                        }
                    }
                }
            }

            /// <summary>Moves each seed to the pixel of its own cell nearest to the cell's area-weighted centre.</summary>
            public List<int> Recentre(List<int> seeds, int[] owner)
            {
                var cx = new double[seeds.Count];
                var cy = new double[seeds.Count];
                var cz = new double[seeds.Count];
                for (var p = 0; p < owner.Length; p++)
                {
                    if (owner[p] >= 0)
                    {
                        var (x, y, z) = Direction(p);
                        var area = _rowArea[p / _w];
                        cx[owner[p]] += x * area;
                        cy[owner[p]] += y * area;
                        cz[owner[p]] += z * area;
                    }
                }

                var best = new double[seeds.Count];
                var moved = new List<int>(seeds);
                for (var s = 0; s < seeds.Count; s++)
                {
                    best[s] = double.NegativeInfinity;
                }

                for (var p = 0; p < owner.Length; p++)
                {
                    var s = owner[p];
                    if (s >= 0)
                    {
                        var (x, y, z) = Direction(p);
                        var dot = x * cx[s] + y * cy[s] + z * cz[s];
                        if (dot > best[s])
                        {
                            best[s] = dot;
                            moved[s] = p;
                        }
                    }
                }

                return moved;
            }

            public double[] Areas(int[] owner, int count)
            {
                var areas = new double[count];
                for (var p = 0; p < owner.Length; p++)
                {
                    if (owner[p] >= 0)
                    {
                        areas[owner[p]] += _rowArea[p / _w];
                    }
                }

                return areas;
            }

            private (double X, double Y, double Z) Direction(int pixel)
            {
                var x = pixel % _w;
                var y = pixel / _w;
                return (_cosLat[y] * _cosLon[x], _sinLat[y], _cosLat[y] * _sinLon[x]);
            }
        }

        /// <summary>Binary min-heap ordered by distance, then seed, then pixel (so the order never depends on insertion).</summary>
        private sealed class Heap
        {
            private readonly List<(double D, int Seed, int Pixel)> _items = new List<(double, int, int)>();

            public int Count => _items.Count;

            public void Push(double d, int seed, int pixel)
            {
                _items.Add((d, seed, pixel));
                var i = _items.Count - 1;
                while (i > 0)
                {
                    var parent = (i - 1) / 2;
                    if (!Less(_items[i], _items[parent]))
                    {
                        break;
                    }

                    (_items[i], _items[parent]) = (_items[parent], _items[i]);
                    i = parent;
                }
            }

            public (double D, int Seed, int Pixel) Pop()
            {
                var top = _items[0];
                var last = _items.Count - 1;
                _items[0] = _items[last];
                _items.RemoveAt(last);
                var i = 0;
                while (true)
                {
                    var left = 2 * i + 1;
                    var right = left + 1;
                    var smallest = i;
                    if (left < _items.Count && Less(_items[left], _items[smallest]))
                    {
                        smallest = left;
                    }

                    if (right < _items.Count && Less(_items[right], _items[smallest]))
                    {
                        smallest = right;
                    }

                    if (smallest == i)
                    {
                        return top;
                    }

                    (_items[i], _items[smallest]) = (_items[smallest], _items[i]);
                    i = smallest;
                }
            }

            private static bool Less((double D, int Seed, int Pixel) a, (double D, int Seed, int Pixel) b)
            {
                if (a.D != b.D)
                {
                    return a.D < b.D;
                }

                return a.Seed != b.Seed ? a.Seed < b.Seed : a.Pixel < b.Pixel;
            }
        }
    }
}
