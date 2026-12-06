namespace Earth.Core.Migration
{
    /// <summary>Migration tuning values (design values, to be adjusted by playtests).</summary>
    public sealed class MigrationConfig
    {
        /// <summary>Weight of food shortage (twice the shortfall below 0.5) in the push out of a region.</summary>
        public double PushFood { get; set; } = 0.5;

        public double PushStability { get; set; } = 0.4;

        /// <summary>Weight of unrest above the normal 0.5 (twice the excess) in the push out of a region.</summary>
        public double PushUnrest { get; set; } = 0.3;

        /// <summary>Weight of crowding: how much more people the region has than its neighbours (0..1).</summary>
        public double PushCrowd { get; set; } = 0.3;

        /// <summary>Weight of how much better a neighbour's food and stability are.</summary>
        public double PullQuality { get; set; } = 1.0;

        /// <summary>Weight of how much emptier a neighbour is.</summary>
        public double PullDensity { get; set; } = 0.5;

        public double RatePerYear { get; set; } = 0.02;

        public double MaxEmigrationPerTick { get; set; } = 0.1;

        /// <summary>A region never loses people below this.</summary>
        public double MinPopulation { get; set; } = 50;

        /// <summary>A flow smaller than this share of the source population does not happen.</summary>
        public double MinShareToMove { get; set; } = 0.001;

        /// <summary>A flow of at least this share of the source population gets a causal event.</summary>
        public double EventShare { get; set; } = 0.01;

        /// <summary>Years in which the same flow does not get another causal event.</summary>
        public double EventIntervalYears { get; set; } = 10;

        /// <summary>Years a migration.flow causal event is kept; older ones are pruned (they pile up and nothing reads them).</summary>
        public double FlowEventKeepYears { get; set; } = 50;

        /// <summary>The neighbour's opinion of the migrants' civilization at or below which they are turned away.</summary>
        public double HostileOpinion { get; set; } = -0.3;

        public double SettleThreshold { get; set; } = 200;

        /// <summary>Migrants from one civilization must make up this share of an unowned region to claim it.</summary>
        public double ClaimPopulationFraction { get; set; } = 0.5;

        public double SettleCooldownYears { get; set; } = 20;

        /// <summary>The mass_migration intervention adds this times its strength to the push.</summary>
        public double MassMigrationPushBonus { get; set; } = 0.5;

        /// <summary>The mass_migration intervention moves people as if this many years passed.</summary>
        public double MassMigrationYears { get; set; } = 10;
    }
}
