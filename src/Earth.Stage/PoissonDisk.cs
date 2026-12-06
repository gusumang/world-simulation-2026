using System;
using System.Collections.Generic;

namespace Earth.Stage
{
    /// <summary>
    /// Bridson's Poisson disk sampling in the ring rMin..rMax around the origin: points at least `spacing` apart, spread
    /// evenly, only where `accept` holds. Starts from `start` if given and taken, else from the first of `tries` random ring
    /// points that `accept` takes (so the disk grows from `start` and never jumps a gap wider than 2 × spacing).
    /// </summary>
    public static class PoissonDisk
    {
        public static List<(double X, double Y)> Fill(Random random, double rMin, double rMax, double spacing, Func<double, double, bool> accept, int tries = 30,
            (double X, double Y)? start = null)
        {
            var points = new List<(double X, double Y)>();
            var grid = new Dictionary<(long, long), List<int>>();
            var active = new List<int>();

            if (start != null)
            {
                TryAdd(start.Value.X, start.Value.Y);
            }

            for (var i = 0; i < tries && points.Count == 0; i++)
            {
                var angle = random.NextDouble() * 2 * Math.PI;
                var r = Math.Sqrt(rMin * rMin + random.NextDouble() * (rMax * rMax - rMin * rMin));
                TryAdd(r * Math.Cos(angle), r * Math.Sin(angle));
            }

            while (active.Count > 0)
            {
                var at = random.Next(active.Count);
                var (px, py) = points[active[at]];
                var found = false;
                for (var k = 0; k < tries && !found; k++)
                {
                    var angle = random.NextDouble() * 2 * Math.PI;
                    var r = spacing * (1 + random.NextDouble());
                    found = TryAdd(px + r * Math.Cos(angle), py + r * Math.Sin(angle));
                }

                if (!found)
                {
                    active.RemoveAt(at);
                }
            }

            return points;

            bool TryAdd(double x, double y)
            {
                var d2 = x * x + y * y;
                if (d2 < rMin * rMin || d2 > rMax * rMax || !accept(x, y))
                {
                    return false;
                }

                var (gx, gy) = ((long)Math.Floor(x / spacing), (long)Math.Floor(y / spacing));
                for (var dx = -1; dx <= 1; dx++)
                {
                    for (var dy = -1; dy <= 1; dy++)
                    {
                        if (grid.TryGetValue((gx + dx, gy + dy), out var near))
                        {
                            foreach (var j in near)
                            {
                                var (qx, qy) = points[j];
                                if ((qx - x) * (qx - x) + (qy - y) * (qy - y) < spacing * spacing)
                                {
                                    return false;
                                }
                            }
                        }
                    }
                }

                if (!grid.TryGetValue((gx, gy), out var cell))
                {
                    grid[(gx, gy)] = cell = new List<int>();
                }

                cell.Add(points.Count);
                active.Add(points.Count);
                points.Add((x, y));
                return true;
            }
        }
    }
}
