using System.Collections.Generic;
using Earth.Contracts.Rail;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Wars
{
    public static partial class WarEngine
    {
        /// <summary>One world tick of war. Returns the wars that were declared this tick.</summary>
        public static List<War> Tick(SimWorld world, SimOptions options, RailData rail, double years)
        {
            var adjacency = options.EffectiveAdjacency(world);
            var started = options.LeaderAI
                ? Leaders.LeaderEngine.Tick(world, options, years)
                : DeclareAutonomous(world, options.War, options.Diplomacy, adjacency, years);
            SpreadWars(world, options.War, options.Diplomacy, adjacency, years);
            Progress(world, options.War, options.Diplomacy, rail, adjacency, years, options.Climate ? options.ClimateRules : null, options.TraitRules, options.Dynasties ? options : null, options.Policies && options.Traits);
            Reclaim(world, options.War, options.Diplomacy, rail, options.HistoryFidelity, years);
            if (options.EmergentCivs)
            {
                Absorb(world, options.War, rail, adjacency, years);
                Return(world, options.War, rail, options.HistoryFidelity, years);
            }
            return started;
        }
    }
}
