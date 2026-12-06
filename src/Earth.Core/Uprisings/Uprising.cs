using System.Collections.Generic;
using System.Linq;

namespace Earth.Core.Uprisings
{
    /// <summary>A running uprising inside one civ (plan 4e-4a).</summary>
    public sealed class Uprising
    {
        public string CivId { get; set; } = "";

        /// <summary>The civ.uprising causal event that started it.</summary>
        public string StartEventId { get; set; } = "";

        public double StartYear { get; set; }

        /// <summary>Regions that rose, in id order.</summary>
        public List<string> SeatRegionIds { get; set; } = new List<string>();

        /// <summary>The rebel leader; null when there is none.</summary>
        public string? LeaderId { get; set; }

        /// <summary>Rebel strength: 1 = victory, 0 = crushed.</summary>
        public double Strength { get; set; }

        /// <summary>The revolution that inspired it; null when none did.</summary>
        public string? WaveEventId { get; set; }

        public Uprising Copy()
        {
            return new Uprising
            {
                CivId = CivId, StartEventId = StartEventId, StartYear = StartYear, SeatRegionIds = SeatRegionIds.ToList(),
                LeaderId = LeaderId, Strength = Strength, WaveEventId = WaveEventId,
            };
        }
    }

    /// <summary>A revolution that makes uprisings likelier in the civs it reaches, until EndYear.</summary>
    public sealed class RevolutionWave
    {
        public string SourceCivId { get; set; } = "";

        /// <summary>The civ.regime_change event of the revolution.</summary>
        public string EventId { get; set; } = "";

        /// <summary>The new official ideology (category "ideology").</summary>
        public string IdeologyId { get; set; } = "";

        public double EndYear { get; set; }

        public RevolutionWave Copy()
        {
            return new RevolutionWave { SourceCivId = SourceCivId, EventId = EventId, IdeologyId = IdeologyId, EndYear = EndYear };
        }
    }
}
