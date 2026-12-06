using System.Collections.Generic;

namespace Earth.Core.Sim
{
    public sealed class StepResult
    {
        public double FromYear { get; set; }

        public double ToYear { get; set; }

        /// <summary>Index of the tick that was just executed (0-based).</summary>
        public long TickIndex { get; set; }

        public List<string> FiredRailEventIds { get; } = new List<string>();

        public List<PauseRequest> NewPauses { get; } = new List<PauseRequest>();

        public bool Finished { get; set; }

        /// <summary>True when only part of a world tick ran (a region is held, so the tick is split into sotick pieces).</summary>
        public bool IsPartial { get; set; }
    }
}
