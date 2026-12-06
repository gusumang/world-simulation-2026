using System.Collections.Generic;

namespace Earth.Core.Wars
{
    public enum WarCause
    {
        Scarcity,
        Greed,
        Religion,
        Revenge,
        Intervention,
    }

    /// <summary>A war in progress. Id is the causal event id of its declaration. Momentum is in [-1,1]; positive favours the attacker.</summary>
    public sealed class War
    {
        public string Id { get; set; } = "";

        public string AttackerId { get; set; } = "";

        public string DefenderId { get; set; } = "";

        public List<string> AttackerSide { get; set; } = new List<string>();

        public List<string> DefenderSide { get; set; } = new List<string>();

        public double StartYear { get; set; }

        public double Momentum { get; set; }

        public double AttackerStartStrength { get; set; }

        public double DefenderStartStrength { get; set; }

        public WarCause Cause { get; set; }
    }
}
