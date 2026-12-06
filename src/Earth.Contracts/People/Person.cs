using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Earth.Contracts.World;
using Newtonsoft.Json;

namespace Earth.Contracts.People
{
    /// <summary>
    /// A key figure with an individual family tree. Everyone descends from the founders (IsFounder).
    /// Saved JSON leaves out every field that has its default value (the loader restores it), so a dead person
    /// whose details were dropped is stored as little more than the family-tree fields.
    /// </summary>
    public sealed class Person
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; } = "";

        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        [DefaultValue("")]
        public string Name { get; set; } = "";

        public double BirthYear { get; set; }

        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public double? DeathYear { get; set; }

        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string? FatherId { get; set; }

        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string? MotherId { get; set; }

        public List<string> SpouseIds { get; set; } = new List<string>();

        public List<string> ChildIds { get; set; } = new List<string>();

        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string? HouseId { get; set; }

        /// <summary>First generation of the prehistoric start; the only people allowed to have no parents.</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool IsFounder { get; set; }

        /// <summary>
        /// Ancestry stops here: instead of individual parents, <see cref="Lineage"/> stands for all earlier
        /// ancestors (design §7-3: ancestors are drawn from the region's lineage composition). Lets a key figure
        /// in 1950 exist without 1,600 generations of generated ancestors. Mutually exclusive with IsFounder.
        /// </summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool RootedInLineage { get; set; }

        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool IsKey { get; set; }

        /// <summary>Id of the real person (data/history/people-draft.csv) this person is; null = a generated person.</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string? HistoricalId { get; set; }

        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool IsFemale { get; set; }

        /// <summary>Civilization the person belongs to (null = none).</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string? CivId { get; set; }

        /// <summary>Region the person lives in.</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string? RegionId { get; set; }

        /// <summary>0..1, part of the inherited personality.</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        [DefaultValue(0.5)]
        public double Ambition { get; set; } = 0.5;

        public PersonAbilities Abilities { get; set; } = new PersonAbilities();

        /// <summary>0..1; 0 means dead.</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        [DefaultValue(1.0)]
        public double Health { get; set; } = 1;

        /// <summary>0..1.</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public double Fame { get; set; }

        /// <summary>False = only kept in the family tree: ages and dies, but does not decide, marry or have children.</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        [DefaultValue(true)]
        public bool Active { get; set; } = true;

        /// <summary>Special personality: null = not decided yet, "none" = decided and none, otherwise psychopath, paranoid, charismatic, loyal or vengeful.</summary>
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public string? Special { get; set; }

        /// <summary>Personality, 8 values 0..1 in the order of the decision spec trait names (courage, greed, faith, curiosity, sociability, diligence, impulse, fairness).</summary>
        public double[] Traits { get; set; } = Array.Empty<double>();

        public LineageComposition Lineage { get; set; } = new LineageComposition();

        /// <summary>Ideological leaning, values 0..1 in the order of the core IdeologyAxes.Names. Empty = not set.</summary>
        public double[] Leanings { get; set; } = Array.Empty<double>();

        // Newtonsoft calls these to decide whether a field is written; the loader restores the omitted default.
        public bool ShouldSerializeSpouseIds() => SpouseIds.Count > 0;

        public bool ShouldSerializeChildIds() => ChildIds.Count > 0;

        public bool ShouldSerializeAbilities() => Abilities.Administration != 0.5 || Abilities.Military != 0.5 || Abilities.Diplomacy != 0.5 || Abilities.Learning != 0.5;

        public bool ShouldSerializeTraits() => Traits.Length > 0;

        public bool ShouldSerializeLineage() => Lineage.Shares.Any();

        public bool ShouldSerializeLeanings() => Leanings.Length > 0;
    }
}
