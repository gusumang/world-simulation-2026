namespace Earth.Core.Uprisings
{
    /// <summary>All numbers of the uprising rules (plan 4e-4a). Drafts, tuned by the uprisings bench.</summary>
    public sealed class UprisingConfig
    {
        /// <summary>Yearly start rate at full pressure.</summary>
        public double StartRate { get; set; } = 0.2;

        /// <summary>Start rate is scaled by (DemocracyBase − participation): democracies rise less.</summary>
        public double DemocracyBase { get; set; } = 1.2;

        public double StartStrength { get; set; } = 0.2;

        /// <summary>How much the gap between rebel leanings and the official ideologies adds to rebel support.</summary>
        public double IdeaWeight { get; set; } = 0.5;

        /// <summary>Yearly strength change per unit of (support − hold).</summary>
        public double Momentum { get; set; } = 0.5;

        /// <summary>Standard deviation of the yearly strength noise.</summary>
        public double Noise { get; set; } = 0.1;

        /// <summary>An uprising still undecided after this many years fades.</summary>
        public double MaxYears { get; set; } = 10;

        public double CostStability { get; set; } = 0.05;

        public double CostFood { get; set; } = 0.03;

        public double CostTrade { get; set; } = 0.03;

        /// <summary>Yearly legitimacy loss while an uprising runs.</summary>
        public double LegitimacyDrain { get; set; } = 0.02;

        public double CrushLegitimacy { get; set; } = 0.05;

        public double CrushUnrest { get; set; } = 0.1;

        public double CrushStability { get; set; } = 0.05;

        /// <summary>Years a revolution keeps inspiring its neighbours.</summary>
        public double WaveYears { get; set; } = 20;

        /// <summary>Leaning distance to the wave ideology at which the wave stops reaching a civ.</summary>
        public double WaveReach { get; set; } = 0.4;

        public double WavePressure { get; set; } = 0.3;

        /// <summary>Wave pressure needs unrest above this.</summary>
        public double WaveUnrestFloor { get; set; } = 0.3;

        /// <summary>How far a wave-started uprising pulls its regions toward the wave ideology.</summary>
        public double WaveLeaning { get; set; } = 0.1;

        /// <summary>Strength the rebellion_coup intervention adds per unit of intervention strength.</summary>
        public double InterventionStrength { get; set; } = 0.3;
    }
}
