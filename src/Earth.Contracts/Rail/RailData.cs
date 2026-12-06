using System.Collections.Generic;

namespace Earth.Contracts.Rail
{
    /// <summary>The whole history rail: events, region ownership over time and civilization stages over time.</summary>
    public sealed class RailData
    {
        public List<RailEvent> Events { get; set; } = new List<RailEvent>();

        public List<OwnershipEntry> Ownership { get; set; } = new List<OwnershipEntry>();

        public List<CivStageEntry> CivStages { get; set; } = new List<CivStageEntry>();

        /// <summary>How and why civilizations end (optional; the end year and successors come from <see cref="Ownership"/>).</summary>
        public List<CivEndingEntry> Endings { get; set; } = new List<CivEndingEntry>();

        public bool ShouldSerializeEndings() => Endings.Count > 0;

        /// <summary>Influence scores of rail civilizations (optional; a civilization without one has no land cap).</summary>
        public List<CivInfluenceEntry> Influence { get; set; } = new List<CivInfluenceEntry>();

        public bool ShouldSerializeInfluence() => Influence.Count > 0;
    }
}
