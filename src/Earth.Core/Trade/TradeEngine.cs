using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Contracts.World;
using Earth.Core.Causality;
using Earth.Core.Diplomacy;
using Earth.Core.Engine;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Trade
{
    /// <summary>
    /// Neighbouring civilizations at peace open trade routes by themselves. A route lifts the Trade variable on both
    /// borders, lets technology flow to the less advanced side, mixes lineages a little and keeps feeding the
    /// "interest dependence" axis of their relation. War or a bad opinion closes it.
    /// </summary>
    public static class TradeEngine
    {
        private const string Path = "TradeEngine";

        public static void Tick(SimWorld world, SimOptions options, double years)
        {
            var adjacency = options.EffectiveAdjacency(world);
            if (adjacency == null)
            {
                return;
            }

            var cfg = options.Trade;
            CloseBroken(world, options, adjacency);
            if (years > 0)
            {
                foreach (var key in NeighbourPairs(world, adjacency))
                {
                    if (world.TradeRoutes.ContainsKey(key) || IsBanned(world, key))
                    {
                        continue;
                    }

                    var u = world.Rng.Get("trade:" + key).NextDouble();
                    var bar = key.IndexOf('|');
                    var a = key.Substring(0, bar);
                    var b = key.Substring(bar + 1);
                    var baseRate = cfg.OpenRatePerYear * years;
                    var rules = options.ClimateRules;
                    var openness = options.TraitRules.OpennessTrade;
                    var mostLikely = 1 - Math.Exp(-baseRate * (1 + rules.ResourceComplement + rules.CoastTrade) * Civilization.TraitEngine.OpennessFactorMax(openness));
                    if (u < mostLikely
                        && u < 1 - Math.Exp(-baseRate * ClimateEngine.TradeOpenFactor(world, adjacency, a, b, rules, options.Climate)
                            * Civilization.TraitEngine.OpennessFactor(world.Civ(a), world.Civ(b), openness))
                        && CanTrade(world, options, adjacency, a, b))
                    {
                        Open(world, options, a, b, new string[0]);
                    }
                }
            }

            foreach (var route in world.TradeRoutes.Values)
            {
                Run(world, options, adjacency, route, years);
            }
        }

        public static bool IsBanned(SimWorld world, string pairKey)
        {
            return world.TradeBans.TryGetValue(pairKey, out var until) && world.Year < until;
        }

        /// <summary>Checks a trade_route_toggle before anything is changed.</summary>
        public static void ValidateToggle(SimWorld world, SimOptions options, string civId, IReadOnlyList<string> otherCivIds)
        {
            DiplomacyEngine.ValidateToggle(world, civId, otherCivIds);
            var adjacency = options.EffectiveAdjacency(world);
            foreach (var other in otherCivIds)
            {
                if (world.TradeRoutes.ContainsKey(PairKey.Of(civId, other)))
                {
                    continue;
                }

                if (adjacency == null || !adjacency.CivsTouch(world, civId, other))
                {
                    throw new ContractException(Path, "'" + civId + "' and '" + other + "' do not border each other, so no trade route can be opened");
                }

                if (WarEngine.AtWar(world, civId, other))
                {
                    throw new ContractException(Path, "'" + civId + "' and '" + other + "' are at war, so no trade route can be opened");
                }
            }
        }

        /// <summary>
        /// The trade_route_toggle intervention. No partners: every route of the civilization is closed. Otherwise each
        /// partner's route is closed (and blocked for <see cref="TradeConfig.BanYears"/>) or, if there is none, opened.
        /// </summary>
        public static void Toggle(SimWorld world, SimOptions options, string civId, IReadOnlyList<string> otherCivIds, IEnumerable<string> causeIds)
        {
            ValidateToggle(world, options, civId, otherCivIds);
            var causes = new List<string>(causeIds);
            var targets = new List<string>();
            if (otherCivIds.Count == 0)
            {
                foreach (var route in world.TradeRoutes.Values)
                {
                    if (route.A == civId || route.B == civId)
                    {
                        targets.Add(route.A == civId ? route.B : route.A);
                    }
                }
            }
            else
            {
                targets.AddRange(otherCivIds);
            }

            foreach (var other in targets)
            {
                var key = PairKey.Of(civId, other);
                if (world.TradeRoutes.TryGetValue(key, out var route))
                {
                    Close(world, route, causes);
                    world.TradeBans[key] = world.Year + options.Trade.BanYears;
                }
                else
                {
                    world.TradeBans.Remove(key);
                    Open(world, options, civId, other, causes);
                }
            }
        }

        /// <summary>Peace, both sides friendly enough, and enough people on both borders.</summary>
        public static bool CanTrade(SimWorld world, SimOptions options, WorldAdjacency adjacency, string a, string b)
        {
            var cfg = options.Trade;
            if (WarEngine.AtWar(world, a, b))
            {
                return false;
            }

            if (DiplomacyEngine.Opinion(world, options.Diplomacy, a, b) < cfg.MinOpinion
                || DiplomacyEngine.Opinion(world, options.Diplomacy, b, a) < cfg.MinOpinion)
            {
                return false;
            }

            var borders = adjacency.BorderPairs(world, a, b);
            if (borders.Count == 0)
            {
                return false;
            }

            return BorderPopulation(world, borders, true) >= cfg.MinRegionPopulation
                && BorderPopulation(world, borders, false) >= cfg.MinRegionPopulation;
        }

        /// <summary>Opens a route between <paramref name="a"/> and <paramref name="b"/> (any order). Does not check conditions.</summary>
        public static TradeRoute Open(SimWorld world, SimOptions options, string a, string b, IEnumerable<string> causeIds)
        {
            var key = PairKey.Of(a, b);
            var ordered = string.CompareOrdinal(a, b) <= 0;
            var ev = new CausalEvent { Kind = "trade.opened", Time = world.Year, SummaryKey = "trade.opened" };
            ev.CauseIds.AddRange(causeIds);
            if (ev.CauseIds.Count == 0)
            {
                ev.CauseIds.AddRange(FriendlyCauses(world, options, key));
            }

            CivTags.Append(ev, ordered ? a : b, ordered ? b : a);
            world.Causality.AppendNew("trade", ev);
            var route = new TradeRoute
            {
                A = ordered ? a : b,
                B = ordered ? b : a,
                OpenedYear = world.Year,
                LastDealYear = world.Year,
                OpenCausalId = ev.Id,
            };
            world.TradeRoutes[key] = route;
            RecordDeal(world, options, route);
            return route;
        }

        public static void Close(SimWorld world, TradeRoute route, IEnumerable<string> causeIds)
        {
            var ev = new CausalEvent { Kind = "trade.closed", Time = world.Year, SummaryKey = "trade.closed" };
            ev.CauseIds.AddRange(causeIds);
            if (ev.CauseIds.Count == 0)
            {
                ev.CauseIds.Add(route.OpenCausalId);
            }

            CivTags.Append(ev, route.A, route.B);
            world.Causality.AppendNew("trade", ev);
            world.TradeRoutes.Remove(PairKey.Of(route.A, route.B));
        }

        private static void CloseBroken(SimWorld world, SimOptions options, WorldAdjacency adjacency)
        {
            var cfg = options.Trade;
            var broken = new List<TradeRoute>();
            foreach (var route in world.TradeRoutes.Values)
            {
                if (world.Civ(route.A) == null || world.Civ(route.B) == null
                    || WarEngine.AtWar(world, route.A, route.B)
                    || adjacency.BorderPairs(world, route.A, route.B).Count == 0
                    || DiplomacyEngine.Opinion(world, options.Diplomacy, route.A, route.B) <= cfg.CloseOpinion
                    || DiplomacyEngine.Opinion(world, options.Diplomacy, route.B, route.A) <= cfg.CloseOpinion)
                {
                    broken.Add(route);
                }
            }

            foreach (var route in broken)
            {
                Close(world, route, new string[0]);
            }
        }

        private static void Run(SimWorld world, SimOptions options, WorldAdjacency adjacency, TradeRoute route, double years)
        {
            var cfg = options.Trade;
            var borders = adjacency.BorderPairs(world, route.A, route.B);
            if (borders.Count == 0)
            {
                route.Volume = 0;
                return;
            }

            var regionsA = RegionsOf(world, borders, true);
            var regionsB = RegionsOf(world, borders, false);
            var popA = Sum(regionsA, r => r.Population);
            var popB = Sum(regionsB, r => r.Population);
            var tradeA = Mean(regionsA, CoreVariable.Trade);
            var tradeB = Mean(regionsB, CoreVariable.Trade);
            route.Volume = cfg.VolumeScale * Math.Sqrt(popA * popB) * Math.Sqrt(tradeA * tradeB);

            if (years > 0)
            {
                var strength = Math.Min(1, route.Volume / cfg.VolumeReference);
                var luxury = 0.0;
                foreach (var (x, y) in borders)
                {
                    luxury += ClimateEngine.LuxuryFactor(world.Regions[x], world.Regions[y], options.ClimateRules);
                }

                strength *= luxury / borders.Count;
                var gainA = Civilization.TraitEngine.TradeGainFactor(world.Civ(route.A), options.TraitRules);
                var gainB = Civilization.TraitEngine.TradeGainFactor(world.Civ(route.B), options.TraitRules);
                foreach (var r in regionsA)
                {
                    Add(r, CoreVariable.Trade, cfg.TradeGainPerYear * years * strength * gainA);
                }

                foreach (var r in regionsB)
                {
                    Add(r, CoreVariable.Trade, cfg.TradeGainPerYear * years * strength * gainB);
                }

                var techA = Mean(regionsA, CoreVariable.Technology);
                var techB = Mean(regionsB, CoreVariable.Technology);
                var gap = Math.Abs(techA - techB);
                if (gap >= cfg.TechGapMin)
                {
                    // Diffusion only lifts a region toward the partner's mean, never past it: adding to every region of
                    // the behind civ pushed its own leading regions above the partner, and the two ratcheted each other up.
                    var ahead = Math.Max(techA, techB);
                    foreach (var r in techA < techB ? regionsA : regionsB)
                    {
                        var tech = WarEngine.Var(r, CoreVariable.Technology);
                        var room = ahead - tech;
                        if (room > 0)
                        {
                            var absorb = options.Layers.TechnologySpeed(tech);
                            Add(r, CoreVariable.Technology, Math.Min(room, cfg.TechDiffusionPerYear * years * gap * absorb));
                        }
                    }
                }

                var mix = Math.Min(0.5, cfg.LineageMixPerYear * years);
                foreach (var (x, y) in borders)
                {
                    MixLineage(world.Regions[x], world.Regions[y], mix);
                }

                if (world.Year - route.LastDealYear >= cfg.DealIntervalYears)
                {
                    RecordDeal(world, options, route);
                    route.LastDealYear = world.Year;
                }
            }
        }

        private static void RecordDeal(SimWorld world, SimOptions options, TradeRoute route)
        {
            var cfg = options.Trade;
            DiplomacyEngine.Record(world, route.A, route.B, RelationEventKind.TradeDeal, cfg.DealMagnitude, new[] { route.OpenCausalId });
            DiplomacyEngine.Record(world, route.B, route.A, RelationEventKind.TradeDeal, cfg.DealMagnitude, new[] { route.OpenCausalId });
        }

        private static List<string> FriendlyCauses(SimWorld world, SimOptions options, string key)
        {
            var result = new List<string>();
            if (!world.Relations.TryGetValue(key, out var pair))
            {
                return result;
            }

            for (var i = pair.Records.Count - 1; i >= 0 && result.Count < 3; i--)
            {
                var r = pair.Records[i];
                if (r.CausalId.Length > 0 && !options.Diplomacy.Effects[r.Kind].Hostile)
                {
                    result.Add(r.CausalId);
                }
            }

            return result;
        }

        private static SortedSet<string> NeighbourPairs(SimWorld world, WorldAdjacency adjacency)
        {
            var pairs = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var region in world.Regions.Values)
            {
                if (region.OwnerCivId == null || region.OwnerCivId.Contains("|"))
                {
                    continue;
                }

                foreach (var n in adjacency.NeighborsOf(region.Id))
                {
                    var other = world.Region(n)?.OwnerCivId;
                    if (other != null && other != region.OwnerCivId && !other.Contains("|"))
                    {
                        pairs.Add(PairKey.Of(region.OwnerCivId, other));
                    }
                }
            }

            return pairs;
        }

        private static double BorderPopulation(SimWorld world, IReadOnlyList<(string, string)> borders, bool sideA)
        {
            return Sum(RegionsOf(world, borders, sideA), r => r.Population);
        }

        private static List<RegionState> RegionsOf(SimWorld world, IReadOnlyList<(string, string)> borders, bool sideA)
        {
            var ids = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var (x, y) in borders)
            {
                ids.Add(sideA ? x : y);
            }

            var list = new List<RegionState>();
            foreach (var id in ids)
            {
                list.Add(world.Regions[id]);
            }

            return list;
        }

        private static double Sum(List<RegionState> regions, Func<RegionState, double> f)
        {
            double s = 0;
            foreach (var r in regions)
            {
                s += f(r);
            }

            return s;
        }

        private static double Mean(List<RegionState> regions, CoreVariable v)
        {
            if (regions.Count == 0)
            {
                return 0.5;
            }

            double s = 0;
            foreach (var r in regions)
            {
                s += WarEngine.Var(r, v);
            }

            return s / regions.Count;
        }

        private static void Add(RegionState r, CoreVariable v, double delta)
        {
            var now = WarEngine.Var(r, v);
            r.Variables[v] = Math.Max(0, Math.Min(1, now + delta));
        }

        private static void MixLineage(RegionState a, RegionState b, double m)
        {
            if (m <= 0)
            {
                return;
            }

            var keys = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var k in a.Lineage.Shares.Keys)
            {
                keys.Add(k);
            }

            foreach (var k in b.Lineage.Shares.Keys)
            {
                keys.Add(k);
            }

            var newA = new Dictionary<string, double>();
            var newB = new Dictionary<string, double>();
            foreach (var k in keys)
            {
                var x = a.Lineage.Shares.TryGetValue(k, out var xa) ? xa : 0;
                var y = b.Lineage.Shares.TryGetValue(k, out var yb) ? yb : 0;
                newA[k] = x * (1 - m) + y * m;
                newB[k] = y * (1 - m) + x * m;
            }

            a.Lineage = LineageComposition.Normalize(newA);
            b.Lineage = LineageComposition.Normalize(newB);
        }
    }
}
