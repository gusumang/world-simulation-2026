using System;
using System.Collections.Generic;

namespace Earth.Stage
{
    /// <summary>
    /// A road between two plane points: 8-way A* on a small grid over the two ends' box plus a margin (25% of the
    /// distance, at least 4 houses), then straightened (a middle point goes when the line past it is clear) and its corners
    /// cut twice (Chaikin, ends kept). If cutting corners would cross a blocked spot, the straightened line is kept.
    /// </summary>
    public static class RoadFinder
    {
        public const double Spacing = 0.5 * VillagePlan.HouseSize;
        public const int MaxPoints = 40000;

        public static IReadOnlyList<(double X, double Y)>? Find((double X, double Y) from, (double X, double Y) to, Func<double, double, bool> passable)
        {
            var length = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
            var margin = Math.Max(0.25 * length, 4 * VillagePlan.HouseSize);
            var (x0, y0) = (Math.Min(from.X, to.X) - margin, Math.Min(from.Y, to.Y) - margin);
            var (w, h) = (Math.Abs(to.X - from.X) + 2 * margin, Math.Abs(to.Y - from.Y) + 2 * margin);
            var spacing = Spacing;
            if ((w / spacing + 1) * (h / spacing + 1) > MaxPoints)
            {
                spacing = Math.Sqrt(w * h / MaxPoints);
                while ((Math.Floor(w / spacing) + 1) * (Math.Floor(h / spacing) + 1) > MaxPoints)
                {
                    spacing *= 1.01;
                }
            }

            var nx = (int)Math.Floor(w / spacing) + 1;
            var ny = (int)Math.Floor(h / spacing) + 1;
            (double X, double Y) At(int i) => (x0 + i % nx * spacing, y0 + i / nx * spacing);
            int Nearest((double X, double Y) p) =>
                Math.Min(ny - 1, Math.Max(0, (int)Math.Round((p.Y - y0) / spacing))) * nx + Math.Min(nx - 1, Math.Max(0, (int)Math.Round((p.X - x0) / spacing)));

            var start = Nearest(from);
            var goal = Nearest(to);
            var open = new sbyte[nx * ny];
            bool Passes(int i)
            {
                if (open[i] == 0)
                {
                    var (x, y) = At(i);
                    open[i] = (sbyte)(i == start || i == goal || passable(x, y) ? 1 : -1);
                }

                return open[i] == 1;
            }

            double Heuristic(int i)
            {
                var (ax, ay) = At(i);
                var (bx, by) = At(goal);
                return Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
            }

            var cost = new Dictionary<int, double> { [start] = 0 };
            var came = new Dictionary<int, int>();
            var queue = new SortedSet<(double F, int I)> { (Heuristic(start), start) };
            var done = new HashSet<int>();
            while (queue.Count > 0)
            {
                var (_, current) = queue.Min;
                queue.Remove(queue.Min);
                if (current == goal)
                {
                    break;
                }

                if (!done.Add(current))
                {
                    continue;
                }

                var (cx, cy) = (current % nx, current / nx);
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var (gx, gy) = (cx + dx, cy + dy);
                        if ((dx == 0 && dy == 0) || gx < 0 || gy < 0 || gx >= nx || gy >= ny)
                        {
                            continue;
                        }

                        var next = gy * nx + gx;
                        if (done.Contains(next) || !Passes(next) || (dx != 0 && dy != 0 && (!Passes(cy * nx + gx) || !Passes(gy * nx + cx))))
                        {
                            continue;
                        }

                        var g = cost[current] + spacing * (dx != 0 && dy != 0 ? Math.Sqrt(2) : 1);
                        if (cost.TryGetValue(next, out var old) && old <= g)
                        {
                            continue;
                        }

                        if (cost.ContainsKey(next))
                        {
                            queue.Remove((old + Heuristic(next), next));
                        }

                        cost[next] = g;
                        came[next] = current;
                        queue.Add((g + Heuristic(next), next));
                    }
                }
            }

            if (!cost.ContainsKey(goal))
            {
                return null;
            }

            var nodes = new List<int> { goal };
            while (nodes[nodes.Count - 1] != start)
            {
                nodes.Add(came[nodes[nodes.Count - 1]]);
            }

            nodes.Reverse();
            var path = new List<(double X, double Y)> { from };
            path.AddRange(nodes.ConvertAll(At));
            path.Add(to);

            bool Clear((double X, double Y) a, (double X, double Y) b)
            {
                var k = (int)Math.Ceiling(Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)) / (spacing / 2));
                for (var j = 1; j < k; j++)
                {
                    if (!passable(a.X + (b.X - a.X) * j / k, a.Y + (b.Y - a.Y) * j / k))
                    {
                        return false;
                    }
                }

                return true;
            }

            var straight = new List<(double X, double Y)> { path[0] };
            for (var i = 0; i < path.Count - 1;)
            {
                var j = i + 1;
                while (j + 1 < path.Count && Clear(path[i], path[j + 1]))
                {
                    j++;
                }

                straight.Add(path[j]);
                i = j;
            }

            var smooth = straight;
            for (var pass = 0; pass < 2; pass++)
            {
                var cut = new List<(double X, double Y)> { smooth[0] };
                for (var i = 0; i + 1 < smooth.Count; i++)
                {
                    var (a, b) = (smooth[i], smooth[i + 1]);
                    cut.Add((0.75 * a.X + 0.25 * b.X, 0.75 * a.Y + 0.25 * b.Y));
                    cut.Add((0.25 * a.X + 0.75 * b.X, 0.25 * a.Y + 0.75 * b.Y));
                }

                cut.Add(smooth[smooth.Count - 1]);
                smooth = cut;
            }

            for (var i = 0; i + 1 < smooth.Count; i++)
            {
                if (!Clear(smooth[i], smooth[i + 1]))
                {
                    return straight;
                }
            }

            return smooth;
        }
    }
}
