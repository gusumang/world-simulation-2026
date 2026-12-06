using System;
using System.Collections.Generic;

namespace Earth.Core.World
{
    /// <summary>Which rail events have fired, were skipped, cancelled or are waiting for the user's decision.</summary>
    public sealed class RailProgress
    {
        public SortedSet<string> Fired { get; set; } = NewSet(null);

        public SortedSet<string> Skipped { get; set; } = NewSet(null);

        public SortedSet<string> Cancelled { get; set; } = NewSet(null);

        public SortedSet<string> Pending { get; set; } = NewSet(null);

        /// <summary>
        /// Events that are due but wait for a precondition that has not been decided yet (for example a decision
        /// point the user has not answered). They are reconsidered on every later tick.
        /// </summary>
        public SortedSet<string> Deferred { get; set; } = NewSet(null);

        /// <summary>
        /// False until the first rail tick. The first tick also processes events dated before the start year, so
        /// nothing is silently dropped.
        /// </summary>
        public bool SweepDone { get; set; }

        /// <summary>Causal event id of the most recently fired rail event ("rail:incheon_landing"), if any.</summary>
        public string? LastFiredCausalId { get; set; }

        /// <summary>Sets are always ordinal-sorted so serialization and hashing are identical on every machine.</summary>
        internal static SortedSet<string> NewSet(IEnumerable<string>? items)
        {
            return new SortedSet<string>(items ?? new string[0], StringComparer.Ordinal);
        }

        internal RailProgress Copy()
        {
            return new RailProgress
            {
                Fired = NewSet(Fired),
                Skipped = NewSet(Skipped),
                Cancelled = NewSet(Cancelled),
                Pending = NewSet(Pending),
                Deferred = NewSet(Deferred),
                SweepDone = SweepDone,
                LastFiredCausalId = LastFiredCausalId,
            };
        }
    }
}
