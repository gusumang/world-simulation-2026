using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Render;
using Earth.Contracts.World;
using Earth.Core.Rng;
using Earth.Geo;

namespace Earth.Stage
{
    /// <summary>
    /// The settlement net of a stage from world snapshots. Sites are made once per cell; ranks keep last time's capital and
    /// towns within the slack; roads are found again only when their nodes, the hamlets or the civ's stage cells change, and
    /// a settlement is rebuilt only when its own inputs change (otherwise last time's instances come back).
    /// </summary>
    public sealed class StagePlanner
    {
        private readonly CellMap _cells;
        private readonly HashSet<string> _stage;
        private readonly List<string> _stageOrder;
        private readonly string? _civId;
        private readonly long _seed;
        private readonly BuildingManifest _manifest;
        private readonly StageCulture _culture;
        private readonly IReadOnlyList<(string A, string B)> _borders;
        private readonly HashSet<(string, string)> _neighbours;
        private readonly Dictionary<string, Cell> _byId;
        private readonly Dictionary<string, Site> _sites = new Dictionary<string, Site>(StringComparer.Ordinal);
        private readonly Dictionary<string, (string Key, IReadOnlyList<Road> Roads, Settlement Settlement)> _built =
            new Dictionary<string, (string, IReadOnlyList<Road>, Settlement)>(StringComparer.Ordinal);
        private readonly Dictionary<string, IReadOnlyList<string>> _slotCells = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        private Ranks? _ranks;
        private string? _roadKey;
        private IReadOnlyList<Road> _roads = Array.Empty<Road>();
        private IReadOnlyList<Road>? _streetsFor;
        private string? _streetsKey;
        private IReadOnlyList<Road> _withStreets = Array.Empty<Road>();

        public StagePlanner(CellMap cells, IReadOnlyCollection<string> stageCells, string? civId, long seed, BuildingManifest manifest, StageCulture culture)
        {
            _cells = cells;
            _stage = new HashSet<string>(stageCells, StringComparer.Ordinal);
            _stageOrder = _stage.OrderBy(id => id, StringComparer.Ordinal).ToList();
            _civId = civId;
            _seed = seed;
            _manifest = manifest;
            _culture = culture;
            _borders = cells.LandBorders();
            _neighbours = new HashSet<(string, string)>(_borders.SelectMany(b => new[] { (b.A, b.B), (b.B, b.A) }));
            _byId = cells.Cells.ToDictionary(c => c.Id, StringComparer.Ordinal);
        }

        /// <summary>2.5 × the radius of a disc of the cell's area, in globe units (as RegionSlab.HalfAngle).</summary>
        public static double Reach(Cell cell) => 2.5 * Math.Sqrt(cell.AreaKm2 / Math.PI) / GeoMath.EarthRadiusKm;

