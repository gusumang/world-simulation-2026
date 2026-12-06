using System;
using System.Collections.Generic;
using Earth.Contracts.Interventions;
using Earth.Contracts.World;

namespace Earth.Contracts.Providers
{
    /// <summary>
    /// Every provider result goes through here, whether it came from rules, a neural network or an AI,
    /// so no provider can push the world outside the engine's limits.
    /// </summary>
    public static class ProviderGuard
    {
        /// <summary>
        /// Clamps each pressure and also the combined effect: pressures on the same (variable, region, civ)
        /// combine multiplicatively against the original value, and the running total may not fall below
        /// 1 - MaxLossFraction (extinction-class interventions may reach 0). A later loss that would breach
        /// the floor is reduced so the total lands exactly on it.
        /// </summary>
        public static List<Pressure> ClampAll(IEnumerable<Pressure> raw, InterventionDef def, ClampPolicy policy)
        {
            var floorFactor = def.ExtinctionClass ? 0.0 : 1.0 - policy.MaxLossFraction;
            var factors = new Dictionary<(CoreVariable, string?, string?), double>();
            var result = new List<Pressure>();

            foreach (var p in raw)
            {
                var clamped = PressureGuard.Clamp(p, def, policy);
                var key = (clamped.Variable, clamped.RegionId, clamped.CivId);
                if (!factors.TryGetValue(key, out var factor))
                {
                    factor = 1.0;
                }

                var next = factor * (1.0 + clamped.Delta);
                if (clamped.Delta < 0 && next < floorFactor)
                {
                    clamped.Delta = factor > floorFactor ? floorFactor / factor - 1.0 : 0.0;
                    next = factor * (1.0 + clamped.Delta);
                }

                factors[key] = next;
                result.Add(clamped);
            }

            return result;
        }

        public static Decision EnsureValid(Decision d, DecisionContext ctx)
        {
            if (ctx.InputNames.Length != ctx.Inputs.Length)
            {
                throw new ContractException("ProviderGuard", "person '" + ctx.PersonId + "': " + ctx.InputNames.Length + " input names but " + ctx.Inputs.Length + " input values");
            }

            if (Array.IndexOf(ctx.Options, d.Chosen) < 0)
            {
                throw new ContractException("ProviderGuard", "person '" + ctx.PersonId + "': chosen action " + d.Chosen + " is not among the offered options");
            }

            foreach (var input in d.TopInputs)
            {
                if (Array.IndexOf(ctx.InputNames, input.Name) < 0)
                {
                    throw new ContractException("ProviderGuard", "person '" + ctx.PersonId + "': decision names unknown input '" + input.Name + "'");
                }

                if (double.IsNaN(input.Contribution) || double.IsInfinity(input.Contribution))
                {
                    throw new ContractException("ProviderGuard", "person '" + ctx.PersonId + "': contribution of input '" + input.Name + "' must be a finite number, got " + input.Contribution);
                }
            }

            return d;
        }
    }
}
