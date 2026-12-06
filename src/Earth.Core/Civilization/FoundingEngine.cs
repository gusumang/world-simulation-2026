using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Contracts.Interventions;
using Earth.Contracts.Rail;
using Earth.Contracts.World;
using Earth.Core.Causality;
using Earth.Core.Rail;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Civilization
{
    /// <summary>Civilizations are founded under conditions; the rail only pulls (design 6-2).</summary>
    public static class FoundingEngine
    {
        /// <summary>How good a region is as a place to found a civilization, in [0,1].</summary>
        /// <remarks>Without technology (a prehistoric tribe) the other terms are rescaled to [0,1].</remarks>
        public static double Score(RegionState region, FoundingConfig c, bool withTechnology = true, bool withStability = true)
        {
            var population = region.Population > 0 ? Math.Min(1, region.Population / c.PopulationTarget) : 0;
            var score = c.WeightPopulation * population
                + c.WeightFood * Clamp01(WarEngine.Var(region, CoreVariable.Food))
                + (withStability ? c.WeightStability * Clamp01(WarEngine.Var(region, CoreVariable.Stability)) : 0)
                + (withTechnology ? c.WeightTechnology * Clamp01(WarEngine.Var(region, CoreVariable.Technology)) : 0);
            var weight = 1 - (withTechnology ? 0 : c.WeightTechnology) - (withStability ? 0 : c.WeightStability);
            return score / weight;
        }

        public static void Tick(SimWorld world, SimOptions options, RailData rail, double years)
        {
            if (!options.EmergentCivs || years <= 0)
            {
                return;
            }

            TickRail(world, options, rail, years);
            TickEmergent(world, options, rail, years);
        }

        private const string Path = "FoundingEngine";

        /// <summary>
        /// The regions a nation_formation_block intervention covers: the target region, or the founding sites of a rail
        /// civilization that has not been founded yet. Throws before anything is changed if the target is not one of those.
        /// </summary>
        public static IReadOnlyList<string> BlockedRegions(SimWorld world, RailData rail, Intervention i)
        {
            if (i.TargetId == null)
            {
                throw new ContractException(Path, "nation_formation_block needs a target region or civilization");
            }

            if (i.Target == TargetKind.Region)
            {
                if (world.Region(i.TargetId) == null)
                {
                    throw new ContractException(Path, "nation_formation_block: unknown region '" + i.TargetId + "'");
                }

                return new[] { i.TargetId };
            }

            if (i.Target == TargetKind.Civ)
            {
                if (world.Civ(i.TargetId) != null)
                {
                    throw new ContractException(Path, "nation_formation_block: '" + i.TargetId + "' already exists, only a civilization not yet founded can be blocked");
                }

                var sites = RailOwnership.FoundingSites(rail, i.TargetId);
                if (sites.Count == 0)
                {
                    throw new ContractException(Path, "nation_formation_block: '" + i.TargetId + "' is not a civilization the rail founds");
                }

                return sites;
            }

            throw new ContractException(Path, "nation_formation_block targets a region or a civilization, got " + i.Target);
        }

        /// <summary>Stops founding in the covered regions for <see cref="FoundingConfig.DefaultBlockYears"/> times the strength.</summary>
        public static void Block(SimWorld world, RailData rail, FoundingConfig cfg, Intervention i)
        {
            var until = world.Year + cfg.DefaultBlockYears * Math.Max(0, i.Strength);
            foreach (var regionId in BlockedRegions(world, rail, i))
            {
                if (!world.FoundingBans.TryGetValue(regionId, out var old) || old < until)
                {
                    world.FoundingBans[regionId] = until;
                }
            }
        }

        internal static bool IsBlocked(SimWorld world, string regionId)
        {
            return world.FoundingBans.TryGetValue(regionId, out var until) && world.Year < until;
        }

        private static void TickRail(SimWorld world, SimOptions options, RailData rail, double years)
        {
            var cfg = options.Founding;
            var endingsOn = Endings.EndingEngine.On(options);
            foreach (var civId in RailOwnership.RailCivIds(rail))
            {
                var foundingYear = RailOwnership.FoundingYear(rail, civId)!.Value;
                if (world.Civ(civId) != null || foundingYear > world.Year || world.EndedCivs.ContainsKey(civId))
                {
                    continue;
                }

                // A civ whose rail ownership is over must not found after its own end.
                if (endingsOn && RailOwnership.FinalEndYear(rail, civId) <= world.Year)
                {
                    continue;
                }

                RegionState? best = null;
                var bestScore = 0.0;
                var bestPull = 0.0;
                var yields = new Dictionary<string, double>(StringComparer.Ordinal);
                foreach (var siteId in RailOwnership.FoundingSites(rail, civId))
                {
                    var site = world.Region(siteId);
                    // Only the owner the rail names for the site now holds it; any other holder (a tribe, a settler, a
                    // conqueror) gives way and the rail civilization absorbs the site.
                    if (site == null || (site.OwnerCivId != null && site.OwnerCivId == RailOwnership.OwnerAt(rail, siteId, world.Year)) || IsBlocked(world, siteId))
                    {
                        continue;
                    }

                    // Land another polity holds has its stability worn down by that rule; the rail civ replaces the holder, so only held sites ignore stability.
                    var score = Score(site, cfg, withStability: site.OwnerCivId == null);
                    if (score < cfg.MinScore)
                    {
                        continue;
                    }

                    // A predecessor that outlived its rail end gives its site way the weaker it is, and not at all once interventions fully freed it.
                    var holderId = endingsOn ? RailOwnership.HolderAt(world, rail, siteId) : null;
                    var pull = (score - cfg.MinScore) / (1 - cfg.MinScore);
                    if (holderId != null)
                    {
                        if (!yields.TryGetValue(holderId, out var give))
                        {
                            yields[holderId] = give = Endings.EndingEngine.Yield(world, holderId);
                        }

                        pull *= give;
                    }

                    if (pull > bestPull)
                    {
                        best = site;
                        bestScore = score;
                        bestPull = pull;
                    }
                }

                if (best == null)
                {
                    continue;
                }

                var rate = cfg.RailRatePerYear * options.HistoryFidelity * bestPull;
                if (rate <= 0 || world.Rng.Get("found:" + civId).NextDouble() >= 1 - Math.Exp(-rate * years))
                {
                    continue;
                }

                var ev = new CausalEvent { Kind = "civ.founded", Time = world.Year, RegionId = best.Id, SummaryKey = "civ.founded" };
                ev.TopInputs.Add(new CausalInput { Name = "score", Contribution = bestScore });
                ev.TopInputs.Add(new CausalInput { Name = "lateness", Contribution = world.Year - foundingYear });
                CivTags.Append(ev, civId);
                world.Causality.AppendNew("founded", ev);
                world.Civs[civId] = new CivState { Id = civId, Name = civId, Stage = StageEngine.StageFor(WarEngine.Var(best, CoreVariable.Technology), options.Stages) };
                world.OwnerOverrides.Remove(best.Id);
                best.OwnerCivId = civId;
            }
        }

        private static void TickEmergent(SimWorld world, SimOptions options, RailData rail, double years)
        {
            var cfg = options.Founding;
            var foundedNow = new HashSet<string>(StringComparer.Ordinal);

            // Once emergent civs have lifespans they take turns: land they leave refounds at the normal rate, and its
            // stability (worn to about 0 while it was held, docs/endings.md 6-3) is left out of the score.
            var turns = Endings.EndingEngine.On(options) && options.EndingRules.EmergentLifespans && world.Year >= options.EndingRules.EmergentLifespanFromYear;
            foreach (var region in world.Regions.Values)
            {
                if (region.OwnerCivId != null || region.Population < cfg.EmergentMinPopulation
                    || IsBlocked(world, region.Id) || RailOwnership.OwnerAt(rail, region.Id, world.Year) != null)
                {
                    continue;
                }

                // A tribe: still prehistoric technology, so the score leaves technology out and the rate is slow.
                var tribe = StageEngine.StageFor(WarEngine.Var(region, CoreVariable.Technology), options.Stages) == CivStage.Prehistory;
                var score = Score(region, cfg, withTechnology: !tribe, withStability: !turns);
                if (score < cfg.EmergentMinScore || NextToAny(options, region.Id, foundedNow))
                {
                    continue;
                }

                var rate = (tribe && !turns ? cfg.TribeRatePerYear : cfg.EmergentRatePerYear) * (score - cfg.EmergentMinScore) / (1 - cfg.EmergentMinScore);
                if (world.Rng.Get("found:" + region.Id).NextDouble() >= 1 - Math.Exp(-rate * years))
                {
                    continue;
                }

                var ev = new CausalEvent { Kind = "civ.founded", Time = world.Year, RegionId = region.Id, SummaryKey = "civ.founded" };
                ev.TopInputs.Add(new CausalInput { Name = "score", Contribution = score });
                ev.TopInputs.Add(new CausalInput { Name = "emergent", Contribution = 1 });
                var civId = NewCivId(world, region.Id);
                CivTags.Append(ev, civId);
                world.Causality.AppendNew("founded", ev);
                world.Civs[civId] = new CivState { Id = civId, Name = civId, Stage = StageEngine.StageFor(WarEngine.Var(region, CoreVariable.Technology), options.Stages) };
                region.OwnerCivId = civId;
                world.OwnerOverrides[region.Id] = new OwnerOverride
                {
                    Kind = OverrideKind.Settlement,
                    RegionId = region.Id,
                    CivId = civId,
                    ConqueredYear = world.Year,
                    ConquestCausalId = ev.Id,
                };
                foundedNow.Add(region.Id);
            }
        }

        private static bool NextToAny(SimOptions options, string regionId, HashSet<string> others)
        {
            if (options.Adjacency == null || others.Count == 0)
            {
                return false;
            }

            foreach (var n in options.Adjacency.NeighborsOf(regionId))
            {
                if (others.Contains(n))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True for an emergent civ or a fragment of one: the id keeps the "emergent:" root through every split.</summary>
        public static bool IsEmergent(string civId)
        {
            return civId.StartsWith("emergent:", StringComparison.Ordinal) || civId.StartsWith("split:emergent:", StringComparison.Ordinal);
        }

        private static string NewCivId(SimWorld world, string regionId)
        {
            var id = "emergent:" + regionId;
            for (var n = 2; world.Civ(id) != null || world.EndedCivs.ContainsKey(id); n++)
            {
                id = "emergent:" + regionId + "#" + n;
            }

            return id;
        }

        private static double Clamp01(double x)
        {
            return x < 0 ? 0 : x > 1 ? 1 : x;
        }
    }
}
