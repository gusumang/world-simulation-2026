using Newtonsoft.Json;

namespace Earth.Contracts.Rail
{
    /// <summary>Which civilization owns a region during [FromYear, ToYear). ToYear null means until the end.</summary>
    public sealed class OwnershipEntry
    {
        [JsonProperty(Required = Required.Always)]
        public string RegionId { get; set; } = "";

        [JsonProperty(Required = Required.Always)]
        public string CivId { get; set; } = "";

        [JsonProperty(Required = Required.Always)]
        public double FromYear { get; set; }

        public double? ToYear { get; set; }

        /// <summary>The decision-point event this entry follows from. Null = none; not written when null.</summary>
        public string? CauseEventId { get; set; }

        public bool ShouldSerializeCauseEventId() => CauseEventId != null;
    }
}
