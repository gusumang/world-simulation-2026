using System.Collections.Generic;
using Newtonsoft.Json;

namespace Earth.Contracts.World
{
    public sealed class CivState
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; } = "";

        public string Name { get; set; } = "";

        public CivStage Stage { get; set; }

        public PoliticalSystem PoliticalSystem { get; set; } = new PoliticalSystem();

        public string Culture { get; set; } = "";

        public CivSociety Society { get; set; } = new CivSociety();

        public CivEconomy Economy { get; set; } = new CivEconomy();

        public CivMilitary Military { get; set; } = new CivMilitary();

        public CivOutlook Outlook { get; set; } = new CivOutlook();

        public CivMemory Memory { get; set; } = new CivMemory();

        /// <summary>Ideology ids this civilization holds. Empty = not decided yet, ["none"] = decided and holds none.</summary>
        public List<string> Ideologies { get; set; } = new List<string>();

        public bool ShouldSerializeIdeologies() => Ideologies.Count > 0;

        /// <summary>Policy ids in force (at most one per policy group). Empty = none (plan 4e-2).</summary>
        public List<string> Policies { get; set; } = new List<string>();

        public bool ShouldSerializePolicies() => Policies.Count > 0;
    }
}
