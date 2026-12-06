using System;
using System.Collections.Generic;
using Earth.Contracts.World;
using Earth.Core.Diplomacy;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Migration
{
    /// <summary>How strongly people want to leave a region and how attractive each neighbour is.</summary>
    public static class MigrationScore
    {
        /// <summary>Push out of <paramref name="region"/> in [0,1]: food shortage, instability and crowding.</summary>
        public static double Push(SimWorld world, RegionState region, IReadOnlyList<string> neighbours, MigrationConfig cfg)
        {
            var food = WarEngine.Var(region, CoreVariable.Food);
            var stability = WarEngine.Var(region, CoreVariable.Stability);
            var unrest = WarEngine.Var(region, CoreVariable.Unrest);
            double sum = 0;
            var n = 0;
            foreach (var id in neighbours)
            {
                var other = world.Region(id);
                if (other != null)
                {
                    sum += other.Population;
                    n++;
                }
            }

            var crowd = 0.0;
            if (n > 0 && region.Population > 0)
            {
                var mean = sum / n;
                crowd = region.Population > mean ? (region.Population - mean) / (region.Population + mean) : 0;
            }

            var push = cfg.PushFood * Math.Max(0, 0.5 - food) * 2 + cfg.PushStability * Math.Max(0, 0.5 - stability) * 2 + cfg.PushUnrest * Math.Max(0, unrest - 0.5) * 2 + cfg.PushCrowd * crowd;
            return Clamp01(push);
        }

        /// <summary>How attractive <paramref name="to"/> is for people leaving <paramref name="from"/>. 0 when they would be turned away.</summary>
        public static double Pull(SimWorld world, SimOptions options, RegionState from, RegionState to)
        {
            if (Turned(world, options, from.OwnerCivId, to.OwnerCivId))
            {
                return 0;
            }

            var foreign = from.OwnerCivId != null && to.OwnerCivId != null && from.OwnerCivId != to.OwnerCivId;
            var receiver = foreign ? world.Civ(to.OwnerCivId!) : null;
            if (Policies.PolicyEffects.RefusesRefugees(receiver))
            {
                return 0;
            }

            var cfg = options.Migration;
            var quality = Quality(to) - Quality(from);
            var total = from.Population + to.Population;
            var emptier = total > 0 ? (from.Population - to.Population) / total : 0;
            var pull = Math.Max(0, cfg.PullQuality * quality) + Math.Max(0, cfg.PullDensity * emptier);
            var welcome = Policies.PolicyEffects.Welcome(receiver);
            if (welcome > 0)
            {
                pull += welcome;
            }

            return pull;
        }

        /// <summary>True when migrants of civilization <paramref name="fromCiv"/> are not let into land of <paramref name="toCiv"/>.</summary>
        public static bool Turned(SimWorld world, SimOptions options, string? fromCiv, string? toCiv)
        {
            if (fromCiv == null || toCiv == null || fromCiv == toCiv)
            {
                return false;
            }

            return WarEngine.AtWar(world, fromCiv, toCiv)
                || DiplomacyEngine.Opinion(world, options.Diplomacy, toCiv, fromCiv) <= options.Migration.HostileOpinion;
        }

        private static double Quality(RegionState r)
        {
            return (WarEngine.Var(r, CoreVariable.Food) + WarEngine.Var(r, CoreVariable.Stability)) / 2;
        }

        private static double Clamp01(double x)
        {
            return double.IsNaN(x) ? 0 : Math.Max(0, Math.Min(1, x));
        }
    }
}
