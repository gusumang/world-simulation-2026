namespace Earth.Core.Civilization
{
    /// <summary>Civilization stage tuning values (design values, to be adjusted by playtests).</summary>
    public sealed class StageConfig
    {
        /// <summary>Technology a civilization needs to be at each CivStage (index = (int)stage).</summary>
        public double[] Thresholds { get; set; } = { 0, 0.30, 0.45, 0.60, 0.75, 0.90 };

        /// <summary>A civilization falls a stage only when technology is this far below its stage's threshold.</summary>
        public double Hysteresis { get; set; } = 0.10;

        public double AdvanceRatePerYear { get; set; } = 0.2;

        /// <summary>Share per year of a region's gap (beyond <see cref="CatchUpMinGap"/>) to a known foreign neighbour that closes (CatchUpEngine). 0 = off.</summary>
        public double CatchUpPerYear { get; set; } = 0.1;

        /// <summary>Technology gap to a neighbour that catch-up leaves alone (about one stage band).</summary>
        public double CatchUpMinGap { get; set; } = 0.15;

        /// <summary>How far below the year gate (LayerConfig.TechnologyCeiling) any region may fall before catch-up lifts it (0.25 < two 0.15 stage bands, so at most two stages behind).</summary>
        public double MaxGapToFrontier { get; set; } = 0.25;

        /// <summary>Extra advance speed (times history fidelity) when the rail's stage is ahead.</summary>
        public double RailPullBoost { get; set; } = 2.0;

        /// <summary>How far below the next threshold technology may be and still be pulled up by the rail.</summary>
        public double RailPullSlack { get; set; } = 0.10;
    }
}
