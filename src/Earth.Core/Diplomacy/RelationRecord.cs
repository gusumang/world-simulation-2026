namespace Earth.Core.Diplomacy
{
    /// <summary>One thing that happened between two civilizations. The receiver is the one it was done to.</summary>
    public sealed class RelationRecord
    {
        /// <summary>Id of the causal event written when this was recorded.</summary>
        public string CausalId { get; set; } = "";

        public string ActorId { get; set; } = "";

        public string ReceiverId { get; set; } = "";

        public RelationEventKind Kind { get; set; }

        public double Year { get; set; }

        /// <summary>0..1, scales the effect of the kind.</summary>
        public double Magnitude { get; set; }
    }
}
