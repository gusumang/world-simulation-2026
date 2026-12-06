namespace Earth.Core.Offices
{
    /// <summary>
    /// Numbers of the offices (docs/superpowers/specs/2026-11-28-historical-people-design.md §6-2). Rules that run where no options are at hand
    /// (the reshuffle on a new ruler, the army strength factor) read <see cref="OfficeEngine.Fixed"/>.
    /// </summary>
    public sealed class OfficeConfig
    {
        /// <summary>From this age a holder may retire and nobody is appointed.</summary>
        public double RetireAge { get; set; } = 70;

        public double RetireRatePerYear { get; set; } = 0.2;

        /// <summary>Chance that a new ruler replaces each holder. Read from <see cref="OfficeEngine.Fixed"/> (static path): setting it on SimOptions.OfficeRules has no effect.</summary>
        public double ReshuffleOnSuccession { get; set; } = 0.3;

        /// <summary>Weight of the generals' mean military in the army strength (the ruler has the rest). Read from <see cref="OfficeEngine.Fixed"/> (static path): setting it on SimOptions.OfficeRules has no effect.</summary>
        public double GeneralWeight { get; set; } = 0.6;

        /// <summary>Office pushes as a share of the ruler's coefficient.</summary>
        public double PushScale { get; set; } = 0.5;
    }
}
