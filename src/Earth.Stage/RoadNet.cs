using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Render;
using Earth.Geo;

namespace Earth.Stage
{
    /// <summary>
    /// The road net of the stage civ: a border gate per foreign neighbour, the streets of cities and towns that lead on (to a
    /// port, main road or lane), main roads as a
    /// tree grown from the capital (each town and gate, nearest the capital first, joins the nearest joined node in the
    /// capital's direction; a node without a land path to any starts a tree of its own, so islands become their own trees),
    /// and a lane from each hamlet to its nearest node in the capital's direction. Main roads and lanes start at street ends,
    /// so a growing town keeps its roads, and keep outside every town circle.
    /// </summary>
    public static class RoadNet
    {
        private const double H = VillagePlan.HouseSize;

        /// <summary>How far off the line to the capital a main road or lane may head and still count as going toward it.</summary>
        public const double TowardCapitalDeg = 50;

        public static double HalfWidth(RoadKind kind) => kind switch
        {
            RoadKind.Main => 0.25 * H,
            RoadKind.Street => 0.2 * H,
            _ => 0.15 * H,
        };

        public static IReadOnlyList<Gate> Gates(string civId, IReadOnlyList<RegionSummary> regions, ICollection<string> stageCells,
            IReadOnlyList<(string A, string B)> borders, Func<string, GeoPoint> cellCentre, Func<GeoPoint, string?> cellAt)
        {
            var byId = regions.ToDictionary(r => r.Id, StringComparer.Ordinal);
            string? Owner(string id) => byId.TryGetValue(id, out var r) ? r.OwnerCivId : null;
            var touching = new List<(string Ours, string Theirs, string Civ)>();
            foreach (var (a, b) in borders)
            {
                foreach (var (ours, theirs) in new[] { (a, b), (b, a) })
                {
                    var foreign = Owner(theirs);
                    if (Owner(ours) == civId && stageCells.Contains(ours) && foreign != null && foreign != civId)
                    {
                        touching.Add((ours, theirs, foreign));
                    }
                }
            }

            var gates = new List<Gate>();
            foreach (var civ in touching.Select(t => t.Civ).Distinct())
            {
                var x = touching.Where(t => t.Civ == civ).Select(t => t.Ours).Distinct()
                    .OrderByDescending(id => byId[id].Population).ThenBy(id => id, StringComparer.Ordinal).First();
                var y = touching.Where(t => t.Civ == civ && t.Ours == x).Select(t => t.Theirs).OrderBy(id => id, StringComparer.Ordinal).First();
                var plane = new Tangent(cellCentre(x));
                if (cellAt(plane.Origin) != x)
                {
                    continue;
                }

                var (ye, yn) = plane.ToPlane(cellCentre(y));
                var (lo, hi) = (0.0, 1.0);
                for (var i = 0; i < 20; i++)
                {
                    var mid = (lo + hi) / 2;
                    if (cellAt(plane.ToGeo(mid * ye, mid * yn)) == x)
                    {
                        lo = mid;
                    }
                    else
                    {
                        hi = mid;
                    }
                }

                var length = Math.Sqrt(ye * ye + yn * yn);
                var at = Math.Max(0, hi * length - 0.5 * H) / length;
                gates.Add(new Gate($"gate:{x}>{y}", x, civ, plane.ToGeo(at * ye, at * yn), null));
            }

            return gates.OrderBy(g => g.Id, StringComparer.Ordinal).ToList();
        }

