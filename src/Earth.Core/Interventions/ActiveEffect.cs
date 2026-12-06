using System.Collections.Generic;
using Earth.Contracts.World;

namespace Earth.Core.Interventions
{
    /// <summary>An intervention effect that lasts for years (design 2026-12-01 §6-2). Saved in WorldState.ActiveEffects.</summary>
    public sealed class ActiveEffect
    {
        public const string PopulationRate = "PopulationRate";

        public const string VariablePush = "VariablePush";

        public string Id { get; set; } = "";

        public string DefId { get; set; } = "";

        public List<string> RegionIds { get; set; } = new List<string>();

        public double StartYear { get; set; }

        public double EndYear { get; set; }

        /// <summary><see cref="PopulationRate"/> or <see cref="VariablePush"/>.</summary>
        public string Kind { get; set; } = "";

        /// <summary>The pushed variable (VariablePush only).</summary>
        public CoreVariable? Variable { get; set; }

        /// <summary>PopulationRate: change of the growth rate (1/year). VariablePush: push of the variable per year.</summary>
        public double PerYear { get; set; }

        /// <summary>When set, this civ ends when the effect ends (if still alive).</summary>
        public string? EndCivId { get; set; }

        public string CauseId { get; set; } = "";

        public ActiveEffect Copy()
        {
            var c = (ActiveEffect)MemberwiseClone();
            c.RegionIds = new List<string>(RegionIds);
            return c;
        }
    }
}
