using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Contracts.Interventions;
using Earth.Contracts.Providers;
using Earth.Core.Engine;
using Earth.Core.World;

namespace Earth.Core.Interventions
{
    public sealed class InterventionResult
    {
        public string CausalEventId { get; set; } = "";

        public List<Pressure> Applied { get; set; } = new List<Pressure>();
    }

    /// <summary>
    /// interpret -> amplify (during a historical event) -> clamp -> apply -> record the cause.
    /// The amplification is applied BEFORE clamping so the survival limits always hold.
    /// </summary>
    public static class InterventionEngine
    {
        private const string Path = "InterventionEngine";

        public static InterventionResult Apply(
            SimWorld world,
            Intervention i,
            InterventionDef def,
            IInterventionInterpreter interpreter,
            ClampPolicy policy,
            LayerConfig layers,
            string? activeCausalEventId = null)
        {
            ValidateStrength(i);
            if (activeCausalEventId != null && world.Causality.Get(activeCausalEventId) == null)
            {
                throw new ContractException(Path, "active causal event '" + activeCausalEventId + "' does not exist");
            }

            var raw = interpreter.Interpret(i, def, world);
            var scaled = new List<Pressure>();
            foreach (var p in raw)
            {
                scaled.Add(new Pressure
                {
                    Variable = p.Variable,
                    RegionId = p.RegionId,
                    CivId = p.CivId,
                    Delta = i.DuringHistoricalEvent ? p.Delta * policy.ActiveEventMultiplier : p.Delta,
                });
            }

            var clamped = ProviderGuard.ClampAll(scaled, def, policy);
            PressureApplier.Apply(world, clamped, layers);

            var logged = new CausalEvent
            {
                Id = world.Causality.NextId("intervention"),
                Kind = "intervention",
                Time = world.Year,
                RegionId = i.Target == TargetKind.Region ? i.TargetId : null,
                SummaryKey = "intervention." + def.Id,
            };
            if (activeCausalEventId != null)
            {
                logged.CauseIds.Add(activeCausalEventId);
            }

            world.Causality.Append(logged);
            return new InterventionResult { CausalEventId = logged.Id, Applied = clamped };
        }

        internal static void ValidateStrength(Intervention i)
        {
            if (double.IsNaN(i.Strength) || i.Strength < 0 || i.Strength > 1)
            {
                throw new ContractException(Path, "strength of '" + i.DefId + "' must be between 0 and 1, got " + i.Strength);
            }
        }
    }
}