        public static IReadOnlyList<Road> Build(IReadOnlyList<(Site Site, Tier Tier)> settlements, IReadOnlyList<Gate> gates,
            Func<GeoPoint, bool> ownLand, Func<string, double> reach)
        {
            var towns = settlements.Where(s => s.Tier != Tier.Hamlet).Select(s => s.Site).OrderBy(s => s.CellId, StringComparer.Ordinal).ToList();
            var streets = new List<Road>();
            foreach (var site in towns)
            {
                for (var n = 0; n < site.Streets.Count; n++)
                {
                    var street = site.Streets[n];
                    var length = OwnRun(site, street, ownLand);
                    if (length > 0)
                    {
                        streets.Add(new Road($"street:{site.CellId}:{n}", RoadKind.Street, site.CellId, street.ToPort ? $"port:{site.CellId}" : site.CellId,
                            new[] { site.Centre, length < street.Length ? Along(site, street, length) : street.End }));
                    }
                }
            }

            var roads = new List<Road>();

            // Nodes: towns with a street reaching their full circle on own land, and gates. End(toward) = where a road leaves it.
            var nodes = new List<(string Id, GeoPoint At, Func<GeoPoint, GeoPoint> End)>();
            foreach (var site in towns)
            {
                var usable = site.Streets.Where(s => !s.ToPort && s.Length >= site.FullRadius - 1e-9 && OwnRun(site, s, ownLand) >= s.Length).ToList();
                if (usable.Count > 0)
                {
                    var plane = new Tangent(site.Centre);
                    nodes.Add((site.CellId, site.Centre, toward =>
                    {
                        var (e, n) = plane.ToPlane(toward);
                        var bearing = Math.Atan2(n, e) * 180 / Math.PI;
                        return usable.OrderBy(s => Tangent.AngleGap(s.BearingDeg, bearing)).First().End;
                    }));
                }
            }

            nodes.AddRange(gates.Select(g => (g.Id, g.At, (Func<GeoPoint, GeoPoint>)(_ => g.At))));

            // Roads keep out of town circles, except a circle that holds one of the road's own ends (a gate inside a town).
            bool Outside(Site s, GeoPoint p) => Tangent.Distance(p, s.Centre) >= s.FullRadius - 0.25 * H;
            Func<GeoPoint, bool> Passable(GeoPoint from, GeoPoint to)
            {
                var open = towns.Where(s => Outside(s, from) && Outside(s, to)).ToList();
                return p => ownLand(p) && open.All(s => Outside(s, p));
            }

            // The capital (or, without one on stage, the first town given) roots the tree; failed nodes root trees of their own.
            var order = settlements.Where(s => s.Tier != Tier.Hamlet).Select(s => s.Site.CellId)
                .Select(id => nodes.FindIndex(n => n.Id == id)).Where(i => i >= 0).Select(i => nodes[i]).ToList();
            var capital = order.Count > 0 ? order[0].At : nodes.Count > 0 ? nodes[0].At : default;
            var waiting = order.Concat(nodes.Where(n => order.All(o => o.Id != n.Id))).ToList();
            while (waiting.Count > 0)
            {
                var root = waiting[0];
                var joined = new List<(string Id, GeoPoint At, Func<GeoPoint, GeoPoint> End)> { root };
                var failed = new List<(string Id, GeoPoint At, Func<GeoPoint, GeoPoint> End)>();
                foreach (var node in waiting.Skip(1).OrderBy(n => Tangent.Distance(n.At, root.At)).ThenBy(n => n.Id, StringComparer.Ordinal))
                {
                    var linked = false;
                    foreach (var other in TowardFirst(joined, node.At, root.At))
                    {
                        var (from, to) = (node.End(other.At), other.End(node.At));
                        var points = Path(from, to, Passable(from, to));
                        if (points != null)
                        {
                            var (a, b) = Ordered(node, other);
                            roads.Add(new Road($"{a.Id}~{b.Id}", RoadKind.Main, a.Id, b.Id, a.Id == node.Id ? points : points.AsEnumerable().Reverse().ToList()));
                            joined.Add(node);
                            linked = true;
                            break;
                        }
                    }

                    if (!linked)
                    {
                        failed.Add(node);
                    }
                }

                waiting = failed;
            }

            // Without a town or gate to join (no capital either) hamlets get no lane.
            foreach (var hamlet in settlements.Where(s => s.Tier == Tier.Hamlet && nodes.Count > 0).Select(s => s.Site).OrderBy(s => s.CellId, StringComparer.Ordinal))
            {
                var limit = reach(hamlet.CellId);
                foreach (var node in TowardFirst(nodes, hamlet.Centre, capital).Where(n => Tangent.Distance(n.At, hamlet.Centre) <= limit).Take(3))
                {
                    var end = node.End(hamlet.Centre);
                    var start = FarmsteadEdge(hamlet, end);
                    var points = Path(start, end, Passable(start, end));
                    if (points == null || Length(points) > limit)
                    {
                        continue;
                    }

                    var first = string.CompareOrdinal(hamlet.CellId, node.Id) < 0;
                    roads.Add(new Road(first ? $"{hamlet.CellId}~{node.Id}" : $"{node.Id}~{hamlet.CellId}", RoadKind.Lane,
                        first ? hamlet.CellId : node.Id, first ? node.Id : hamlet.CellId, first ? points : points.AsEnumerable().Reverse().ToList()));
                    break;
                }
            }

            // Only streets that lead somewhere are kept: to the port, or on to a main road or lane (no spokes ending in the fields).
            var ends = new HashSet<GeoPoint>(roads.SelectMany(r => new[] { r.Points[0], r.Points[r.Points.Count - 1] }));
            return streets.Where(s => s.To.StartsWith("port:", StringComparison.Ordinal) || ends.Contains(s.Points[s.Points.Count - 1]))
                .Concat(roads).ToList();
        }

