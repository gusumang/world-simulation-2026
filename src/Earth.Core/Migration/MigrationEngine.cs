using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.Rail;
using Earth.Contracts.World;
using Earth.Core.Diffusion;
using Earth.Core.Ideology;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Migration
{
    /// <summary>
    /// People move from regions under pressure to better or emptier neighbours. Population is conserved, lineage and
    /// the mean technology and faith move with the people, and migrants can settle land nobody owns.
    /// All flows of a tick are computed from the same starting state and then applied together, so the order of
    /// regions never changes the result.
    /// </summary>
    public static class MigrationEngine
    {
        private sealed class Flow
        {
            public string Src = "";
            public string Dst = "";
            public double Amount;
            public string? EventId;
        }

        private static readonly RailData Empty = new RailData();

        /// <param name="rail">Gives rail civs their cell caps for settlement (none without it).</param>
        public static void Tick(SimWorld world, SimOptions options, double years, RailData? rail = null)
        {
            if (years > 0)
            {
                Run(world, options, years, null, new string[0], rail ?? Empty);
            }
        }

        /// <summary>
        /// The mass_migration intervention: the listed regions send people out right now, as if
        /// <see cref="MigrationConfig.MassMigrationYears"/> had passed with extra push.
        /// </summary>
        public static void PushNow(SimWorld world, SimOptions options, IReadOnlyCollection<string> regionIds, double strength, IEnumerable<string> causeIds)
        {
            var boost = options.Migration.MassMigrationPushBonus * Math.Max(0, strength);
            Run(world, options, options.Migration.MassMigrationYears, (new HashSet<string>(regionIds, StringComparer.Ordinal), boost), causeIds, Empty);
        }

        private static void Run(SimWorld world, SimOptions options, double years, (HashSet<string> Regions, double Boost)? only, IEnumerable<string> causeIds, RailData rail)
        {
            var adjacency = options.EffectiveAdjacency(world);
            if (adjacency == null)
            {
                return;
            }

            var cfg = options.Migration;
            var flows = new List<Flow>();
            foreach (var region in world.Regions.Values)
            {
                if (only != null && !only.Value.Regions.Contains(region.Id))
                {
                    continue;
                }

                var neighbours = adjacency.NeighborsOf(region.Id);
                if (neighbours.Count == 0 || region.Population <= cfg.MinPopulation)
                {
                    continue;
                }

                var push = MigrationScore.Push(world, region, neighbours, cfg) + (only?.Boost ?? 0);
                push = Math.Max(0, Math.Min(1, push));
                var total = Math.Min(region.Population * push * cfg.RatePerYear * years, region.Population * cfg.MaxEmigrationPerTick);
                total = Math.Min(total, region.Population - cfg.MinPopulation);
                if (!(total >= cfg.MinShareToMove * region.Population))
                {
                    continue;
                }

                var weights = new List<double>();
                double sum = 0;
                foreach (var id in neighbours)
                {
                    var w = world.Region(id) is RegionState dst ? MigrationScore.Pull(world, options, region, dst) : 0;
                    weights.Add(w);
                    sum += w;
                }

                if (!(sum > 0))
                {
                    continue;
                }

                for (var i = 0; i < neighbours.Count; i++)
                {
                    if (weights[i] > 0)
                    {
                        flows.Add(new Flow { Src = region.Id, Dst = neighbours[i], Amount = total * weights[i] / sum });
                    }
                }
            }

            if (flows.Count == 0)
            {
                return;
            }

            WriteEvents(world, cfg, flows, causeIds);
            Apply(world, options, flows, rail);
        }

        private static void WriteEvents(SimWorld world, MigrationConfig cfg, List<Flow> flows, IEnumerable<string> causeIds)
        {
            var causes = new List<string>(causeIds);
            foreach (var f in flows)
            {
                var src = world.Regions[f.Src];
                if (f.Amount < cfg.EventShare * src.Population || RecentFlowEvent(world, cfg, f) != null)
                {
                    continue;
                }

                var ev = new CausalEvent { Kind = "migration.flow", Time = world.Year, RegionId = f.Src, SummaryKey = "migration.flow" };
                ev.CauseIds.AddRange(causes);
                ev.TopInputs.Add(new CausalInput { Name = "to:" + f.Dst, Contribution = f.Amount });
                world.Causality.AppendNew("migration", ev);
                f.EventId = ev.Id;
            }
        }

        private static string? RecentFlowEvent(SimWorld world, MigrationConfig cfg, Flow f)
        {
            var all = world.Causality.All;
            for (var i = all.Count - 1; i >= 0; i--)
            {
                var e = all[i];
                if (e.Time < world.Year - cfg.EventIntervalYears)
                {
                    break;
                }

                if (e.Kind == "migration.flow" && e.RegionId == f.Src && e.TopInputs.Count > 0 && e.TopInputs[0].Name == "to:" + f.Dst)
                {
                    return e.Id;
                }
            }

            return null;
        }

        private static void Apply(SimWorld world, SimOptions options, List<Flow> flows, RailData rail)
        {
            flows.Sort((a, b) =>
            {
                var c = string.CompareOrdinal(a.Src, b.Src);
                return c != 0 ? c : string.CompareOrdinal(a.Dst, b.Dst);
            });

            var outflow = new SortedDictionary<string, double>(StringComparer.Ordinal);
            var inflows = new SortedDictionary<string, List<Flow>>(StringComparer.Ordinal);
            foreach (var f in flows)
            {
                outflow[f.Src] = (outflow.TryGetValue(f.Src, out var o) ? o : 0) + f.Amount;
                if (!inflows.TryGetValue(f.Dst, out var list))
                {
                    list = new List<Flow>();
                    inflows[f.Dst] = list;
                }

                list.Add(f);
            }

            var touched = new SortedSet<string>(outflow.Keys, StringComparer.Ordinal);
            touched.UnionWith(inflows.Keys);

            // start-of-tick values of every region that sends people out
            var startPop = new Dictionary<string, double>();
            var startLineage = new Dictionary<string, Dictionary<string, double>>();
            var startTech = new Dictionary<string, double>();
            var startFaith = new Dictionary<string, double>();
            var diffusion = DiffusionEngine.On(options);
            foreach (var id in touched)
            {
                var r = world.Regions[id];
                startPop[id] = r.Population;
                startLineage[id] = new Dictionary<string, double>(r.Lineage.Shares);
                startTech[id] = WarEngine.Var(r, CoreVariable.Technology);
                startFaith[id] = WarEngine.Var(r, CoreVariable.Faith);
            }

            var results = new List<(RegionState Region, double Pop, LineageComposition Lineage, double Tech, double Faith, double[]? Leanings)>();
            foreach (var id in touched)
            {
                var r = world.Regions[id];
                var remaining = startPop[id] - (outflow.TryGetValue(id, out var o) ? o : 0);
                var pop = remaining;
                var lineage = new SortedDictionary<string, double>(StringComparer.Ordinal);
                foreach (var kv in startLineage[id])
                {
                    lineage[kv.Key] = remaining * kv.Value;
                }

                var tech = remaining * startTech[id];
                var faith = remaining * startFaith[id];
                // regions are only written after this loop, so Leanings and OwnerCivId still hold start-of-tick values
                double[]? leanings = null;
                var ownLeanings = r.Leanings;
                if (diffusion && ownLeanings.Length == IdeologyAxes.Names.Length)
                {
                    leanings = new double[ownLeanings.Length];
                    for (var k = 0; k < leanings.Length; k++)
                    {
                        leanings[k] = remaining * ownLeanings[k];
                    }
                }

                if (inflows.TryGetValue(id, out var ins))
                {
                    foreach (var f in ins)
                    {
                        pop += f.Amount;
                        tech += f.Amount * startTech[f.Src];
                        faith += f.Amount * startFaith[f.Src];
                        if (leanings != null)
                        {
                            var src = world.Regions[f.Src];
                            var carries = src.OwnerCivId != null && src.OwnerCivId != r.OwnerCivId && src.Leanings.Length == leanings.Length;
                            var used = carries ? src.Leanings : ownLeanings;
                            for (var k = 0; k < leanings.Length; k++)
                            {
                                leanings[k] += f.Amount * used[k];
                            }
                        }

                        foreach (var kv in startLineage[f.Src])
                        {
                            lineage[kv.Key] = (lineage.TryGetValue(kv.Key, out var cur) ? cur : 0) + f.Amount * kv.Value;
                        }
                    }
                }

                if (!(pop > 0))
                {
                    continue;
                }

                if (leanings != null)
                {
                    for (var k = 0; k < leanings.Length; k++)
                    {
                        leanings[k] /= pop;
                    }
                }

                results.Add((r, pop, LineageComposition.Normalize(new Dictionary<string, double>(lineage)), tech / pop, faith / pop, leanings));
            }

            foreach (var res in results)
            {
                res.Region.Population = res.Pop;
                res.Region.Lineage = res.Lineage;
                res.Region.Variables[CoreVariable.Technology] = res.Tech;
                res.Region.Variables[CoreVariable.Faith] = res.Faith;
                if (res.Leanings != null)
                {
                    res.Region.Leanings = res.Leanings;
                }
            }

            Settle(world, options, inflows, rail);

            foreach (var f in flows)
            {
                world.LastMigrationFlows.Add((f.Src, f.Dst, f.Amount));
            }

            if (options.SocialRules)
            {
                var moved = new List<(string Src, string Dst, double Amount)>(flows.Count);
                foreach (var f in flows)
                {
                    moved.Add((f.Src, f.Dst, f.Amount));
                }

                Social.ResidentMigration.Follow(world, options, moved, startPop);
            }
        }

        private static void Settle(SimWorld world, SimOptions options, SortedDictionary<string, List<Flow>> inflows, RailData rail)
        {
            var cfg = options.Migration;
            foreach (var pair in inflows)
            {
                var dst = world.Regions[pair.Key];
                if (dst.OwnerCivId != null || world.OwnerOverrides.ContainsKey(dst.Id) || dst.Population < cfg.SettleThreshold)
                {
                    continue;
                }

                var byCiv = new SortedDictionary<string, double>(StringComparer.Ordinal);
                string? eventId = null;
                var best = "";
                foreach (var f in pair.Value)
                {
                    var civ = world.Regions[f.Src].OwnerCivId;
                    if (civ == null || world.Civ(civ) == null)
                    {
                        continue;
                    }

                    byCiv[civ] = (byCiv.TryGetValue(civ, out var s) ? s : 0) + f.Amount;
                }

                foreach (var kv in byCiv)
                {
                    if (kv.Value >= cfg.ClaimPopulationFraction * dst.Population && (best.Length == 0 || kv.Value > byCiv[best]))
                    {
                        best = kv.Key;
                    }
                }

                if (best.Length == 0 || RecentlySettled(world, cfg, dst.Id) || Wars.WarEngine.AtCellCap(world, options.War, rail, best))
                {
                    continue;
                }

                foreach (var f in pair.Value)
                {
                    if (world.Regions[f.Src].OwnerCivId == best && f.EventId != null)
                    {
                        eventId = f.EventId;
                        break;
                    }
                }

                var ev = new CausalEvent { Kind = "region.settled", Time = world.Year, RegionId = dst.Id, SummaryKey = "region.settled" };
                if (eventId != null)
                {
                    ev.CauseIds.Add(eventId);
                }

                ev.TopInputs.Add(new CausalInput { Name = "civ:" + best, Contribution = byCiv[best] });
                world.Causality.AppendNew("settle", ev);
                world.OwnerOverrides[dst.Id] = new OwnerOverride
                {
                    RegionId = dst.Id,
                    CivId = best,
                    Kind = OverrideKind.Settlement,
                    ConqueredYear = world.Year,
                    ConquestCausalId = ev.Id,
                };
                dst.OwnerCivId = best;
            }
        }

        private static bool RecentlySettled(SimWorld world, MigrationConfig cfg, string regionId)
        {
            var all = world.Causality.All;
            for (var i = all.Count - 1; i >= 0; i--)
            {
                var e = all[i];
                if (e.Time < world.Year - cfg.SettleCooldownYears)
                {
                    break;
                }

                if (e.Kind == "region.settled" && e.RegionId == regionId)
                {
                    return true;
                }
            }

            return false;
        }

    }
}
