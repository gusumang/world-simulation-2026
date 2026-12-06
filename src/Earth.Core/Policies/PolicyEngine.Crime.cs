using System;
using System.Collections.Generic;
using Earth.Contracts.World;
using Earth.Core.Leaders;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Policies
{
    public static partial class PolicyEngine
    {
        /// <summary>Population-weighted average crime of the regions; 0.5 when nobody lives there.</summary>
        public static double CrimeOf(SimWorld w, IReadOnlyList<string> regionIds)
        {
            double weighted = 0;
            double pop = 0;
            foreach (var id in regionIds)
            {
                var r = w.Regions[id];
                weighted += r.Population * r.Crime;
                pop += r.Population;
            }

            return pop > 0 ? weighted / pop : 0.5;
        }

        private static void StepCrime(SimWorld w, PolicyConfig cfg, double years)
        {
            foreach (var region in w.Regions.Values)
            {
                var civ = region.OwnerCivId == null ? null : w.Civ(region.OwnerCivId);
                if (civ == null)
                {
                    continue;
                }

                var strict = civ.Policies.Contains("crackdown");
                var rate = cfg.CrimeUnrest * (WarEngine.Var(region, CoreVariable.Unrest) - 0.5)
                    + cfg.CrimePrice * (WarEngine.Var(region, CoreVariable.FoodPrice) - 0.5)
                    + cfg.CrimeStability * (0.5 - WarEngine.Var(region, CoreVariable.Stability));
                var crime = region.Crime;
                for (var left = years; left > 0; left -= 1)
                {
                    var h = Math.Min(1, left);
                    crime += h * (rate + cfg.CrimeRevert * (0.5 - crime) - (strict ? cfg.CrackdownCrime : 0));
                    crime = LeaderEngine.Clamp01(crime);
                }

                region.Crime = crime;
            }
        }
    }
}
