using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.World;
using Earth.Core.Migration;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Leaders
{
    public static partial class LeaderEngine
    {
        public const string EncourageKind = "leader.encourage_migration";

        /// <summary>Per owned region: maybe push migration out, and give held regions an order for their residents.</summary>
        internal static void TickRegions(SimWorld world, SimOptions options, WorldAdjacency adjacency, long index)
        {
            if (options.LeaderMigrationProvider == null && options.LeaderOrderProvider == null)
            {
                return;
            }

            foreach (var region in world.Regions.Values)
            {
                var civ = region.OwnerCivId == null ? null : world.Civ(region.OwnerCivId);
                if (civ != null)
                {
                    TickMigration(world, options, adjacency, index, region, civ);
                    TickOrder(world, options, adjacency, index, region, civ);
                }
            }
        }

        private static void TickMigration(SimWorld world, SimOptions options, WorldAdjacency adjacency, long index, RegionState region, CivState civ)
        {
            var provider = options.LeaderMigrationProvider;
            var neighbours = adjacency.NeighborsOf(region.Id);
            if (provider == null || neighbours.Count == 0 || region.Population <= options.Migration.MinPopulation || Cooling(world, options, region.Id))
            {
                return;
            }

            var nearby = neighbours.Select(world.Region).Where(n => n != null).ToList();
            var nFood = nearby.Sum(n => WarEngine.Var(n!, CoreVariable.Food));
            var nPop = nearby.Sum(n => n!.Population);
            var inputs = Join(
                new[]
                {
                    MigrationScore.Push(world, region, neighbours, options.Migration),
                    Clamp01(WarEngine.Var(region, CoreVariable.Food)),
                    Clamp01(WarEngine.Var(region, CoreVariable.Stability)),
                    Clamp01(nFood / neighbours.Count),
                    Clamp01(1 - nPop / (nPop + region.Population + 1e-9)),
                    AtWar(world, civ),
                    Clamp01(WarEngine.Var(region, CoreVariable.Unrest)),
                    Clamp01(WarEngine.Var(region, CoreVariable.FoodPrice)),
                },
                CivInputs(civ, MigrationCivInputs));
            inputs = Join(inputs, LeaderTraits.Of(world, civ.Id));
            var d = Decide(world, options, provider, LeaderDecisionKind.Migration, "leader-migration:" + index + ":" + region.Id, inputs, LeaderSpec.Outputs(LeaderDecisionKind.Migration));
            if (d.Chosen != "encourage_migration")
            {
                return;
            }

            var ev = new CausalEvent { Kind = EncourageKind, Time = world.Year, RegionId = region.Id, SummaryKey = EncourageKind };
            ev.TopInputs.AddRange(d.TopInputs);
            world.Causality.AppendNew("leader", ev);
            MigrationEngine.PushNow(world, options, new[] { region.Id }, options.Leader.EncourageStrength, new[] { ev.Id });
        }

        private static void TickOrder(SimWorld world, SimOptions options, WorldAdjacency adjacency, long index, RegionState region, CivState civ)
        {
            if (options.LeaderOrderProvider == null || !world.Holds.TryGetValue(region.Id, out var hold) || !hold.Active)
            {
                return;
            }

            var inputs = Join(
                new[]
                {
                    Clamp01(WarEngine.Var(region, CoreVariable.Food)),
                    Clamp01(WarEngine.Var(region, CoreVariable.Stability)),
                    AtWar(world, civ),
                    MigrationScore.Push(world, region, adjacency.NeighborsOf(region.Id), options.Migration),
                    Clamp01(WarEngine.Var(region, CoreVariable.Technology)),
                    Clamp01(WarEngine.Var(region, CoreVariable.Unrest)),
                    Clamp01(WarEngine.Var(region, CoreVariable.FoodPrice)),
                },
                CivInputs(civ, OrderCivInputs));
            inputs = Join(inputs, LeaderTraits.Of(world, civ.Id));
            var allowed = options.ResidentCatalog?.AvailableAt(civ.Stage);
            var offered = LeaderSpec.Outputs(LeaderDecisionKind.Order).Where(a => a == "none" || allowed == null || Array.IndexOf(allowed, a) >= 0).ToArray();
            var d = Decide(world, options, options.LeaderOrderProvider, LeaderDecisionKind.Order, "leader-order:" + index + ":" + region.Id, inputs, offered);
            hold.Order = d.Chosen == "none" ? "" : d.Chosen;
            hold.OrderStrength = options.Leader.OrderStrength * Civilization.TraitEngine.OrderFactor(civ);
        }

        private static double AtWar(SimWorld world, CivState civ)
        {
            return WarEngine.WarsOf(world, civ.Id).Count > 0 ? 1.0 : 0.0;
        }

        private static bool Cooling(SimWorld world, SimOptions options, string regionId)
        {
            var all = world.Causality.All;
            for (var i = all.Count - 1; i >= 0; i--)
            {
                var e = all[i];
                if (e.Time < world.Year - options.Leader.MigrationCooldownYears)
                {
                    break;
                }

                if (e.Kind == EncourageKind && e.RegionId == regionId)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
