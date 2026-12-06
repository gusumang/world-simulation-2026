using System.Collections.Generic;
using Newtonsoft.Json;

namespace Earth.Contracts.Causality
{
    /// <summary>How much one named input contributed to a decision or event.</summary>
    public sealed class CausalInput
    {
        public string Name { get; set; } = "";

        public double Contribution { get; set; }
    }

    /// <summary>
    /// One recorded event in the cause chain. CauseIds point at earlier events, so the UI can walk
    /// backwards ("why did this fight happen?"). SummaryKey selects the sentence template for the text.
    /// </summary>
    public sealed class CausalEvent
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; } = "";

        public string Kind { get; set; } = "";

        public double Time { get; set; }

        public string? RegionId { get; set; }

        public List<string> PersonIds { get; set; } = new List<string>();

        public List<string> CauseIds { get; set; } = new List<string>();

        public List<CausalInput> TopInputs { get; set; } = new List<CausalInput>();

        public string SummaryKey { get; set; } = "";
    }
}
