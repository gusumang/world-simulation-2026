using System.Collections.Generic;
using Earth.Contracts.World;

namespace Earth.Core.Interventions
{
    /// <summary>Table = only this table's effects; Custom = table effects plus its own action (InterventionExtras); Inert = does nothing yet (greyed out).</summary>
    public enum EffectMode
    {
        Table,
        Custom,
        Inert,
    }

    /// <summary>One variable change at strength 1: Sign x the named magnitude, or Exact when set.</summary>
    public sealed class VarEffect
    {
        public CoreVariable Variable { get; set; }

        public string Mag { get; set; } = "";

        public int Sign { get; set; } = 1;

        public double? Exact { get; set; }

        /// <summary>Only cells whose owner civ is at this stage or older (unowned cells count as Prehistory). Null = every cell.</summary>
        public CivStage? MaxStage { get; set; }
    }

    /// <summary>An effect that lasts for Years after the intervention (WorldState.ActiveEffects).</summary>
    public sealed class LastingSpec
    {
        /// <summary>"PopulationRate" or "VariablePush".</summary>
        public string Kind { get; set; } = "";

        public CoreVariable? Variable { get; set; }

        public string Mag { get; set; } = "";

        public int Sign { get; set; } = 1;

        public double Years { get; set; }

        /// <summary>When the effect ends, the owner civ of the target ends too (if still alive).</summary>
        public bool EndsCiv { get; set; }

        /// <summary>Only cells whose owner civ is older than this stage. Null = no limit.</summary>
        public CivStage? MaxStageExclusive { get; set; }

        /// <summary>Only cells whose owner civ is newer than this stage. Null = no limit.</summary>
        public CivStage? MinStageExclusive { get; set; }

        /// <summary>A sickness the cure intervention can stop (not fallout or a lower birth rate).</summary>
        public bool Disease { get; set; }
    }

    public sealed class EffectSpec
    {
        public EffectMode Mode { get; set; }

        public List<VarEffect> Instant { get; set; } = new List<VarEffect>();

        /// <summary>Share of the instant effect that also hits the neighbouring cells (one ring); 0 = none.</summary>
        public double Spread { get; set; }

        /// <summary>Multiplier of the instant effect by the owner civ's stage; a missing stage = 1.</summary>
        public Dictionary<CivStage, double> EraFactor { get; set; } = new Dictionary<CivStage, double>();

        public List<LastingSpec> Lasting { get; set; } = new List<LastingSpec>();

        /// <summary>Target conditions checked by InterventionAvailability: coast, volcano, not_desert, min_stage_modern, at_war, disease_active.</summary>
        public List<string> Conditions { get; set; } = new List<string>();
    }
}
