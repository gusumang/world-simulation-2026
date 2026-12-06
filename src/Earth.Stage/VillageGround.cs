using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.World;
using Earth.Core.Rng;

namespace Earth.Stage
{
    public enum GroundKind
    {
        Yard,
        Wheat,
        Paddy,
    }

    /// <summary>The ground of a settlement (see <see cref="VillageGround.Plan"/>).</summary>
    public static class VillageGround
    {
        private static readonly string[] RiceGroups = { "east_asia", "south_asia", "joseon" };
        private const int Tries = 12;

        /// <summary>
        /// The ground of one settlement: a dirt yard of yardRadius at its centre and, from the Middle Ages on, 2–4 fields
        /// around each farm. Each field draws from its own seed (farm id and field number), so a house added elsewhere moves
        /// no other field. Fields stay in the farm's cell, off the buildings and off the roads.
        /// </summary>
        public static IReadOnlyList<GeoPatch> Plan(IReadOnlyList<StageBuilding> buildings, GeoPoint centre, double yardRadius, CivStage stage, string group,
            long seed, Func<GeoPoint, string?> cellAt, Func<GeoPoint, double, bool> onRoad)
        {
            if (buildings.Count == 0)
            {
                return Array.Empty<GeoPatch>();
            }

            const double h = VillagePlan.HouseSize;
            var patches = new List<GeoPatch> { new GeoPatch(GroundKind.Yard, centre, yardRadius, yardRadius, 0) };
            if (stage == CivStage.Prehistory)
            {
                return patches;
            }

            var kind = RiceGroups.Contains(group) ? GroundKind.Paddy : GroundKind.Wheat;
            foreach (var farm in buildings.Where(b => b.Kind == "farm"))
            {
                var plane = new Tangent(farm.At);
                var count = 2 + new Random((int)StableHash.Fnv1a64($"{seed}:{farm.Id}:fields")).Next(3);
                for (var i = 0; i < count; i++)
                {
                    var random = new Random((int)StableHash.Fnv1a64($"{seed}:{farm.Id}:field:{i}"));
                    for (var t = 0; t < Tries; t++)
                    {
                        var bearing = random.NextDouble() * 2 * Math.PI;
                        var distance = (1.5 + 1.5 * random.NextDouble()) * h;
                        var field = new GeoPatch(kind, plane.ToGeo(distance * Math.Cos(bearing), distance * Math.Sin(bearing)),
                            (0.6 + 0.4 * random.NextDouble()) * h, (0.6 + 0.4 * random.NextDouble()) * h,
                            90 * random.Next(2) + 30 * random.NextDouble() - 15);
                        if (Corners(field).Prepend(field.At).All(c => cellAt(c) == farm.CellId)
                            && buildings.All(b => !Contains(field with { HalfWidth = field.HalfWidth + b.Radius, HalfLength = field.HalfLength + b.Radius }, b.At))
                            && !onRoad(field.At, Math.Sqrt(field.HalfWidth * field.HalfWidth + field.HalfLength * field.HalfLength)))
                        {
                            patches.Add(field);
                            break;
                        }
                    }
                }
            }

            return patches;
        }

        /// <summary>Whether p is on the patch, on the tangent plane at its centre.</summary>
        public static bool Contains(GeoPatch patch, GeoPoint p)
        {
            var (dx, dy) = new Tangent(patch.At).ToPlane(p);
            if (patch.Kind == GroundKind.Yard)
            {
                return dx * dx + dy * dy <= patch.HalfWidth * patch.HalfWidth;
            }

            var a = patch.AngleDeg * Math.PI / 180;
            var x = dx * Math.Cos(a) + dy * Math.Sin(a);
            var y = -dx * Math.Sin(a) + dy * Math.Cos(a);
            return Math.Abs(x) <= patch.HalfWidth && Math.Abs(y) <= patch.HalfLength;
        }

        /// <summary>The four corners of a field, going round.</summary>
        public static IEnumerable<GeoPoint> Corners(GeoPatch patch)
        {
            var plane = new Tangent(patch.At);
            var a = patch.AngleDeg * Math.PI / 180;
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                var x = sx * patch.HalfWidth;
                var y = sy * patch.HalfLength;
                yield return plane.ToGeo(x * Math.Cos(a) - y * Math.Sin(a), x * Math.Sin(a) + y * Math.Cos(a));
            }
        }
    }
}
