namespace Earth.Contracts.Interventions
{
    /// <summary>Limits that stop any single intervention from breaking the world. Defaults are Claude's choices, adjustable.</summary>
    public sealed class ClampPolicy
    {
        /// <summary>
        /// A normal intervention can remove at most this share of a value in total (so humanity survives one hit).
        /// Pressures on the same variable and target combine multiplicatively against the original value.
        /// </summary>
        public double MaxLossFraction { get; set; } = 0.6;

        public double MaxGainFraction { get; set; } = 2.0;

        /// <summary>
        /// Effect multiplier while a historical event is in progress. Not applied anywhere yet; the engine (Plan 2)
        /// must apply it to the raw pressures BEFORE clamping, so the limits above still hold.
        /// </summary>
        public double ActiveEventMultiplier { get; set; } = 1.5;

        /// <summary>The limits are adjustable, so they are checked: a bad value must not disable the safety net.</summary>
        public void Validate()
        {
            if (double.IsNaN(MaxLossFraction) || MaxLossFraction < 0 || MaxLossFraction >= 1)
            {
                throw new ContractException("ClampPolicy", "MaxLossFraction must be >= 0 and < 1, got " + MaxLossFraction);
            }

            if (double.IsNaN(MaxGainFraction) || MaxGainFraction < 0)
            {
                throw new ContractException("ClampPolicy", "MaxGainFraction must be >= 0, got " + MaxGainFraction);
            }

            if (double.IsNaN(ActiveEventMultiplier) || ActiveEventMultiplier < 1)
            {
                throw new ContractException("ClampPolicy", "ActiveEventMultiplier must be >= 1, got " + ActiveEventMultiplier);
            }
        }
    }
}
