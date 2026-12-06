using System.Collections.Generic;
using Newtonsoft.Json;

namespace Earth.Contracts.Interventions
{
    /// <summary>A concrete intervention the user applied.</summary>
    public sealed class Intervention
    {
        [JsonProperty(Required = Required.Always)]
        public string DefId { get; set; } = "";

        public TargetKind Target { get; set; }

        public string? TargetId { get; set; }

        /// <summary>Further targets of the same kind besides <see cref="TargetId"/> (e.g. the partners of an alliance). Empty for most interventions.</summary>
        public List<string> ExtraTargetIds { get; set; } = new List<string>();

        /// <summary>0..1.</summary>
        public double Strength { get; set; }

        public double Time { get; set; }

        /// <summary>True when applied while a historical event is in progress (effect is amplified).</summary>
        public bool DuringHistoricalEvent { get; set; }
    }
}
