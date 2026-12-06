namespace Earth.Core.Sim
{
    public enum PauseKind
    {
        /// <summary>A rail decision point: the user chooses whether history happens as recorded.</summary>
        DecisionPoint,

        /// <summary>A big event detected from the world state (for example a population crash).</summary>
        BigEvent,

        /// <summary>A new war was declared.</summary>
        WarDeclared,

        /// <summary>A civilization ended (Endings).</summary>
        CivEnded,

        /// <summary>A civilization's regime changed (Traits, through uprisings when they are on).</summary>
        RegimeChanged,
    }

    /// <summary>The world stops and waits for the user. The simulation will not advance until it is resolved.</summary>
    public sealed class PauseRequest
    {
        public string Id { get; set; } = "";

        public PauseKind Kind { get; set; }

        public string? RailEventId { get; set; }

        public string? RegionId { get; set; }

        public double Year { get; set; }

        public string Reason { get; set; } = "";

        /// <summary>The causal event of what stopped the world. For a decision point it is "rail:&lt;id&gt;", which exists once the pause is answered.</summary>
        public string? CausalEventId { get; set; }
    }
}
