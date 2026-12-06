using System.Collections.Generic;
using Earth.Contracts.World;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Civilization
{
    /// <summary>
    /// Catch-up: a region far behind closes part of the gap to its target each year. The target is the higher of
    /// (a known foreign neighbour − <see cref="StageConfig.CatchUpMinGap"/>) for civ regions and (the year gate −
    /// <see cref="StageConfig.MaxGapToFrontier"/>) for every region, so small differences stay but no civ — even an
    /// isolated one — falls more than two stages behind the world's best. Never lifts a region past its target.
    /// </summary>
    public static class CatchUpEngine
    {
        public static void Tick(SimWorld world, SimOptions options, double years)
        {
            var cfg = options.Stages;
            if (cfg.CatchUpPerYear <= 0 || years <= 0)
            {
                return;
            }

            var adjacency = options.EffectiveAdjacency(world);
            var frontier = options.Layers.TechnologyFrontier(world.Year);
            var floor = double.IsNaN(frontier) ? 0 : frontier - cfg.MaxGapToFrontier;
            var share = System.Math.Min(1, cfg.CatchUpPerYear * years);

            // Read every gap first, then apply, so the result does not depend on region order.
            var lifts = new List<(RegionState Region, double Lift)>();
            foreach (var region in world.Regions.Values)
            {
                var tech = WarEngine.Var(region, CoreVariable.Technology);
                var best = floor - tech;
                if (region.OwnerCivId != null && adjacency != null)
                {
                    foreach (var id in adjacency.NeighborsOf(region.Id))
                    {
                        var other = world.Regions[id];
                        if (other.OwnerCivId != null && other.OwnerCivId != region.OwnerCivId)
                        {
                            best = System.Math.Max(best, WarEngine.Var(other, CoreVariable.Technology) - cfg.CatchUpMinGap - tech);
                        }
                    }
                }

                if (best > 0)
                {
                    lifts.Add((region, best * share));
                }
            }

            foreach (var (region, lift) in lifts)
            {
                region.Variables[CoreVariable.Technology] = WarEngine.Var(region, CoreVariable.Technology) + lift;
            }
        }
    }
}
