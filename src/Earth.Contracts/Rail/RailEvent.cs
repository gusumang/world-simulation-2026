using System.Collections.Generic;
using Earth.Contracts.Interventions;
using Newtonsoft.Json;

namespace Earth.Contracts.Rail
{
    /// <summary>
    /// A historical event on the rail. Preconditions (what made it happen) and consequences (what it
    /// enabled) are linked so flipping a decision point can cancel or change the events that depended on it.
    /// </summary>
    public sealed class RailEvent
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; } = "";

        public string NameKo { get; set; } = "";

        [JsonProperty(Required = Required.Always)]
        public double Year { get; set; }

        public List<string> RegionIds { get; set; } = new List<string>();

        public List<string> PreconditionIds { get; set; } = new List<string>();

        public List<string> ConsequenceIds { get; set; } = new List<string>();

        /// <summary>What happened in real history (the default outcome).</summary>
        public string DefaultOutcome { get; set; } = "";

        /// <summary>True if the user may flip the outcome here (e.g. a landing, a war entry, a person's survival).</summary>
        public bool IsDecisionPoint { get; set; }

        /// <summary>0..1: how strongly history pulls toward this event happening as recorded. Not a guarantee.</summary>
        [JsonProperty(Required = Required.Always)]
        public double Pull { get; set; }

        /// <summary>
        /// Pushes applied when the event happens. A pressure with a region or civ targets that one (skipped if this
        /// world has no such region or civ); without either it targets the event's RegionIds (all regions if none).
        /// </summary>
        public List<Pressure> Effects { get; set; } = new List<Pressure>();

        /// <summary>Pushes applied instead of Effects when the user flips this decision point. Decision points only.</summary>
        public List<Pressure> FlipEffects { get; set; } = new List<Pressure>();

        /// <summary>World conditions that raise or lower the chance of this event (ignored for decision points).</summary>
        public List<RailCondition> Conditions { get; set; } = new List<RailCondition>();

        /// <summary>Civilizations taking part (for example both sides of a war). Empty = not recorded; not written when empty.</summary>
        public List<string> CivIds { get; set; } = new List<string>();

        /// <summary>The civilizations in <see cref="CivIds"/> that lose in the recorded outcome. Not written when empty.</summary>
        public List<string> LoserCivIds { get; set; } = new List<string>();

        public bool ShouldSerializeCivIds() => CivIds.Count > 0;

        public bool ShouldSerializeLoserCivIds() => LoserCivIds.Count > 0;
    }
}
