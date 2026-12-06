using Earth.Contracts.World;
using Newtonsoft.Json;

namespace Earth.Contracts.Rail
{
    /// <summary>The development stage a civilization has reached in a given year (default history).</summary>
    public sealed class CivStageEntry
    {
        [JsonProperty(Required = Required.Always)]
        public string CivId { get; set; } = "";

        [JsonProperty(Required = Required.Always)]
        public double Year { get; set; }

        [JsonProperty(Required = Required.Always)]
        public CivStage Stage { get; set; }
    }
}
