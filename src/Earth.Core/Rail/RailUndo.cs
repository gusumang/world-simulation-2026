using System;
using System.Collections.Generic;
using Earth.Contracts.Rail;

namespace Earth.Core.Rail
{
    /// <summary>Events the user took out of history (event-outcome design 6-2).</summary>
    public static class RailUndo
    {
        /// <summary>
        /// The cancelled events plus every event whose preconditions (at least one) were all undone, repeated until
        /// nothing is added (a closure, so the order of events does not matter).
        /// </summary>
        public static SortedSet<string> Undone(IReadOnlyList<RailEvent> events, IEnumerable<string> cancelled)
        {
            var undone = new SortedSet<string>(cancelled, StringComparer.Ordinal);
            var added = true;
            while (added)
            {
                added = false;
                foreach (var e in events)
                {
                    if (!undone.Contains(e.Id) && e.PreconditionIds.Count > 0 && e.PreconditionIds.TrueForAll(undone.Contains))
                    {
                        undone.Add(e.Id);
                        added = true;
                    }
                }
            }

            return undone;
        }
    }
}
