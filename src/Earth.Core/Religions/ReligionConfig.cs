namespace Earth.Core.Religions
{
    /// <summary>Numbers of religion emergence and spread (plan 4e-3b). All are Claude's drafts; tunable.</summary>
    public sealed class ReligionConfig
    {
        public ReligionCatalog Catalog { get; set; } = ReligionCatalog.Default();

        /// <summary>Yearly chance rate that a religion not yet in the world emerges (once its stage is reached).</summary>
        public double EmergeRate { get; set; } = 0.02;

        /// <summary>Share of its birthplace region that a new religion starts with.</summary>
        public double OriginShare { get; set; } = 0.3;

        /// <summary>Yearly share by which a religion spreads to neighbouring regions.</summary>
        public double ReligionSpread { get; set; } = 0.01;

        /// <summary>No single religion holds more than this share of the world.</summary>
        public double WorldMaxShare { get; set; } = 0.4;

        /// <summary>The world keeps at least this share of people with no religion.</summary>
        public double WorldMinNone { get; set; } = 0.2;

        /// <summary>A non-theocratic region keeps at least this share of people with no religion.</summary>
        public double RegionMinNone { get; set; } = 0.2;

        /// <summary>The ideology whose civs are exempt from the regional no-religion floor.</summary>
        public string TheocracyId { get; set; } = "theocratic_faith";
    }
}
