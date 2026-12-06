using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Earth.Contracts.World
{
    public sealed class RegionState
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; } = "";

        public string Name { get; set; } = "";

        public double Population { get; set; }

        public Dictionary<CoreVariable, double> Variables { get; set; } = new Dictionary<CoreVariable, double>();

        public string? OwnerCivId { get; set; }

        public LineageComposition Lineage { get; set; } = new LineageComposition();

        public string Terrain { get; set; } = "";

        /// <summary>Null = estimated from <see cref="Terrain"/> by the core.</summary>
        public RegionClimate? Climate { get; set; }

        /// <summary>Resource levels in [0,1] by key (farmland, metal, timber, luxury); a missing key means 0.5.</summary>
        public Dictionary<string, double> Resources { get; set; } = new Dictionary<string, double>();

        /// <summary>Ideological leaning of the region's people, values 0..1 in the order of the core IdeologyAxes.Names. Empty = not set.</summary>
        public double[] Leanings { get; set; } = Array.Empty<double>();

        public bool ShouldSerializeLeanings() => Leanings.Length > 0;

        /// <summary>Religion id → share of the region's population (plan 4e-3b). Sum ≤ 1; the rest = no religion. Display only. Empty is not saved.</summary>
        public Dictionary<string, double> Religions { get; set; } = new Dictionary<string, double>();

        public bool ShouldSerializeReligions() => Religions.Count > 0;

        /// <summary>0.5 = normal, higher = more crime (plan 4e-2). Moved only by the policy engine; 0.5 is not written.</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        [System.ComponentModel.DefaultValue(0.5)]
        public double Crime { get; set; } = 0.5;
    }
}
