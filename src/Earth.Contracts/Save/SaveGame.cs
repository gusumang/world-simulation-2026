using System.Collections.Generic;
using Earth.Contracts.Interventions;
using Newtonsoft.Json;

namespace Earth.Contracts.Save
{
    public enum CheckpointKind
    {
        Event,
        Intervention,
        Manual,
    }

    /// <summary>
    /// A restore point (the "time machine" tree node). Restoring replays the recorded interventions on top of
    /// the stored state; deterministic seeds make that exact.
    /// </summary>
    public sealed class Checkpoint
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; } = "";

        public string? ParentId { get; set; }

        public double Time { get; set; }

        public CheckpointKind Kind { get; set; }

        /// <summary>Reference to the stored state blob (file name or key); null if this checkpoint is replay-only.</summary>
        public string? StateRef { get; set; }

        public List<Intervention> InterventionsSince { get; set; } = new List<Intervention>();
    }

    public sealed class SaveGame
    {
        public int FormatVersion { get; set; }

        public long Seed { get; set; }

        public List<Checkpoint> Checkpoints { get; set; } = new List<Checkpoint>();

        public string ActiveCheckpointId { get; set; } = "";
    }
}
