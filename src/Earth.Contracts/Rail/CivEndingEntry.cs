using System.Collections.Generic;
using Newtonsoft.Json;

namespace Earth.Contracts.Rail
{
    /// <summary>How a civilization ended in the rail.</summary>
    public enum EndMode
    {
        Conquest,
        Absorbed,
        Fragmentation,
        Dynastic,
        Displaced,
    }

    /// <summary>What drove a civilization's decline.</summary>
    public enum EndCause
    {
        Military,
        Succession,
        Revolt,
        Overextension,
        Economy,
        Climate,
        Migration,
    }

    /// <summary>Whether an ending is documented history or an assumption.</summary>
    public enum EndBasis
    {
        Recorded,
        Assumed,
    }

    /// <summary>How and why a rail civilization ends. The end year and successors come from the rail ownership.</summary>
    public sealed class CivEndingEntry
    {
        [JsonProperty(Required = Required.Always)]
        public string CivId { get; set; } = "";

        [JsonProperty(Required = Required.Always)]
        public EndMode Mode { get; set; }

        public List<EndCause> Causes { get; set; } = new List<EndCause>();

        public EndBasis Basis { get; set; }

        /// <summary>The decision-point event this entry follows from. Null = none; not written when null.</summary>
        public string? CauseEventId { get; set; }

        public bool ShouldSerializeCauseEventId() => CauseEventId != null;
    }
}
