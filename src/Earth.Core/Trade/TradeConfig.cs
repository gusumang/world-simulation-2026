namespace Earth.Core.Trade
{
    /// <summary>Trade tuning values (design values, to be adjusted by playtests).</summary>
    public sealed class TradeConfig
    {
        /// <summary>Both sides must think at least this well of each other for a route to open by itself.</summary>
        public double MinOpinion { get; set; } = -0.2;

        public double OpenRatePerYear { get; set; } = 0.1;

        /// <summary>A route closes when either side thinks this badly of the other or worse.</summary>
        public double CloseOpinion { get; set; } = -0.4;

        /// <summary>Population of a civilization's border regions needed to trade.</summary>
        public double MinRegionPopulation { get; set; } = 50;

        public double VolumeScale { get; set; } = 0.02;

        /// <summary>The volume at which the trade effects are at full strength.</summary>
        public double VolumeReference { get; set; } = 10;

        public double TradeGainPerYear { get; set; } = 0.02;

        public double TechDiffusionPerYear { get; set; } = 0.05;

        public double TechGapMin { get; set; } = 0.05;

        public double DealIntervalYears { get; set; } = 10;

        public double DealMagnitude { get; set; } = 0.3;

        /// <summary>How long a route closed by the trade_route_toggle intervention stays closed.</summary>
        public double BanYears { get; set; } = 30;

        public double LineageMixPerYear { get; set; } = 0.002;
    }
}
