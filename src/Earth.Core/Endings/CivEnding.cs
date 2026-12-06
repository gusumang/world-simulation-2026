using Earth.Contracts.Rail;

namespace Earth.Core.Endings
{
    public enum EndingPhase
    {
        Pressure,
        Overdue,
        Ended,
        Averted,
    }

    /// <summary>Where one civ stands on its way to the end the rail gives it.</summary>
    public sealed class CivEnding
    {
        public string CivId { get; set; } = "";

        public EndingPhase Phase { get; set; }

        public double StartYear { get; set; }

        /// <summary>Set once Phase is Ended.</summary>
        public double? EndedYear { get; set; }

        public EndMode Mode { get; set; }

        /// <summary>The causal event of the decline or end; empty when none yet.</summary>
        public string CausalId { get; set; } = "";

        public CivEnding Copy()
        {
            return new CivEnding { CivId = CivId, Phase = Phase, StartYear = StartYear, EndedYear = EndedYear, Mode = Mode, CausalId = CausalId };
        }
    }
}
