namespace Earth.Core.Ideology
{
    /// <summary>Ideology tuning (plan 4e-1). Values are design drafts; tunable.</summary>
    public sealed class IdeologyConfig
    {
        public IdeologyCatalog Catalog { get; set; } = IdeologyCatalog.Default();

        public double ClassifyMaxDistance { get; set; } = 0.25;

        public double RegionGenerationYears { get; set; } = 25;

        /// <summary>Per year and per unrest above 0.5: participation up, hierarchy down.</summary>
        public double UnrestParticipation { get; set; } = 0.01;

        public double MismatchFree { get; set; } = 0.15;

        public double MismatchUnrest { get; set; } = 0.04;

        public double IdeologyCategoryWeight { get; set; } = 2;

        public double MismatchLegitimacy { get; set; } = 0.3;

        /// <summary>Index = (int)CivStage.</summary>
        public double[] StateControlStage { get; set; } = { 0.3, 0.5, 0.5, 0.4, 0.4, 0.4 };

        public double StateControlTrade { get; set; } = 0.1;

        public double StateControlCrisis { get; set; } = 0.1;

        public double ControlTrade { get; set; } = 0.02;

        public double ControlStability { get; set; } = 0.01;

        public double ControlTech { get; set; } = 0.01;

        public double LeaderTilt { get; set; } = 0.2;

        public double PersonRegionPull { get; set; } = 0.3;

        public double PersonNoise { get; set; } = 0.08;

        public double YouthDriftPerYear { get; set; } = 0.05;

        public double PlotterDistance { get; set; } = 1.0;

        public double RivalryWeight { get; set; } = 0.3;

        public double RivalryNeutral { get; set; } = 0.3;

        public double InspireStep { get; set; } = 0.4;

        public double SeedYears { get; set; } = 20;

        public double SeedPullPerYear { get; set; } = 0.05;

        public double RevolutionStep { get; set; } = 0.3;
    }
}