        public StageNet Update(WorldFrame world)
        {
            var regions = world.Regions.ToDictionary(r => r.Id, StringComparer.Ordinal);
            string? Owner(string id) => regions.TryGetValue(id, out var r) ? r.OwnerCivId : null;
            bool Ours(string id) => _civId != null && _stage.Contains(id) && Owner(id) == _civId;

            _ranks = Hierarchy.Choose(_civId, world.Regions, _stage, TooClose, _ranks);

            // Tiers and house counts.
            var plan = new List<(string Id, Tier Tier, int Houses)>();
            var capital = _ranks.Capital;
            var cityHouses = capital == null ? 0 : Hierarchy.CityHouses(regions[capital].Population, regions[capital].Stage);
            if (capital != null && _stage.Contains(capital))
            {
                plan.Add((capital, Tier.City, cityHouses));
            }

            for (var i = 0; i < _ranks.Towns.Count; i++)
            {
                plan.Add((_ranks.Towns[i], Tier.Town, Hierarchy.TownHouses(cityHouses, i + 2)));
            }

            var towns = plan.Select(p => SiteOf(p.Id)).ToList();
            var ranked = new HashSet<string>(plan.Select(p => p.Id), StringComparer.Ordinal);
            foreach (var id in _stageOrder.Where(id => !ranked.Contains(id)))
            {
                var farms = Hierarchy.Farms(regions.TryGetValue(id, out var r) ? r.Population : 0);
                if (farms > 0 && towns.All(t => Tangent.Distance(SiteOf(id).Centre, t.Centre) >= t.FullRadius))
                {
                    plan.Add((id, Tier.Hamlet, farms));
                }
            }

            var gates = _civId == null
                ? new List<Gate>()
                : RoadNet.Gates(_civId, world.Regions, _stage, _borders, id => Centre(_byId[id]), CellAt)
                    .Select(g => g with { ModelId = Model("gate", g.CellId, g.Id, regions, world.Year) }).ToList();

            // Roads, found again only when what they join changes.
            var ownCells = string.Join(",", _stageOrder.Where(Ours));
            var joined = plan.Where(p => p.Tier != Tier.Hamlet || Ours(p.Id)).ToList();
            var roadKey = string.Join(";", joined.Select(p => p.Tier == Tier.Hamlet ? p.Id : $"{p.Id}:{p.Tier}").OrderBy(k => k, StringComparer.Ordinal))
                          + "|" + string.Join(";", gates.Select(g => g.Id)) + "|" + ownCells;
            if (roadKey != _roadKey)
            {
                _roadKey = roadKey;
                _roads = _civId == null
                    ? Array.Empty<Road>()
                    : RoadNet.Build(joined.Select(p => (SiteOf(p.Id), p.Tier)).ToList(), gates,
                        p => CellAt(p) is { } id && Ours(id), id => Reach(_byId[id]));
            }

            var roads = _roads;
            var settlements = new List<Settlement>();
            foreach (var (id, tier, houses) in plan.OrderBy(p => p.Id, StringComparer.Ordinal))
            {
                var region = regions[id];
                var group = _culture.Group(region.OwnerCivId, id, region.Stage, world.Year);
                var ours = tier != Tier.Hamlet || Ours(id);
                // Only the owners of the cells its slots fall in can change what it shows.
                var key = $"{tier}|{houses}|{region.Stage}|{group}|{ours}|{(ours ? string.Join(",", SlotCells(id).Where(Ours)) : "")}";
                if (!_built.TryGetValue(id, out var last) || last.Key != key || !ReferenceEquals(last.Roads, roads))
                {
                    var settlement = SettlementPlan.Build(SiteOf(id), tier, houses, region.Stage, group, _manifest, _seed,
                        ours ? (Func<string, bool>)Ours : c => c == id, (p, r) => RoadNet.OnRoad(roads, p, r), CellAt);
                    _built[id] = last = (key, roads, settlement);
                }

                settlements.Add(last.Settlement);
            }

            var ports = plan.Where(p => p.Tier != Tier.Hamlet && SiteOf(p.Id).Port != null).OrderBy(p => p.Id, StringComparer.Ordinal)
                .Select(p => new Port($"port:{p.Id}", p.Id, SiteOf(p.Id).Port!, Model("harbor", p.Id, $"port:{p.Id}", regions, world.Year))).ToList();
            return new StageNet(_civId, settlements, WithTownStreets(roads, settlements, regions, Ours), gates, ports);
        }

        /// <summary>
        /// The roads plus the streets inside towns (not prehistoric camps), from the centre out to the town's edge on own land,
        /// so its houses line a street; a street already drawn in full (it leads on) is left as it is. The same list comes
        /// back while nothing changes, so the stage keeps its road mesh.
        /// </summary>
        private IReadOnlyList<Road> WithTownStreets(IReadOnlyList<Road> roads, IReadOnlyList<Settlement> settlements,
            Dictionary<string, RegionSummary> regions, Func<string, bool> ours)
        {
            const double h = VillagePlan.HouseSize;
            var drawn = new HashSet<string>(roads.Select(r => r.Id), StringComparer.Ordinal);
            var inner = new List<Road>();
            foreach (var town in settlements.Where(s => regions[s.Id].Stage != CivStage.Prehistory && s.Radius > 0))
            {
                var site = SiteOf(town.Id);
                var plane = new Tangent(site.Centre);
                for (var n = 0; n < site.Streets.Count; n++)
                {
                    var street = site.Streets[n];
                    if (drawn.Contains($"street:{town.Id}:{n}"))
                    {
                        continue;
                    }

                    GeoPoint Along(double d) => plane.ToGeo(d * Math.Cos(street.BearingDeg * Math.PI / 180), d * Math.Sin(street.BearingDeg * Math.PI / 180));
                    var length = 0.0;
                    for (var d = 0.5 * h; d <= Math.Min(street.Length, town.Radius) && CellAt(Along(d)) is { } cell && ours(cell); d += 0.5 * h)
                    {
                        length = d;
                    }

                    if (length >= h)
                    {
                        inner.Add(new Road($"street:{town.Id}:{n}", RoadKind.Street, town.Id, town.Id, new[] { site.Centre, Along(length) }));
                    }
                }
            }

            var key = string.Join(";", inner.Select(r => $"{r.Id}:{r.Points[1].Lat:R},{r.Points[1].Lon:R}"));
            if (!ReferenceEquals(roads, _streetsFor) || key != _streetsKey)
            {
                _streetsFor = roads;
                _streetsKey = key;
                _withStreets = inner.Count == 0 ? roads : roads.Concat(inner).ToList();
            }

            return _withStreets;
        }

