using System;
using System.Collections.Generic;
using Earth.Contracts.Rail;
using Earth.Contracts.World;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Interventions
{
    /// <summary>
    /// Applies lasting intervention effects each tick (design 2026-12-01 §6-2). An effect contributes only for the
    /// years its window overlaps the tick, spread evenly over the tick, so the total does not depend on tick length.
    /// </summary>
    public static class ActiveEffectEngine
    {
        private static readonly int VariableCount = Enum.GetValues(typeof(CoreVariable)).Length;

        public static void AddPushes(SimWorld world, double from, double years, Dictionary<string, double[]> pushes, Dictionary<string, double> populationRates)
        {
            if (years <= 0)
            {
                return;
            }

            foreach (var e in world.ActiveEffects)
            {
                var overlap = Math.Min(from + years, e.EndYear) - Math.Max(from, e.StartYear);
                if (overlap <= 0)
                {
                    continue;
                }

                var perYear = e.PerYear * overlap / years;
                var isRate = e.Kind == ActiveEffect.PopulationRate;
                if (!isRate && e.Variable == null)
                {
                    continue;
                }

                foreach (var region in e.RegionIds)
                {
                    if (isRate)
                    {
                        populationRates.TryGetValue(region, out var rate);
                        populationRates[region] = rate + perYear;
                        continue;
                    }

                    if (!pushes.TryGetValue(region, out var push))
                    {
                        push = new double[VariableCount];
                        pushes[region] = push;
                    }

                    push[(int)e.Variable!.Value] += perYear;
                }
            }
        }

        /// <summary>Removes the effects that are over by <paramref name="to"/>; one that ends a civ ends it now if it is still alive.</summary>
        public static void Finish(SimWorld world, SimOptions options, RailData rail, double to)
        {
            for (var k = 0; k < world.ActiveEffects.Count; k++)
            {
                var e = world.ActiveEffects[k];
                if (e.EndYear > to + 1e-9)
                {
                    continue;
                }

                world.ActiveEffects.RemoveAt(k--);
                if (e.EndCivId != null && world.Civ(e.EndCivId) != null)
                {
                    // The cause may have been pruned from the causal log during the effect's window.
                    var causes = world.Causality.Get(e.CauseId) != null ? new[] { e.CauseId } : new string[0];
                    Endings.EndingEngine.End(world, options, rail, e.EndCivId, EndMode.Displaced, true, causes);
                }
            }
        }
    }
}
