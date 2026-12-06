using System;
using System.Collections.Generic;
using Earth.Contracts.World;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Policies
{
    /// <summary>
    /// Policies (plan 4e-2): crime moves with unrest, price and stability, civs turn policies on and off by conditions,
    /// and the policies in force push regional variables and tilt war and migration scores.
    /// </summary>
    public static partial class PolicyEngine
    {
        public static readonly PolicyConfig Fixed = new PolicyConfig();

        public static void Tick(SimWorld w, SimOptions o, double years)
        {
            if (!(o.Policies && o.Traits) || years <= 0)
            {
                return;
            }

            StepCrime(w, o.PolicyRules, years);
            ReviewAll(w, o, years);
        }

        /// <summary>Adds the yearly pushes of crime and of the policies in force (indexed by (int)CoreVariable).</summary>
        public static void AddPushes(SimWorld w, PolicyConfig cfg, Dictionary<string, double[]> pushes)
        {
            PolicyEffects.AddPushes(w, cfg, pushes);
            foreach (var region in w.Regions.Values)
            {
                if (region.Crime == 0.5)
                {
                    continue;
                }

                var push = PolicyEffects.PushFor(pushes, region.Id);
                push[(int)CoreVariable.Stability] -= cfg.CrimeToStability * (region.Crime - 0.5);
            }
        }
    }
}
