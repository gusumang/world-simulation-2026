using System.Collections.Generic;
using Earth.Contracts.Rail;

namespace Earth.Core.Endings
{
    /// <summary>All numbers of the polity-ending rules. Drafts, tuned by the endings bench.</summary>
    public sealed class EndingConfig
    {
        /// <summary>Years before a civ's rail end year when decline pressure starts.</summary>
        public double WindowYears { get; set; } = 30;

        /// <summary>Years past the rail end year before enforcement may begin.</summary>
        public double GraceYears { get; set; } = 20;

        /// <summary>An overdue civ that still lives after this many years is ended.</summary>
        public double OverdueMaxYears { get; set; } = 300;

        /// <summary>Yearly enforcement rate (scaled by history fidelity).</summary>
        public double EnforceRatePerYear { get; set; } = 0.1;

        /// <summary>Past its end year a civ loses this much legitimacy, cell stability and cell military per year, times the pressure (which keeps growing).</summary>
        public double OverdueDeclinePerYear { get; set; } = 0.02;

        public double PrimaryWeight { get; set; } = 1.0;

        public double SecondaryWeight { get; set; } = 0.5;

        public double LegitimacyPerYear { get; set; } = 0.02;

        public double UnrestPerYear { get; set; } = 0.02;

        public double CentralizationPerYear { get; set; } = 0.02;

        public double TradePerYear { get; set; } = 0.02;

        public double ProsperityPerYear { get; set; } = 0.02;

        public double FoodPerYear { get; set; } = 0.02;

        public double StabilityPerYear { get; set; } = 0.02;

        public double ProfessionalismPerYear { get; set; } = 0.02;

        public double MilitaryGrudgePerYear { get; set; } = 0.3;

        /// <summary>Pressure at or above this counts as a crisis (secession becomes likely).</summary>
        public double CrisisThreshold { get; set; } = 0.6;

        public double SecedeRatePerYear { get; set; } = 0.05;

        /// <summary>Size cap for a civ's region count, by stage.</summary>
        public int[] BaseRegionsByStage { get; set; } = { 2, 6, 10, 20, 20, 20 };

        public double FragmentLegitimacy { get; set; } = 0.3;

        public double ParentLegitimacyLoss { get; set; } = 0.1;

        public double SecessionGrudge { get; set; } = 0.5;

        /// <summary>An intervention that touches a civ frees it from the rail's pull toward its end by this times its strength (docs/endings.md §8).</summary>
        public double FreedomPerStrength { get; set; } = 0.5;

        /// <summary>Emergent civs get lifespans (docs/endings.md §2). Off until land a civ held stops collapsing (§6-3).</summary>
        public bool EmergentLifespans { get; set; }

        /// <summary>Emergent civs get no lifespan before this year (prehistoric tribes live on); civs alive then count from it.</summary>
        public double EmergentLifespanFromYear { get; set; } = -3000;

        /// <summary>An emergent civ (or fragment) lives this many years at least before its lifespan ends.</summary>
        public double EmergentLifespanMinYears { get; set; } = 150;

        /// <summary>An emergent civ's lifespan is drawn evenly between the min and this.</summary>
        public double EmergentLifespanMaxYears { get; set; } = 400;

        /// <summary>The causes pushed on an emergent civ near the end of its lifespan, primary first.</summary>
        public List<EndCause> EmergentCauses { get; set; } = new List<EndCause> { EndCause.Succession };
    }
}
