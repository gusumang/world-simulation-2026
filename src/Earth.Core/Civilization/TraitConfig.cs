namespace Earth.Core.Civilization
{
    /// <summary>What a civilization stage expects of its society and economy (the drift targets).</summary>
    public sealed class StageTraitTarget
    {
        public double Hierarchy { get; set; }

        public double RuleOfLaw { get; set; }

        public double Tolerance { get; set; }

        public double Agrarian { get; set; }

        public double Commerce { get; set; }

        public double Industry { get; set; }
    }

    /// <summary>Civilization trait tuning (plan 4f-3b). Values are Claude's design drafts; tunable.</summary>
    public sealed class TraitConfig
    {
        public CivForms Forms { get; set; } = CivForms.Default();

        /// <summary>Index = (int)CivStage.</summary>
        public StageTraitTarget[] StageTargets { get; set; } =
        {
            T(0.30, 0.20, 0.50, 0.90, 0.10, 0.00),
            T(0.75, 0.35, 0.35, 0.75, 0.20, 0.05),
            T(0.70, 0.45, 0.40, 0.60, 0.30, 0.10),
            T(0.55, 0.60, 0.50, 0.40, 0.30, 0.30),
            T(0.40, 0.70, 0.65, 0.15, 0.50, 0.35),
            T(0.30, 0.75, 0.70, 0.05, 0.60, 0.35),
        };

        // Start values and drift
        public double DriftPerYear { get; set; } = 0.02;

        public double OutlookDriftPerYear { get; set; } = 0.01;

        public double FormSpread { get; set; } = 0.15;

        public double SocietySpread { get; set; } = 0.1;

        public double OutlookSpread { get; set; } = 0.2;

        public double InitialLegitimacy { get; set; } = 0.6;

        public double LegitimacyProsperity { get; set; } = 0.3;

        public double LegitimacyUnrest { get; set; } = 0.3;

        public double WarMobilization { get; set; } = 0.3;

        public double CommerceTrade { get; set; } = 0.2;

        public double MemoryHalfLifeYears { get; set; } = 50;

        public double ProsperityGain { get; set; } = 0.05;

        // Event pushes
        public double DefeatHumiliation { get; set; } = 0.3;

        public double DefeatLegitimacy { get; set; } = 0.15;

        public double TraumaPerLoss { get; set; } = 0.3;

        public double VictoryLegitimacy { get; set; } = 0.05;

        public double VictoryExpansion { get; set; } = 0.05;

        public double ConquestHumiliation { get; set; } = 0.1;

        public double DroughtLegitimacy { get; set; } = 0.02;

        // Regime change
        public double RegimeChangeRatePerYear { get; set; } = 0.2;

        public double NewRegimeLegitimacy { get; set; } = 0.35;

        public double RegimeUnrest { get; set; } = -0.2;

        public double RegimeStability { get; set; } = -0.15;

        public double RegimeCauseYears { get; set; } = 20;

        // Region variable pushes (per year)
        public double LegitimacyStability { get; set; } = 0.03;

        public double LawStability { get; set; } = 0.02;

        public double ParticipationUnrest { get; set; } = 0.03;

        public double PeripheryUnrest { get; set; } = 0.02;

        public double HierarchyPriceUnrest { get; set; } = 0.10;

        public double DiversityUnrest { get; set; } = 0.04;

        public double AgrarianFood { get; set; } = 0.03;

        public double MobilizationFood { get; set; } = 0.02;

        public double HierarchyTech { get; set; } = 0.01;

        public double IndustryTech { get; set; } = 0.02;

        public double DiversityTech { get; set; } = 0.01;

        public double CommercePrice { get; set; } = 0.05;

        // Civilization factors. Strength and war score are static paths without options: the seven values from
        // ProfessionalStrength to TraumaWar are read from TraitEngine.Fixed, not from SimOptions.TraitRules.
        public double ProfessionalStrength { get; set; } = 0.4;

        public double MobilizationStrength { get; set; } = 0.4;

        public double IndustryStrength { get; set; } = 0.5;

        public double HierarchyStrength { get; set; } = 0.3;

        public double ExpansionWar { get; set; } = 0.6;

        public double ParticipationWar { get; set; } = 0.4;

        public double TraumaWar { get; set; } = 0.5;

        public double OpennessTrade { get; set; } = 0.6;

        public double CommerceGain { get; set; } = 1.0;

        public double LawGain { get; set; } = 0.3;

        public double MobilizationGain { get; set; } = 0.3;

        public double OpennessExplore { get; set; } = 0.6;

        public double OpennessAlliance { get; set; } = 0.6;

        private static StageTraitTarget T(double h, double law, double tol, double a, double c, double i)
        {
            return new StageTraitTarget { Hierarchy = h, RuleOfLaw = law, Tolerance = tol, Agrarian = a, Commerce = c, Industry = i };
        }
    }
}
