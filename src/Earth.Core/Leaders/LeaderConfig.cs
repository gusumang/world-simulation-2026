namespace Earth.Core.Leaders
{
    /// <summary>Leader strategy tuning values (design values, to be adjusted by playtests).</summary>
    public sealed class LeaderConfig
    {
        /// <summary>Leaders decide on a grid of this many years, not on every world tick.</summary>
        public double DecisionIntervalYears { get; set; } = 1.0;

        /// <summary>Largest relative error in a leader's view of a rival's strength when knowledge is 0.</summary>
        public double MaxMisperception { get; set; } = 0.3;

        public double EncourageStrength { get; set; } = 0.5;

        public double MigrationCooldownYears { get; set; } = 5;

        public double OrderStrength { get; set; } = 0.7;
    }
}
