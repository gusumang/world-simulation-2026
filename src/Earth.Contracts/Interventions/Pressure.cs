using Earth.Contracts.World;

namespace Earth.Contracts.Interventions
{
    /// <summary>
    /// A push on a variable. The engine never writes outcomes directly: pressures change the
    /// situation, and people's own decisions produce the result (design §5-1).
    /// </summary>
    public sealed class Pressure
    {
        public CoreVariable Variable { get; set; }

        public string? RegionId { get; set; }

        public string? CivId { get; set; }

        /// <summary>Relative change of the current value (-0.3 = lose 30%).</summary>
        public double Delta { get; set; }
    }
}
