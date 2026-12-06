namespace Earth.Contracts.Interventions
{
    public static class PressureGuard
    {
        /// <summary>
        /// Clamps a pressure to the policy. Gains are capped at MaxGainFraction; losses at -MaxLossFraction,
        /// except extinction-class interventions, which may go down to -1 (everything).
        /// </summary>
        public static Pressure Clamp(Pressure p, InterventionDef def, ClampPolicy policy)
        {
            policy.Validate();

            if (double.IsNaN(p.Delta) || double.IsInfinity(p.Delta))
            {
                throw new ContractException("PressureGuard", "pressure on " + p.Variable + " has a non-finite delta (" + p.Delta + ") from intervention '" + def.Id + "'");
            }

            var delta = p.Delta;
            if (delta > policy.MaxGainFraction)
            {
                delta = policy.MaxGainFraction;
            }

            var lossFloor = def.ExtinctionClass ? -1.0 : -policy.MaxLossFraction;
            if (delta < lossFloor)
            {
                delta = lossFloor;
            }

            return new Pressure
            {
                Variable = p.Variable,
                RegionId = p.RegionId,
                CivId = p.CivId,
                Delta = delta,
            };
        }
    }
}
