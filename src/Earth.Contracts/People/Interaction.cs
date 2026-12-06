using System.Collections.Generic;
using Newtonsoft.Json;

namespace Earth.Contracts.People
{
    public enum InteractionKind
    {
        Talk,
        Trade,
        Cooperate,
        Conflict,
        Fight,
        Worship,
        Family,
        Speech,
    }

    /// <summary>One visible interaction between people. CausalEventId points at the recorded cause (why it happened).</summary>
    public sealed class Interaction
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; } = "";

        public InteractionKind Kind { get; set; }

        public List<string> ParticipantIds { get; set; } = new List<string>();

        public string RegionId { get; set; } = "";

        public double Time { get; set; }

        public string? CausalEventId { get; set; }
    }
}
