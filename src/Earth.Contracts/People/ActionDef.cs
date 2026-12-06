using System.Collections.Generic;
using Earth.Contracts.World;
using Newtonsoft.Json;

namespace Earth.Contracts.People
{
    public enum ActionCategory
    {
        Survival,
        Household,
        Social,
        Production,
        Economy,
        Politics,
        Military,
        Information,
        Culture,
        Movement,
        Medical,
    }

    /// <summary>One entry of the action catalog (shared/data/action-catalog.json).</summary>
    public sealed class ActionDef
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; } = "";

        [JsonProperty(Required = Required.Always)]
        public ActionCategory Category { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string NameKo { get; set; } = "";

        /// <summary>The action is offered only from this civilization stage on.</summary>
        public CivStage MinStage { get; set; } = CivStage.Prehistory;

        /// <summary>Design-weight link: feature name (food, rest, threat, fight, faith, social, work, curious) to weight.</summary>
        public Dictionary<string, double> Affinity { get; set; } = new Dictionary<string, double>();
    }
}
