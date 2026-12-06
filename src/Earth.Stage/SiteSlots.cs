using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Core.Rng;

namespace Earth.Stage
{
    public enum SlotRole
    {
        Core,
        House,
        Special,
        Prop,
        Farm,
    }

    /// <summary>
    /// One building place. East/North are on the settlement centre's tangent plane; CellId is the cell it falls in. FacingDeg:
    /// the way its front looks (east 0°, north 90°): toward its street, or toward the centre.
    /// </summary>
    public sealed record Slot(int Index, SlotRole Role, GeoPoint At, double East, double North, double Radius, string CellId, double FacingDeg);

    /// <summary>A street from the centre. BearingDeg: east 0°, north 90°. ToPort: it leads to the port (and ends there).</summary>
    public sealed record Street(double BearingDeg, double Length, GeoPoint End, bool ToPort);

    /// <summary>
    /// The fixed places of a settlement site: town slots in growth order, streets, port, the small farmstead list, and the
    /// camp (a prehistoric settlement's slots: huts in rings round a clearing).
    /// </summary>
    public sealed record Site(string CellId, GeoPoint Centre, IReadOnlyList<Street> Streets, GeoPoint? Port,
        IReadOnlyList<Slot> Slots, double FullRadius, IReadOnlyList<Slot> Farmstead, IReadOnlyList<Slot> Camp);

    /// <summary>
    /// A cell's settlement site, from the seed, the cell and the land only (not owner, population or stage), so it can be made
    /// at any time and stays the same. The three core slots stand round the central plaza in the widest gaps between the
    /// streets; the others line both sides of the streets in rows, facing them, the nearest free place on any row next (front
    /// rows first), so a town grows evenly out along its streets. Showing the first N slots means a town only grows or shrinks
    /// at its edge.
    /// </summary>
    public static class SiteSlots
    {
        public const int Cycles = 16;
        public const double Reach = 14 * VillagePlan.HouseSize;
        public const double StreetHalf = 0.35 * VillagePlan.HouseSize;
        public const double PortReach = 10 * VillagePlan.HouseSize;

        private const double H = VillagePlan.HouseSize;
        private const double Step = 0.5 * H;
        private static readonly SlotRole[] Cycle = { SlotRole.House, SlotRole.House, SlotRole.Special, SlotRole.House, SlotRole.Prop, SlotRole.House };

        /// <summary>Rows of houses on each side of a street, the distance between rows, how much farther a back row counts, the gap along a row.</summary>
        private const int Rows = 3;
        private const double RowPitch = 1.5 * H;
        private const double RowCost = 4 * H;
        private const double Gap = 0.15 * H;
        private const int CampCycles = 4;

        public static double Diameter(SlotRole role) => role switch
        {
            SlotRole.Core => 3,
            SlotRole.Special => 2.5,
            SlotRole.Farm => 2.5,
            SlotRole.House => 1.2,
            _ => 0.6,
        };

