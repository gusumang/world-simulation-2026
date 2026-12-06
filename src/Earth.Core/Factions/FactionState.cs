using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Earth.Core.Factions
{
    /// <summary>A group of key people of one civ whose leanings are close (plan 4e-3a).</summary>
    public sealed class Faction
    {
        public string Id { get; set; } = "";

        /// <summary>The person the faction formed around.</summary>
        public string AnchorId { get; set; } = "";

        /// <summary>Member ids in id order.</summary>
        public List<string> Members { get; set; } = new List<string>();

        /// <summary>Mean leanings of the members (6 axes).</summary>
        public double[] Leanings { get; set; } = Array.Empty<double>();

        /// <summary>Share of the people backing the faction; the shares of a civ sum to 1.</summary>
        public double Support { get; set; }

        /// <summary>Until this year an exposed crime costs the faction support.</summary>
        public double ScandalUntil { get; set; } = double.MinValue;

        /// <summary>Year a crime of the faction was last exposed; null = never.</summary>
        public double? ExposedYear { get; set; }

        public Faction Copy()
        {
            return new Faction
            {
                Id = Id, AnchorId = AnchorId, Members = Members.ToList(), Leanings = (double[])Leanings.Clone(),
                Support = Support, ScandalUntil = ScandalUntil, ExposedYear = ExposedYear,
            };
        }
    }

    /// <summary>The factions of one civ.</summary>
    public sealed class CivFactions
    {
        /// <summary>Factions in id order.</summary>
        public List<Faction> List { get; set; } = new List<Faction>();

        /// <summary>True when participation is too low for factions to show: one faction around the leader.</summary>
        public bool Hidden { get; set; }

        /// <summary>The leader at the last grouping.</summary>
        public string? LeaderId { get; set; }

        public int NextNumber { get; set; }

        /// <summary>Years since the last grouping.</summary>
        public double RegroupClock { get; set; }

        /// <summary>Reference point for a falling ruling support: year and support then. Null year = none yet.</summary>
        public double? MarkYear { get; set; }

        public double MarkSupport { get; set; }

        /// <summary>How threatened the ruling faction is, 0..1 (censorship pressure).</summary>
        public double Threat { get; set; }

        public CivFactions Copy()
        {
            return new CivFactions
            {
                List = List.Select(f => f.Copy()).ToList(), Hidden = Hidden, LeaderId = LeaderId, NextNumber = NextNumber,
                RegroupClock = RegroupClock, MarkYear = MarkYear, MarkSupport = MarkSupport, Threat = Threat,
            };
        }
    }

    /// <summary>Faction state of all civs (plan 4e-3a). Core state: saved and hashed, not a contract. Empty when factions are off.</summary>
    public sealed class FactionState
    {
        public SortedDictionary<string, CivFactions> Civs { get; set; } = new SortedDictionary<string, CivFactions>(StringComparer.Ordinal);

        /// <summary>Years accumulated towards the next yearly step.</summary>
        public double Clock { get; set; }

        [JsonIgnore]
        public bool IsEmpty => Civs.Count == 0 && Clock == 0;

        public FactionState Copy()
        {
            var c = new FactionState { Clock = Clock };
            foreach (var kv in Civs)
            {
                c.Civs[kv.Key] = kv.Value.Copy();
            }

            return c;
        }
    }
}
