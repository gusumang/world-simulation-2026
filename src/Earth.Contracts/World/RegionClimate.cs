namespace Earth.Contracts.World
{
    /// <summary>A region's climate. Every number is a level in [0,1] with 0.5 = normal.</summary>
    public sealed class RegionClimate
    {
        /// <summary>0 = cold, 1 = hot.</summary>
        public double Temperature { get; set; } = 0.5;

        /// <summary>0 = dry, 1 = wet.</summary>
        public double Rainfall { get; set; } = 0.5;

        /// <summary>0 = steady, 1 = erratic (droughts and bad harvests are more frequent).</summary>
        public double Variability { get; set; } = 0.5;

        /// <summary>Display label only (for example "temperate humid"); no rule reads it.</summary>
        public string Zone { get; set; } = "";
    }
}