        public static Site Build(long seed, string cellId, GeoPoint cellCentre, Func<GeoPoint, string?> cellAt)
        {
            var t0 = new Tangent(cellCentre);
            var (ae, an) = VillagePlan.Anchor(seed, cellId, (e, n) => cellAt(t0.ToGeo(e, n)) == cellId);
            var centre = t0.ToGeo(ae, an);
            var t = new Tangent(centre);
            bool Land(double e, double n) => cellAt(t.ToGeo(e, n)) != null;
            (double X, double Y) Polar(double bearing, double d) => (d * Math.Cos(bearing * Math.PI / 180), d * Math.Sin(bearing * Math.PI / 180));
            GeoPoint GeoAlong(double bearing, double d)
            {
                var (x, y) = Polar(bearing, d);
                return t.ToGeo(x, y);
            }

            bool LandAlong(double bearing, double d) => cellAt(GeoAlong(bearing, d)) != null;

            // Port: the nearest of 16 directions that meets the sea within PortReach; the last land point before it.
            double? portBearing = null;
            var portDistance = 0.0;
            var seaAt = int.MaxValue;
            for (var k = 0; k < 16; k++)
            {
                for (var i = 1; i <= (int)Math.Round(PortReach / Step) && i < seaAt; i++)
                {
                    if (!LandAlong(k * 22.5, i * Step))
                    {
                        seaAt = i;
                        portBearing = k * 22.5;
                        portDistance = (i - 1) * Step;
                    }
                }
            }

            var port = portBearing == null ? null : GeoAlong(portBearing.Value, portDistance);

            // Streets: 3–4 bearings at least 60° apart, the first toward the port; others prefer a land run to Reach + 1 house.
            var bearings = new List<double>();
            if (portBearing != null)
            {
                bearings.Add(portBearing.Value);
            }

            var random = new Random((int)StableHash.Fnv1a64($"{seed}:{cellId}:streets"));
            var count = 3 + random.Next(2);
            var runSteps = (int)Math.Round((Reach + H) / Step);
            while (bearings.Count < count)
            {
                double? chosen = null, apart = null;
                for (var tries = 0; tries < 20 && chosen == null; tries++)
                {
                    var a = random.NextDouble() * 360;
                    if (bearings.Any(b => Tangent.AngleGap(a, b) < 60))
                    {
                        continue;
                    }

                    apart ??= a;
                    if (Enumerable.Range(1, runSteps).All(i => LandAlong(a, i * Step)))
                    {
                        chosen = a;
                    }
                }

                if ((chosen ?? apart) == null)
                {
                    break;
                }

                bearings.Add((chosen ?? apart)!.Value);
            }

            var ends = bearings.Select((b, i) => Polar(b, i == 0 && port != null ? portDistance : Reach + H)).ToList();
            double ToStreets(double x, double y) => ends.Count == 0
                ? double.MaxValue
                : ends.Min(e => Tangent.ToSegment(x, y, 0, 0, e.X, e.Y));

            var slots = new List<Slot>();
            bool Free(List<Slot> taken, double x, double y, double r) =>
                Land(x, y) && taken.All(o => Math.Sqrt((o.East - x) * (o.East - x) + (o.North - y) * (o.North - y)) >= o.Radius + r);
            bool LandTo(double bearing, double d) => Enumerable.Range(1, (int)(d / Step)).All(i => LandAlong(bearing, i * Step));
            void Add(List<Slot> to, int k, SlotRole role, double x, double y, double r, double facing)
            {
                var geo = t.ToGeo(x, y);
                to.Add(new Slot(k, role, geo, x, y, r, cellAt(geo)!, (facing % 360 + 360) % 360));
            }

            // The plaza: the three core slots in the widest gaps between the streets (the widest split when under three), facing the centre.
            var sorted = bearings.OrderBy(b => b).ToList();
            var gaps = sorted.Count == 0
                ? new List<(double Mid, double Width)> { (90, 360) }
                : sorted.Select((b, i) =>
                {
                    var next = i + 1 < sorted.Count ? sorted[i + 1] : sorted[0] + 360;
                    return (Mid: (b + next) / 2 % 360, Width: next - b);
                }).OrderByDescending(g => g.Width).ThenBy(g => g.Mid).ToList();
            if (gaps.Count < 3)
            {
                var (mid, width) = gaps[0];
                gaps.Add(((mid - width / 4 + 360) % 360, width / 2));
                gaps.Add(((mid + width / 4) % 360, width / 2));
            }

            // How far each street runs on land; on a speck of land too small for streets the cores may take the centre.
            var runs = bearings.Select(b =>
            {
                var d = 0.0;
                while (d + Step <= Reach && LandAlong(b, d + Step))
                {
                    d += Step;
                }

                return d;
            }).ToList();
            var streetless = runs.All(r => r < 4 * H);

            var coreR = Diameter(SlotRole.Core) / 2 * H;
            for (var k = 0; k < 3; k++)
            {
                var (bearing, width) = gaps[k];
                var from = streetless ? 0 : Math.Max(2 * H, (StreetHalf + coreR + 0.2 * H) / Math.Sin(Math.Min(width, 180) / 2 * Math.PI / 180));
                for (var d = from; d <= Reach; d += Step)
                {
                    var (x, y) = Polar(bearing, d);
                    if (LandTo(bearing, d) && (streetless || ToStreets(x, y) >= StreetHalf + coreR) && Free(slots, x, y, coreR))
                    {
                        Add(slots, k, SlotRole.Core, x, y, coreR, bearing + 180);
                        break;
                    }
                }
            }

            // Frontage: rows along both sides of each street, as far as the street runs on land.
            var lanes = Enumerable.Range(0, bearings.Count)
                .SelectMany(street => Enumerable.Range(0, Rows).SelectMany(row => new[] { (Street: street, Side: 1, Row: row), (Street: street, Side: -1, Row: row) }))
                .ToList();
            var cursor = lanes.Select(_ => H).ToArray();
            var open = lanes.Select(_ => true).ToArray();
            for (var k = 3; k < 3 + 6 * Cycles; k++)
            {
                var role = Cycle[(k - 3) % 6];
                var r = Diameter(role) / 2 * H;
                var placed = false;
                while (!placed)
                {
                    var best = -1;
                    for (var i = 0; i < lanes.Count; i++)
                    {
                        if (open[i] && (best < 0 || cursor[i] + lanes[i].Row * RowCost < cursor[best] + lanes[best].Row * RowCost))
                        {
                            best = i;
                        }
                    }

                    if (best < 0)
                    {
                        break;
                    }

                    var (street, side, row) = lanes[best];
                    var along = cursor[best] + r;
                    if (along + r > runs[street])
                    {
                        open[best] = false;
                        continue;
                    }

                    var off = side * (StreetHalf + Gap + r + row * RowPitch);
                    var b = bearings[street] * Math.PI / 180;
                    var (x, y) = (along * Math.Cos(b) - off * Math.Sin(b), along * Math.Sin(b) + off * Math.Cos(b));
                    if (ToStreets(x, y) >= StreetHalf + r && Free(slots, x, y, r))
                    {
                        Add(slots, k, role, x, y, r, bearings[street] - side * 90);
                        cursor[best] = along + r + Gap;
                        placed = true;
                    }
                    else
                    {
                        cursor[best] += Step;
                    }
                }

                if (!placed)
                {
                    break;
                }
            }

            // Camp: the core slots at the clearing's centre and edge, then huts in rings round it, each facing the centre.
            var camp = new List<Slot>();
            var ringTurn = new Random((int)StableHash.Fnv1a64($"{seed}:{cellId}:camp")).NextDouble() * 360;
            var ringPoints = new List<(double X, double Y)> { (0, 0) };
            for (var ring = 1; ring <= 5; ring++)
            {
                var radius = 1.5 * H + ring * 1.7 * H;
                var around = (int)Math.Floor(2 * Math.PI * radius / (1.8 * H));
                ringPoints.AddRange(Enumerable.Range(0, around).Select(i => Polar(ringTurn + ring * 17 + i * 360.0 / around, radius)));
            }

            for (var k = 0; k < 3 + 6 * CampCycles; k++)
            {
                var role = k < 3 ? SlotRole.Core : Cycle[(k - 3) % 6];
                var r = Diameter(role) / 2 * H;
                var at = ringPoints.FindIndex(p =>
                {
                    var d = Math.Sqrt(p.X * p.X + p.Y * p.Y);
                    var bearing = Math.Atan2(p.Y, p.X) * 180 / Math.PI;
                    return LandTo(bearing, d) && Free(camp, p.X, p.Y, r);
                });
                if (at < 0)
                {
                    continue;
                }

                var (cx, cy) = ringPoints[at];
                ringPoints.RemoveAt(at);
                Add(camp, k, role, cx, cy, r, Math.Atan2(-cy, -cx) * 180 / Math.PI);
            }

            var full = slots.Concat(camp).Select(s => Math.Sqrt(s.East * s.East + s.North * s.North)).DefaultIfEmpty(0).Max() + H;
            var streets = bearings.Select((b, i) =>
            {
                if (i == 0 && port != null)
                {
                    return new Street(b, portDistance, port, true);
                }

                var length = 0.0;
                for (var d = Step; ; d += Step)
                {
                    var at = Math.Min(d, full);
                    if (!LandAlong(b, at))
                    {
                        break;
                    }

                    length = at;
                    if (at >= full)
                    {
                        break;
                    }
                }

                return new Street(b, length, GeoAlong(b, length), false);
            }).ToList();

            var farmPoints = PoissonDisk.Fill(new Random((int)StableHash.Fnv1a64($"{seed}:{cellId}:farm")), 0, 4 * H, H, Land, start: (0, 0))
                .OrderBy(p => p.X * p.X + p.Y * p.Y).ThenBy(p => p.X).ThenBy(p => p.Y).ToList();
            var farmstead = Take(farmPoints, 6, k => k % 2 == 0 ? SlotRole.Farm : SlotRole.House, (x, y, r) => true, t, cellAt);

            return new Site(cellId, centre, streets, port, slots, full, farmstead, camp);
        }

        /// <summary>Slot k takes the first remaining point clear of the slots before it (and `fits`); a slot no point fits is left out.</summary>
        private static List<Slot> Take(List<(double X, double Y)> points, int count, Func<int, SlotRole> role, Func<double, double, double, bool> fits,
            Tangent t, Func<GeoPoint, string?> cellAt)
        {
            var slots = new List<Slot>();
            for (var k = 0; k < count; k++)
            {
                var kind = role(k);
                var r = Diameter(kind) / 2 * H;
                var at = points.FindIndex(p => fits(p.X, p.Y, r)
                                               && slots.All(s => Math.Sqrt((s.East - p.X) * (s.East - p.X) + (s.North - p.Y) * (s.North - p.Y)) >= s.Radius + r));
                if (at < 0)
                {
                    continue;
                }

                var (x, y) = points[at];
                points.RemoveAt(at);
                var geo = t.ToGeo(x, y);
                slots.Add(new Slot(k, kind, geo, x, y, r, cellAt(geo)!, (Math.Atan2(-y, -x) * 180 / Math.PI + 360) % 360));
            }

            return slots;
        }
    }
}
