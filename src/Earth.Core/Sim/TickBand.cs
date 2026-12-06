namespace Earth.Core.Sim
{
    /// <summary>One year band of the world tick table: ticks of <see cref="TickYears"/> up to <see cref="UntilYear"/>.</summary>
    public sealed class TickBand
    {
        public TickBand(double untilYear, double tickYears, string name)
        {
            UntilYear = untilYear;
            TickYears = tickYears;
            Name = name;
        }

        /// <summary>Last year of the band (the band starts where the previous one ends); the last band uses +infinity.</summary>
        public double UntilYear { get; }

        /// <summary>Length of one world tick in years.</summary>
        public double TickYears { get; }

        /// <summary>Banner name shown when the band starts.</summary>
        public string Name { get; }
    }
}
