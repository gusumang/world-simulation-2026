using System.Collections.Generic;

namespace Earth.Contracts.Causality
{
    /// <summary>The causal record store. The implementation lives in the simulation core (Plan 2).</summary>
    public interface ICausalLog
    {
        void Append(CausalEvent e);

        /// <summary>Direct causes of an event.</summary>
        IReadOnlyList<CausalEvent> CausesOf(string eventId);

        /// <summary>The cause chain walked backwards, up to maxDepth steps.</summary>
        IReadOnlyList<CausalEvent> ChainBack(string eventId, int maxDepth);
    }
}
