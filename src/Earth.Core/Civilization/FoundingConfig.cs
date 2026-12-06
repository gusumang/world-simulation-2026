namespace Earth.Core.Civilization
{
    /// <summary>Civilization founding tuning values (design values, to be adjusted by playtests).</summary>
    public sealed class FoundingConfig
    {
        /// <summary>Founding speed of a civilization the rail names (scaled by history fidelity and the condition score).</summary>
        public double RailRatePerYear { get; set; } = 0.5;

        public double EmergentRatePerYear { get; set; } = 0.05;

        /// <summary>Condition score a rail civilization's site needs before it can be founded.</summary>
        public double MinScore { get; set; } = 0.3;

        public double EmergentMinScore { get; set; } = 0.55;

        public double EmergentMinPopulation { get; set; } = 300;

        /// <summary>
        /// Founding speed of a prehistoric tribe (a region whose technology is still at the Prehistory stage): its score
        /// leaves technology out, so tribes appear from the start, slowly (docs/civilizations.md).
        /// </summary>
        public double TribeRatePerYear { get; set; } = 7e-5;

        /// <summary>Population at which the population part of the score is full.</summary>
        public double PopulationTarget { get; set; } = 1000;

        public double WeightPopulation { get; set; } = 0.3;

        public double WeightFood { get; set; } = 0.3;

        public double WeightStability { get; set; } = 0.2;

        public double WeightTechnology { get; set; } = 0.2;

        /// <summary>How long nation_formation_block (strength 1) stops founding in a region.</summary>
        public double DefaultBlockYears { get; set; } = 100;
    }
}
