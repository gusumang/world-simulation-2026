using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.World;
using Earth.Core.Dynasties;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Religions
{
    /// <summary>Religions emerge in civs that reach their stage and spread along borders and trade routes (plan 4e-3b). Display only.</summary>
    public static class ReligionEngine
    {
        private const double Epsilon = 1e-9;

        public static void Tick(SimWorld w, SimOptions o, double years)
        {
            if (!o.Religions)
            {
                return;
            }

            w.ReligionClock += years;
            while (w.ReligionClock >= 1 - Epsilon)
            {
                w.ReligionClock -= 1;
                Year(w, o);
            }
        }

        /// <summary>The region's owner civ holds the theocracy ideology.</summary>
        public static bool Theocratic(SimWorld w, ReligionConfig cfg, RegionState r)
        {
            var civ = r.OwnerCivId == null ? null : w.Civ(r.OwnerCivId);
            return civ != null && civ.Ideologies.Contains(cfg.TheocracyId);
        }

        /// <summary>Population-weighted share of the world that follows the religion; 0 when nobody lives anywhere.</summary>
        public static double WorldShare(SimWorld w, string religionId)
        {
            var regions = Ordered(w).ToList();
            return WorldShare(regions, religionId, Total(regions));
        }

        private static double WorldShare(List<RegionState> regions, string religionId, double total)
        {
            return total > 0 ? regions.Sum(r => r.Population * (r.Religions.TryGetValue(religionId, out var s) ? s : 0)) / total : 0;
        }

        /// <summary>Population-weighted share of the world with no religion; 1 when nobody lives anywhere.</summary>
        public static double WorldNone(SimWorld w)
        {
            var regions = Ordered(w).ToList();
            return WorldNone(regions, Total(regions));
        }

        private static double WorldNone(List<RegionState> regions, double total)
        {
            return total > 0 ? regions.Sum(r => r.Population * (1 - Sum(r.Religions))) / total : 1;
        }

        private static double Total(List<RegionState> regions) => regions.Sum(r => r.Population);

        private static IEnumerable<RegionState> Ordered(SimWorld w) => w.Regions.Values.OrderBy(r => r.Id, StringComparer.Ordinal);

        private static double Sum(Dictionary<string, double> shares) => shares.Keys.OrderBy(k => k, StringComparer.Ordinal).Sum(k => shares[k]);

        /// <summary>The most religion a region may hold: 1 if theocratic, else 1 − RegionMinNone.</summary>
        private static double Cap(SimWorld w, ReligionConfig cfg, RegionState r) => Theocratic(w, cfg, r) ? 1 : 1 - cfg.RegionMinNone;

        /// <summary>How much more religion the region may hold: its cap minus what it holds.</summary>
        private static double Room(SimWorld w, ReligionConfig cfg, RegionState r) => Cap(w, cfg, r) - Sum(r.Religions);

        private static void Scale(RegionState r, double k)
        {
            foreach (var key in r.Religions.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList())
            {
                r.Religions[key] *= k;
            }
        }

        private static void Year(SimWorld w, SimOptions o)
        {
            var regions = Ordered(w).ToList();
            var total = Total(regions);
            if (total <= 0)
            {
                return;
            }

            var cfg = o.ReligionRules;
            // Population drift and theocracy loss or conquest can leave shares over the caps between steps, so they are restored here
            // (the user's caps win over the "never cut shares" rule). Each restore only lowers shares, so a later one never breaks an earlier one.
            foreach (var r in regions.Where(r => !Theocratic(w, cfg, r)))
            {
                var sum = Sum(r.Religions);
                if (sum > 1 - cfg.RegionMinNone)
                {
                    Scale(r, (1 - cfg.RegionMinNone) / sum);
                }
            }

            foreach (var def in cfg.Catalog.Religions)
            {
                var share = WorldShare(regions, def.Id, total);
                if (share > cfg.WorldMaxShare)
                {
                    foreach (var r in regions)
                    {
                        if (r.Religions.ContainsKey(def.Id))
                        {
                            r.Religions[def.Id] *= cfg.WorldMaxShare / share;
                        }
                    }
                }
            }

            var none = WorldNone(regions, total);
            if (none < cfg.WorldMinNone)
            {
                var k = (1 - cfg.WorldMinNone) / (1 - none);
                foreach (var r in regions)
                {
                    Scale(r, k);
                }
            }

            var snapshot = regions.ToDictionary(r => r.Id, r => new Dictionary<string, double>(r.Religions, StringComparer.Ordinal), StringComparer.Ordinal);
            var owners = new OwnerIndex(w);
            Emerge(w, cfg, owners, regions, total);
            Spread(w, o, regions, snapshot, total);
        }

        private static void Emerge(SimWorld w, ReligionConfig cfg, OwnerIndex owners, List<RegionState> regions, double total)
        {
            foreach (var def in cfg.Catalog.Religions)
            {
                if (regions.Any(r => r.Religions.ContainsKey(def.Id)))
                {
                    continue;
                }

                var candidates = w.Civs.Values.Where(c => c.Stage >= def.Stage && owners.RegionsOf(c.Id).Count > 0).Select(c => c.Id).ToList();
                if (candidates.Count == 0)
                {
                    continue;
                }

                var rng = w.Rng.Get("religion:" + def.Id);
                if (rng.NextDouble() >= 1 - Math.Exp(-cfg.EmergeRate))
                {
                    continue;
                }

                var pool = candidates.SelectMany(owners.RegionsOf).Select(id => w.Regions[id]).Where(r => r.Population > 0)
                    .OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
                if (pool.Count == 0)
                {
                    continue;
                }

                var factors = pool.Select(r => (Region: r, Factor: ReligionCatalog.LineageFactor(def, r))).ToList();
                var best = factors.Max(f => f.Factor);
                var tied = factors.Where(f => f.Factor == best).Select(f => f.Region).ToList();
                var origin = tied.Count > 1 ? tied[rng.NextInt(tied.Count)] : tied[0];
                var room = Room(w, cfg, origin);
                if (room <= 0)
                {
                    continue;
                }

                var share = Math.Min(cfg.OriginShare, room);
                var added = origin.Population * share / total;
                if (WorldShare(regions, def.Id, total) + added > cfg.WorldMaxShare || WorldNone(regions, total) - added < cfg.WorldMinNone)
                {
                    continue;
                }

                origin.Religions[def.Id] = share;
                var ev = new CausalEvent { Kind = "religion.emerged", Time = w.Year, RegionId = origin.Id, SummaryKey = "religion.emerged" };
                ev.TopInputs.Add(new CausalInput { Name = "religion:" + def.Id, Contribution = 1 });
                w.Causality.AppendNew("religion", ev);
            }
        }

        private static void Spread(SimWorld w, SimOptions o, List<RegionState> regions,
            Dictionary<string, Dictionary<string, double>> snapshot, double total)
        {
            var cfg = o.ReligionRules;
            var paths = new List<(string From, string To)>();
            var adjacency = o.EffectiveAdjacency(w);
            if (adjacency != null)
            {
                foreach (var r in regions)
                {
                    foreach (var n in adjacency.NeighborsOf(r.Id))
                    {
                        if (snapshot.ContainsKey(n))
                        {
                            paths.Add((n, r.Id));
                        }
                    }
                }
            }

            foreach (var route in w.TradeRoutes.Values)
            {
                var a = DynastyEngine.CapitalOf(w, route.A);
                var b = DynastyEngine.CapitalOf(w, route.B);
                if (a != null && b != null && a != b)
                {
                    paths.Add((a, b));
                    paths.Add((b, a));
                }
            }

            double Snap(string region, string religion) => snapshot[region].TryGetValue(religion, out var s) ? s : 0;

            // Each increase is clipped to its region's start-of-year room before the world checks, so a full region adds nothing.
            var startRoom = regions.ToDictionary(
                r => r.Id,
                r => Math.Max(0, Cap(w, cfg, r) - Sum(snapshot[r.Id])),
                StringComparer.Ordinal);

            var increases = new SortedDictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
            foreach (var def in cfg.Catalog.Religions)
            {
                var inc = new Dictionary<string, double>(StringComparer.Ordinal);
                foreach (var (from, to) in paths)
                {
                    var gap = Snap(from, def.Id) - Snap(to, def.Id);
                    if (gap > 0)
                    {
                        inc[to] = (inc.TryGetValue(to, out var v) ? v : 0) + cfg.ReligionSpread * ReligionCatalog.LineageFactor(def, w.Regions[to]) * gap;
                    }
                }

                foreach (var to in inc.Keys.ToList())
                {
                    inc[to] = Math.Min(inc[to], startRoom[to]);
                }

                if (inc.Count > 0 && WorldShare(regions, def.Id, total) + Added(w, inc, total) <= cfg.WorldMaxShare)
                {
                    increases[def.Id] = inc;
                }
            }

            if (WorldNone(regions, total) - increases.Values.Sum(inc => Added(w, inc, total)) < cfg.WorldMinNone)
            {
                return;
            }

            foreach (var r in regions)
            {
                foreach (var pair in increases)
                {
                    if (!pair.Value.TryGetValue(r.Id, out var inc) || inc <= 0)
                    {
                        continue;
                    }

                    var room = Room(w, cfg, r);
                    if (room > 0)
                    {
                        r.Religions[pair.Key] = (r.Religions.TryGetValue(pair.Key, out var s) ? s : 0) + Math.Min(inc, room);
                    }
                }
            }
        }

        /// <summary>World share the increases would add, in region ID order.</summary>
        private static double Added(SimWorld w, Dictionary<string, double> inc, double total)
        {
            return inc.Keys.OrderBy(k => k, StringComparer.Ordinal).Sum(id => w.Regions[id].Population * inc[id]) / total;
        }
    }
}
