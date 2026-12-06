using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.World;
using Earth.Core.Diplomacy;
using Earth.Core.Engine;
using Earth.Core.World;

namespace Earth.Core.Wars
{
    public sealed class WarScore
    {
        public double Total { get; set; }

        public WarCause Main { get; set; }

        public List<CausalInput> Inputs { get; set; } = new List<CausalInput>();
    }

    /// <summary>Regions and strength per owner, built once so a pass over many civilization pairs does not rescan the world for each.</summary>
    internal sealed class OwnerIndex
    {
        private static readonly ClimateConfig Geography = new ClimateConfig();
        private static readonly List<string> None = new List<string>();
        private readonly SimWorld _world;
        private readonly Dictionary<string, List<string>> _regions = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> _strength = new Dictionary<string, double>(StringComparer.Ordinal);

        public OwnerIndex(SimWorld world)
        {
            _world = world;
            foreach (var region in world.Regions.Values)
            {
                if (region.OwnerCivId != null)
                {
                    if (!_regions.TryGetValue(region.OwnerCivId, out var list))
                    {
                        list = new List<string>();
                        _regions[region.OwnerCivId] = list;
                    }

                    list.Add(region.Id);
                }
            }
        }

        public IReadOnlyList<string> RegionsOf(string civId)
        {
            return _regions.TryGetValue(civId, out var list) ? list : None;
        }

        public double Strength(string civId)
        {
            if (!_strength.TryGetValue(civId, out var total))
            {
                total = StrengthOf(_world, civId, RegionsOf(civId));
                _strength[civId] = total;
            }

            return total;
        }

        /// <summary>The strength formula over the given regions of the civ (see <see cref="WarEngine.Strength"/>).</summary>
        public static double StrengthOf(SimWorld world, string civId, IReadOnlyList<string> regionIds)
        {
            double total = 0;
            foreach (var id in regionIds)
            {
                var region = world.Regions[id];
                total += region.Population * WarEngine.Var(region, CoreVariable.Military) * (0.5 + WarEngine.Var(region, CoreVariable.Technology))
                    * ClimateEngine.MetalFactor(region, Geography);
            }

            return total * (Civilization.TraitEngine.StrengthFactor(world.Civ(civId), Civilization.TraitEngine.Fixed) * Dynasties.DynastyEffects.StrengthFactor(world, civId));
        }
    }

    /// <summary>Wars between civilizations: why they start, how they spread, how they go and how they end (design §11).</summary>
    public static partial class WarEngine
    {
        public static IReadOnlyList<string> RegionsOf(SimWorld world, string civId)
        {
            var result = new List<string>();
            foreach (var region in world.Regions.Values)
            {
                if (region.OwnerCivId == civId)
                {
                    result.Add(region.Id);
                }
            }

            return result;
        }

        /// <summary>Population x Military x (0.5 + Technology) x metal factor, summed over the regions the civilization owns.</summary>
        public static double Strength(SimWorld world, string civId)
        {
            return OwnerIndex.StrengthOf(world, civId, RegionsOf(world, civId));
        }

        /// <summary>How much the attacker wants war with the defender: scarcity, greed, religion and revenge, damped by friendship and trade.</summary>
        public static WarScore ScoreFor(SimWorld world, WarConfig cfg, DiplomacyConfig dip, string attackerId, string defenderId)
        {
            return ScoreFor(world, new OwnerIndex(world), cfg, dip, attackerId, defenderId);
        }

        internal static WarScore ScoreFor(SimWorld world, OwnerIndex owners, WarConfig cfg, DiplomacyConfig dip, string attackerId, string defenderId)
        {
            var score = new WarScore();
            var mine = owners.RegionsOf(attackerId);
            var theirs = owners.RegionsOf(defenderId);
            if (mine.Count == 0 || theirs.Count == 0)
            {
                return score;
            }

            var scarcity = Math.Max(0, 0.5 - Average(world, mine, CoreVariable.Food)) * cfg.ScarcityWeight;

            var sa = owners.Strength(attackerId);
            var sd = owners.Strength(defenderId);
            double greed = 0;
            if (sa > 0)
            {
                var ratio = sd > 0 ? sa / sd : double.PositiveInfinity;
                if (ratio >= cfg.GreedMinRatio)
                {
                    greed = Math.Min(ratio - 1, 2) * cfg.GreedWeight;
                }
            }

            var attacker = world.Civ(attackerId);
            var religion = Math.Abs(Average(world, mine, CoreVariable.Faith) - Average(world, theirs, CoreVariable.Faith)) * cfg.ReligionWeight
                * Civilization.TraitEngine.ReligionFactor(attacker);
            var axes = DiplomacyEngine.Axes(world, dip, attackerId, defenderId);
            var revenge = axes.Grudge * cfg.RevengeWeight * Civilization.TraitEngine.RevengeFactor(attacker);

            var factors = new[] { scarcity, greed, religion, revenge };
            var names = new[] { "Scarcity", "Greed", "Religion", "Revenge" };
            var best = 0;
            double sum = 0;
            for (var i = 0; i < factors.Length; i++)
            {
                score.Inputs.Add(new CausalInput { Name = names[i], Contribution = factors[i] });
                sum += factors[i];
                if (factors[i] > factors[best])
                {
                    best = i;
                }
            }

            score.Main = (WarCause)best;
            var opinion = Math.Max(0, Math.Min(1, DiplomacyEngine.Opinion(world, dip, attackerId, defenderId) + Ideology.IdeologyEngine.Affinity(attacker, world.Civ(defenderId))));
            score.Total = sum * (1 - opinion) * (1 - axes.Dependence) * Civilization.TraitEngine.WarScoreFactor(attacker, Civilization.TraitEngine.Fixed) * Policies.PolicyEffects.WarFactor(attacker);
            return score;
        }

        internal static double Var(RegionState region, CoreVariable v)
        {
            return region.Variables.TryGetValue(v, out var x) ? x : 0.5;
        }

        /// <summary>Population-weighted average of a variable; 0.5 (neutral) when nobody lives there.</summary>
        internal static double Average(SimWorld world, IReadOnlyList<string> regionIds, CoreVariable v)
        {
            double weighted = 0;
            double pop = 0;
            foreach (var id in regionIds)
            {
                var r = world.Regions[id];
                weighted += r.Population * Var(r, v);
                pop += r.Population;
            }

            return pop > 0 ? weighted / pop : 0.5;
        }
    }
}
