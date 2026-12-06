using System;
using System.Collections.Generic;
using Earth.Contracts.World;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Civilization
{
    public static partial class TraitEngine
    {
        private static readonly int VariableCount = Enum.GetValues(typeof(CoreVariable)).Length;

        /// <summary>1 - sum of squared lineage shares over the civ's population (0 = one lineage, no people or no regions).</summary>
        public static double Diversity(SimWorld world, string civId)
        {
            return Diversity(world, new OwnerIndex(world).RegionsOf(civId));
        }

        private static double Diversity(SimWorld world, IReadOnlyList<string> own)
        {
            var shares = new SortedDictionary<string, double>(StringComparer.Ordinal);
            double pop = 0;
            foreach (var id in own)
            {
                var r = world.Regions[id];
                pop += r.Population;
                foreach (var s in r.Lineage.Shares)
                {
                    shares[s.Key] = (shares.TryGetValue(s.Key, out var x) ? x : 0) + s.Value * r.Population;
                }
            }

            if (pop <= 0)
            {
                return 0;
            }

            double sq = 0;
            foreach (var v in shares.Values)
            {
                sq += (v / pop) * (v / pop);
            }

            return Math.Max(0, 1 - sq);
        }

        /// <summary>Yearly pushes on the region variables of civs with traits, indexed by (int)CoreVariable.</summary>
        public static Dictionary<string, double[]> Pushes(SimWorld world, TraitConfig cfg)
        {
            var result = new Dictionary<string, double[]>(StringComparer.Ordinal);
            OwnerIndex? owners = null;
            foreach (var civ in world.Civs.Values)
            {
                if (!Has(civ))
                {
                    continue;
                }

                owners ??= new OwnerIndex(world);
                var own = owners.RegionsOf(civ.Id);
                double maxPop = 0;
                foreach (var id in own)
                {
                    maxPop = Math.Max(maxPop, world.Regions[id].Population);
                }

                var diversity = Diversity(world, own);
                var p = civ.PoliticalSystem;
                var s = civ.Society;
                var t = cfg.StageTargets[(int)civ.Stage];
                var dA = civ.Economy.Agrarian - t.Agrarian;
                var dC = civ.Economy.Commerce - t.Commerce;
                var dI = civ.Economy.Industry - t.Industry;
                var mob = Math.Max(0, civ.Military.Mobilization - 0.5);
                foreach (var id in own)
                {
                    var r = world.Regions[id];
                    var periphery = maxPop > 0 ? 1 - r.Population / maxPop : 0;
                    var push = new double[VariableCount];
                    push[(int)CoreVariable.Stability] = cfg.LegitimacyStability * (p.Legitimacy - 0.5) + cfg.LawStability * (s.RuleOfLaw - t.RuleOfLaw);
                    push[(int)CoreVariable.Unrest] = -cfg.ParticipationUnrest * (p.Participation - 0.5)
                        + cfg.PeripheryUnrest * (p.Centralization - 0.5) * periphery
                        + cfg.HierarchyPriceUnrest * (s.Hierarchy - 0.5) * 2 * (WarEngine.Var(r, CoreVariable.FoodPrice) - 0.5)
                        + cfg.DiversityUnrest * diversity * Math.Max(0, 0.5 - s.Tolerance) * 2;
                    push[(int)CoreVariable.Food] = cfg.AgrarianFood * dA - cfg.MobilizationFood * mob;
                    push[(int)CoreVariable.Technology] = -cfg.HierarchyTech * (s.Hierarchy - 0.5) + cfg.IndustryTech * dI + cfg.DiversityTech * diversity;
                    push[(int)CoreVariable.FoodPrice] = cfg.CommercePrice * dC * (0.5 - WarEngine.Var(r, CoreVariable.Food));
                    result[r.Id] = push;
                }
            }

            return result;
        }

        /// <summary>Military strength factor: professionalism, mobilization, unusual industry; hierarchy mobilizes early societies.</summary>
        public static double StrengthFactor(CivState? civ, TraitConfig cfg)
        {
            if (!Has(civ))
            {
                return 1;
            }

            var m = civ!.Military;
            var f = (1 + cfg.ProfessionalStrength * (m.Professionalism - 0.5))
                * (1 + cfg.MobilizationStrength * (m.Mobilization - 0.5))
                * (1 + cfg.IndustryStrength * (civ.Economy.Industry - cfg.StageTargets[(int)civ.Stage].Industry));
            if (civ.Stage <= CivStage.Medieval)
            {
                f *= 1 + cfg.HierarchyStrength * (civ.Society.Hierarchy - 0.5);
            }

            return Math.Max(0, f);
        }

        /// <summary>How much an attacker's traits raise or damp its war score: expansionism up, participation and war trauma down.</summary>
        public static double WarScoreFactor(CivState? attacker, TraitConfig cfg)
        {
            if (!Has(attacker))
            {
                return 1;
            }

            return Math.Max(0, (1 + cfg.ExpansionWar * (attacker!.Outlook.Expansionism - 0.5))
                * (1 - cfg.ParticipationWar * (attacker.PoliticalSystem.Participation - 0.5))
                * (1 - cfg.TraumaWar * attacker.Memory.WarTrauma));
        }

        /// <summary>Intolerant attackers weigh religious difference more: 1.5 - tolerance.</summary>
        public static double ReligionFactor(CivState? attacker)
        {
            return Has(attacker) ? Math.Max(0, 1.5 - attacker!.Society.Tolerance) : 1;
        }

        /// <summary>Humiliation feeds revenge: 1 + humiliation.</summary>
        public static double RevengeFactor(CivState? attacker)
        {
            return Has(attacker) ? 1 + attacker!.Memory.Humiliation : 1;
        }

        /// <summary>1 + weight x (mean openness - 0.5); a civ without traits counts as 0.5.</summary>
        public static double OpennessFactor(CivState? a, CivState? b, double weight)
        {
            if (!Has(a) && !Has(b))
            {
                return 1;
            }

            var mean = ((Has(a) ? a!.Outlook.Openness : 0.5) + (Has(b) ? b!.Outlook.Openness : 0.5)) / 2;
            return Math.Max(0, 1 + weight * (mean - 0.5));
        }

        /// <summary>The largest <see cref="OpennessFactor"/> can be for a weight >= 0 (both civs fully open).</summary>
        public static double OpennessFactorMax(double weight)
        {
            return 1 + 0.5 * weight;
        }

        /// <summary>Trade gain factor of one side: unusual commerce, rule of law, and the mobilization burden.</summary>
        public static double TradeGainFactor(CivState? civ, TraitConfig cfg)
        {
            if (!Has(civ))
            {
                return 1;
            }

            return Math.Max(0, (1 + cfg.CommerceGain * (civ!.Economy.Commerce - cfg.StageTargets[(int)civ.Stage].Commerce))
                * (1 + cfg.LawGain * (civ.Society.RuleOfLaw - 0.5))
                * (1 - cfg.MobilizationGain * (civ.Military.Mobilization - 0.5)));
        }

        public static double ExploreFactor(CivState? owner, TraitConfig cfg)
        {
            return Has(owner) ? Math.Max(0, 1 + cfg.OpennessExplore * (owner!.Outlook.Openness - 0.5)) : 1;
        }

        /// <summary>How strongly a leader's region orders bind: 0.5 + centralization.</summary>
        public static double OrderFactor(CivState? civ)
        {
            return Has(civ) ? 0.5 + civ!.PoliticalSystem.Centralization : 1;
        }
    }
}