        private bool TooClose(string a, string b)
        {
            var (sa, sb) = (SiteOf(a), SiteOf(b));
            return _neighbours.Contains((a, b)) || Tangent.Distance(sa.Centre, sb.Centre) < sa.FullRadius + sb.FullRadius;
        }

        /// <summary>The cells a site's slots fall in.</summary>
        private IReadOnlyList<string> SlotCells(string id)
        {
            if (!_slotCells.TryGetValue(id, out var cells))
            {
                var site = SiteOf(id);
                _slotCells[id] = cells = site.Slots.Concat(site.Farmstead).Concat(site.Camp).Select(s => s.CellId).Distinct().OrderBy(c => c, StringComparer.Ordinal).ToList();
            }

            return cells;
        }

        private string? Model(string kind, string cellId, string id, Dictionary<string, RegionSummary> regions, double year)
        {
            var region = regions[cellId];
            var variants = _manifest.Pick(kind, region.Stage, _culture.Group(region.OwnerCivId, cellId, region.Stage, year));
            return variants.Count == 0 ? null : variants[(int)(StableHash.Fnv1a64($"{_seed}:{id}") % (ulong)variants.Count)].Id;
        }

        private Site SiteOf(string id)
        {
            if (!_sites.TryGetValue(id, out var site))
            {
                _sites[id] = site = SiteSlots.Build(_seed, id, Centre(_byId[id]), CellAt);
            }

            return site;
        }

        private string? CellAt(GeoPoint p) => _cells.RegionAt(p.Lat, p.Lon);

        private static GeoPoint Centre(Cell cell) => new GeoPoint(cell.Lat, cell.Lon);
    }

    /// <summary>Where nature may stand near a cell, and a key that changes only when the obstacles there change.</summary>
    public static class StageClear
    {
        public static (Func<GeoPoint, bool> Clear, string Key) Around(StageNet net, GeoPoint centre, double reach)
        {
            var spacing = NatureScatter.Spacing;
            var towns = net.Settlements.Where(s => s.Tier != Tier.Hamlet && Tangent.Distance(s.Centre, centre) < reach + s.FullRadius).ToList();
            var roads = net.Roads.Where(r => RoadNet.OnRoad(new[] { r }, centre, reach + spacing)).ToList();
            var hamlets = net.Settlements.Where(s => s.Tier == Tier.Hamlet).ToList();
            var buildings = hamlets.SelectMany(s => s.Buildings).Where(b => Tangent.Distance(b.At, centre) < reach + b.Radius + spacing).ToList();
            var patches = hamlets.SelectMany(s => s.Ground)
                .Where(p => Tangent.Distance(p.At, centre) < reach + Math.Sqrt(p.HalfWidth * p.HalfWidth + p.HalfLength * p.HalfLength)).ToList();

            bool Clear(GeoPoint p) =>
                towns.All(t => Tangent.Distance(p, t.Centre) >= t.FullRadius)
                && !RoadNet.OnRoad(roads, p, spacing)
                && buildings.All(b => Tangent.Distance(p, b.At) >= b.Radius + spacing)
                && patches.All(g => !VillageGround.Contains(g, p));

            var key = string.Join(",", towns.Select(t => $"{t.Id}:{t.Tier}")) + "|" + string.Join(",", roads.Select(r => $"{r.Id}:{r.Points.Count}"))
                      + "|" + string.Join(",", buildings.Select(b => b.Id)) + "|" + patches.Count;
            return (Clear, key);
        }
    }
}
