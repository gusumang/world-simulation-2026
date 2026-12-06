using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Core.Diplomacy;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Causality
{
    /// <summary>
    /// Drops the two kinds of causal events that pile up by the million and that no engine reads once they are old:
    /// migration flows past <see cref="Migration.MigrationConfig.FlowEventKeepYears"/> and trade deals no relation record
    /// holds any more. The cause chain ends there; the simulation itself is unchanged.
    /// </summary>
    public static class CausalPruner
    {
        public const int EveryTicks = 100;

        public static int Prune(SimWorld world, SimOptions options)
        {
            var heldDeals = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in world.Relations.Values)
            {
                foreach (var r in pair.Records)
                {
                    if (r.Kind == RelationEventKind.TradeDeal)
                    {
                        heldDeals.Add(r.CausalId);
                    }
                }
            }

            var flowsFrom = world.Year - options.Migration.FlowEventKeepYears;
            return world.Causality.RemoveWhere(e =>
                (e.Kind == "migration.flow" && e.Time < flowsFrom) || (e.Kind == "relation.tradedeal" && !heldDeals.Contains(e.Id)));
        }

        /// <summary>The kinds <see cref="Prune"/> may drop (when old or unheld); keep it in step with Prune.</summary>
        internal static bool Prunable(CausalEvent e)
        {
            return e.Kind == "migration.flow" || e.Kind == "relation.tradedeal";
        }
    }
}
