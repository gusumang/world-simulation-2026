using Earth.Contracts.World;

namespace Earth.Contracts.Rail
{
    /// <summary>
    /// A world condition that makes a rail event likelier (Weight &gt; 0) or less likely (Weight &lt; 0):
    /// chance += Weight x (average of Variable over the event's regions - 0.5).
    /// </summary>
    public sealed class RailCondition
    {
        public CoreVariable Variable { get; set; }

        public double Weight { get; set; }
    }
}
