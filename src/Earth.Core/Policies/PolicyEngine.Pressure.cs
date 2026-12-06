using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.World;
using Earth.Core.Leaders;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Policies
{
    public static partial class PolicyEngine
    {
        public static bool AtWar(SimWorld w, string civId)
        {
            return w.Wars.Values.Any(war => war.AttackerSide.Contains(civId) || war.DefenderSide.Contains(civId));
        }

        /// <summary>A war ended: the principals that did not lose it are owed peace-first, the loser loses any claim from an earlier win. A civ with no land left is skipped.</summary>
        public static void OnWarEnded(SimWorld w, War war, string? loser)
        {
            if (loser != null)
            {
                w.PolicyMemory.PeaceOwed.Remove(loser);
            }

            foreach (var id in new[] { war.AttackerId, war.DefenderId })
            {
                if (id != loser && WarEngine.RegionsOf(w, id).Count > 0)
                {
                    w.PolicyMemory.PeaceOwed[id] = w.Year;
                }
            }
        }

        /// <summary>How much the civ's conditions call for the policy, in [0,1]. Display policies and unknown ids never do.</summary>
        public static double Desire(SimWorld w, PolicyConfig cfg, CivState civ, IReadOnlyList<string> own, string policyId)
        {
            var def = cfg.Catalog.ById(policyId);
            if (def == null || def.Display)
            {
                return 0;
            }

            var atWar = AtWar(w, civ.Id);
            var peaceOwed = w.PolicyMemory.PeaceOwed.TryGetValue(civ.Id, out var since) && w.Year - since < cfg.PeaceYears;
            double Avg(CoreVariable v) => WarEngine.Average(w, own, v);
            switch (policyId)
            {
                case "mobilization":
                    return atWar ? 1 : 0;
                case "peace_first":
                    return !atWar && peaceOwed ? 1 : 0;
                case "conscription":
                    if (!atWar && Avg(CoreVariable.Unrest) > cfg.UnrestHigh)
                    {
                        return 0;
                    }

                    return Math.Max(atWar || peaceOwed ? 0.6 : 0, LeaderEngine.Clamp01((cfg.MilitaryLow - Avg(CoreVariable.Military)) / cfg.MilitaryLow));
                case "protectionism":
                    return Excess(Avg(CoreVariable.FoodPrice));
                case "free_trade":
                    return !atWar && Avg(CoreVariable.Stability) >= 0.5 ? Excess(Avg(CoreVariable.Trade)) : 0;
                case "refugee_refusal":
                    return LeaderEngine.Clamp01(2 * (Avg(CoreVariable.Population) - Avg(CoreVariable.Food)));
                case "refugee_welcome":
                    return LeaderEngine.Clamp01(2 * (Avg(CoreVariable.Food) - Avg(CoreVariable.Population)));
                case "ration_relief":
                    return Math.Max(Excess(Avg(CoreVariable.FoodPrice)), Excess(Avg(CoreVariable.Unrest)));
                case "crackdown":
                    var crime = CrimeOf(w, own);
                    return crime > 0.5 && w.PolicyMemory.CrimeMarks.TryGetValue(civ.Id, out var mark) && crime - mark.Value >= cfg.CrimeRiseMin ? Excess(crime) : 0;
                case "censorship":
                    var factions = Factions.FactionEngine.Of(w, civ.Id);
                    return factions == null ? 0 : Math.Max(Excess(Avg(CoreVariable.Unrest)), factions.Threat);
                default:
                    return 0;
            }
        }

        /// <summary>How far above neutral (0.5) a level is, stretched to [0,1].</summary>
        internal static double Excess(double level)
        {
            return LeaderEngine.Clamp01(2 * (level - 0.5));
        }
    }
}
