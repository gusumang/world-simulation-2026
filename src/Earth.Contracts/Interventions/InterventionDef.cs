using System.Collections.Generic;
using Newtonsoft.Json;

namespace Earth.Contracts.Interventions
{
    /// <summary>One entry of the intervention catalog.</summary>
    public sealed class InterventionDef
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; } = "";

        [JsonProperty(Required = Required.Always)]
        public InterventionCategory Category { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string NameKo { get; set; } = "";

        /// <summary>Only extinction-class interventions may wipe out a whole population (design §5-3).</summary>
        public bool ExtinctionClass { get; set; }
    }

    /// <summary>Root object of shared/data/intervention-catalog.json.</summary>
    public sealed class InterventionCatalog
    {
        public List<InterventionDef> Interventions { get; set; } = new List<InterventionDef>();
    }
}
