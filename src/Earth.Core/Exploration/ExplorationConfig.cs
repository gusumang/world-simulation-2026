namespace Earth.Core.Exploration
{
    /// <summary>Exploration tuning values (design values, to be adjusted by playtests).</summary>
    public sealed class ExplorationConfig
    {
        public double RatePerYear { get; set; } = 0.01;

        public double TechWeight { get; set; } = 1.0;

        /// <summary>Weight of food scarcity (twice the shortfall below 0.5) in the exploring region.</summary>
        public double PressureWeight { get; set; } = 1.0;

        public double MinPopulation { get; set; } = 20;

        /// <summary>Score of a first meeting before cultures, faiths and strength differ. 0.5 = a coin flip between friendly and hostile.</summary>
        public double FriendlyBase { get; set; } = 0.5;

        public double CultureWeight { get; set; } = 0.3;

        public double FaithWeight { get; set; } = 0.2;

        public double FearWeight { get; set; } = 0.2;

        /// <summary>Friendly above 0.5 + band, hostile below 0.5 - band, wary in between.</summary>
        public double WaryBand { get; set; } = 0.15;

        public double FriendlyAidMagnitude { get; set; } = 0.3;

        public double HostileInsultMagnitude { get; set; } = 0.4;
    }
}