        /// <summary>
        /// Nodes to try joining from a point: those in the capital's direction first (within TowardCapitalDeg, or the capital
        /// itself), then the rest, each group nearest first.
        /// </summary>
        private static IEnumerable<(string Id, GeoPoint At, Func<GeoPoint, GeoPoint> End)> TowardFirst(
            IEnumerable<(string Id, GeoPoint At, Func<GeoPoint, GeoPoint> End)> nodes, GeoPoint from, GeoPoint capital)
        {
            var plane = new Tangent(from);
            double Bearing(GeoPoint p)
            {
                var (e, n) = plane.ToPlane(p);
                return Math.Atan2(n, e) * 180 / Math.PI;
            }

            var home = Bearing(capital);
            bool Toward(GeoPoint p) => Tangent.Distance(p, capital) < 1e-12 || Tangent.Distance(from, capital) < 1e-12
                || Tangent.AngleGap(Bearing(p), home) <= TowardCapitalDeg;
            return nodes.OrderBy(n => Toward(n.At) ? 0 : 1).ThenBy(n => Tangent.Distance(n.At, from)).ThenBy(n => n.Id, StringComparer.Ordinal);
        }

        public static bool OnRoad(IReadOnlyList<Road> roads, GeoPoint p, double radius)
        {
            var plane = new Tangent(p);
            foreach (var road in roads)
            {
                var limit = HalfWidth(road.Kind) + radius;
                var prev = plane.ToPlane(road.Points[0]);
                for (var i = 1; i < road.Points.Count; i++)
                {
                    var next = plane.ToPlane(road.Points[i]);
                    if (Tangent.ToSegment(0, 0, prev.East, prev.North, next.East, next.North) < limit)
                    {
                        return true;
                    }

                    prev = next;
                }
            }

            return false;
        }

        /// <summary>A road from a to b on the tangent plane at their midpoint, ends exact; null if there is no way.</summary>
        private static List<GeoPoint>? Path(GeoPoint a, GeoPoint b, Func<GeoPoint, bool> passable)
        {
            var (ax, ay, az) = GeoMath.ToDirection(a.Lat, a.Lon);
            var (bx, by, bz) = GeoMath.ToDirection(b.Lat, b.Lon);
            var (lat, lon) = GeoMath.FromDirection(ax + bx, ay + by, az + bz);
            var plane = new Tangent(new GeoPoint(lat, lon));
            var found = RoadFinder.Find(plane.ToPlane(a), plane.ToPlane(b), (x, y) => passable(plane.ToGeo(x, y)));
            if (found == null)
            {
                return null;
            }

            var points = found.Select(q => plane.ToGeo(q.X, q.Y)).ToList();
            points[0] = a;
            points[points.Count - 1] = b;
            return points;
        }

        private static ((string Id, GeoPoint At, Func<GeoPoint, GeoPoint> End) A, (string Id, GeoPoint At, Func<GeoPoint, GeoPoint> End) B) Ordered(
            (string Id, GeoPoint At, Func<GeoPoint, GeoPoint> End) a, (string Id, GeoPoint At, Func<GeoPoint, GeoPoint> End) b) =>
            string.CompareOrdinal(a.Id, b.Id) < 0 ? (a, b) : (b, a);

        /// <summary>Where a lane leaves a hamlet toward a point: just outside its farmstead, so the lane runs over none of it.</summary>
        private static GeoPoint FarmsteadEdge(Site hamlet, GeoPoint toward)
        {
            var plane = new Tangent(hamlet.Centre);
            var edge = hamlet.Farmstead.Select(s => Math.Sqrt(s.East * s.East + s.North * s.North) + s.Radius).DefaultIfEmpty(0).Max() + HalfWidth(RoadKind.Lane) + 0.1 * H;
            var (e, n) = plane.ToPlane(toward);
            var d = Math.Sqrt(e * e + n * n);
            return d <= edge ? toward : plane.ToGeo(e / d * edge, n / d * edge);
        }

        /// <summary>How far a street runs from the centre on own land (half-house steps, up to its length).</summary>
        private static double OwnRun(Site site, Street street, Func<GeoPoint, bool> ownLand)
        {
            var run = 0.0;
            for (var d = 0.5 * H; ; d += 0.5 * H)
            {
                var at = Math.Min(d, street.Length);
                if (!ownLand(Along(site, street, at)))
                {
                    return run;
                }

                run = at;
                if (at >= street.Length)
                {
                    return run;
                }
            }
        }

        private static GeoPoint Along(Site site, Street street, double d) =>
            new Tangent(site.Centre).ToGeo(d * Math.Cos(street.BearingDeg * Math.PI / 180), d * Math.Sin(street.BearingDeg * Math.PI / 180));

        private static double Length(IReadOnlyList<GeoPoint> points)
        {
            var sum = 0.0;
            for (var i = 1; i < points.Count; i++)
            {
                sum += Tangent.Distance(points[i - 1], points[i]);
            }

            return sum;
        }
    }
}
