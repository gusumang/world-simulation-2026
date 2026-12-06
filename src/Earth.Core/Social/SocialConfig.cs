using Earth.Contracts.Causality;

namespace Earth.Core.Social
{
    /// <summary>Resident / sotick tuning values (design values, to be adjusted by playtests).</summary>
    public sealed class SocialConfig
    {
        /// <summary>One sotick (the smallest step of a held region), in years. Default: one hour.</summary>
        public double SoTickYears { get; set; } = 1.0 / 8760;

        /// <summary>Longest sotick the fast-forward may use, in years (also capped by the world tick).</summary>
        public double MaxSoTickYears { get; set; } = 1.0;

        /// <summary>Most soticks one Simulation.Step runs while a region is held.</summary>
        public int MaxSoTicksPerStep { get; set; } = 12;

        /// <summary>Per-civ cap of individually simulated residents, split over the civ's regions by population ratio.</summary>
        public int MaxResidentsPerCiv { get; set; } = 20000;

        /// <summary>Unowned land only: cap per region.</summary>
        public int MaxResidentsPerRegion { get; set; } = 2000;

        /// <summary>Unowned land only: sum over the held (active) unowned regions. Stored residents of regions that are not held do not count.</summary>
        public int MaxTotalResidents { get; set; } = 20000;

        /// <summary>Upper bound of residents x soticks in one Step.</summary>
        public long MaxResidentSoTicksPerStep { get; set; } = 200000;

        /// <summary>Coming back within this many years continues the stored residents; later, new residents are made.</summary>
        public double LifespanYears { get; set; } = 80;

        public double CatchUpStepYears { get; set; } = 1;

        public double BirthPerYear { get; set; } = 0.25;

        public double FertileFromAge { get; set; } = 15;

        public double FertileToAge { get; set; } = 45;

        public double DeathBasePerYear { get; set; } = 0.01;

        public double DeathAgeScalePerYear { get; set; } = 0.0003;

        public double DeathAgeGrowth { get; set; } = 0.085;

        public double ExcessDeathPerYear { get; set; } = 1.0;

        /// <summary>A resident carries an action for a random number of soticks in [Min, Max] (design values).</summary>
        public int ActionSoTicksMin { get; set; } = 4;

        public int ActionSoTicksMax { get; set; } = 48;

        /// <summary>Hunger (1 - Food) at or above this re-decides everyone once, and halves obedience while it lasts.</summary>
        public double InterruptHunger { get; set; } = 0.85;

        /// <summary>Threat (1 - Stability, or 1 at war) at or above this does the same.</summary>
        public double InterruptThreat { get; set; } = 0.8;

        public double FatiguePerHour { get; set; } = 0.05;

        public double RecoveryPerHour { get; set; } = 0.1;

        public int CompactEveryTicks { get; set; } = 100;

        /// <summary>One generation in years (two generations = 100 years).</summary>
        public double GenerationYears { get; set; } = 50;

        public CausalRetention Retention { get; set; } = new CausalRetention();
    }
}
