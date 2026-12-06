using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Rail;

namespace Earth.Core.Rail
{
    /// <summary>The rail with the land changes of cancelled decision points held back (event-outcome design 6-3).</summary>
    public static class EffectiveRail
    {
        /// <summary>
        /// Delays by <paramref name="holdYears"/> each ownership that starts because of a cancelled event and each final
        /// end of a civilization whose ending a cancelled event causes; the entry that ended at the delayed boundary is
        /// extended (at most <paramref name="holdYears"/>). Events, stages, endings and influence are shared with the original rail
        /// and changed entries are copies. With no linked entry the original rail is returned, so its cached index is reused.
        /// </summary>
        public static RailData Build(RailData rail, IReadOnlyCollection<string> cancelled, double holdYears = 100)
        {
            if (cancelled.Count == 0)
            {
                return rail;
            }

            var isCancelled = new HashSet<string>(cancelled, StringComparer.Ordinal);
            var byRegion = rail.Ownership.ToLookup(o => o.RegionId, StringComparer.Ordinal);

            // A delay moves one boundary of a region: Entry starts there (IsStart) or, with no successor, ends there.
            var delays = new List<(OwnershipEntry Entry, double Year, bool IsStart)>();
            foreach (var o in rail.Ownership)
            {
                if (o.CauseEventId != null && isCancelled.Contains(o.CauseEventId))
                {
                    delays.Add((o, o.FromYear, true));
                }
            }

            foreach (var ending in rail.Endings)
            {
                if (ending.CauseEventId == null || !isCancelled.Contains(ending.CauseEventId)
                    || !(RailOwnership.FinalEndYear(rail, ending.CivId) is double end))
                {
                    continue;
                }

                foreach (var x in rail.Ownership)
                {
                    if (x.CivId == ending.CivId && x.ToYear == end)
                    {
                        var next = byRegion[x.RegionId].FirstOrDefault(o => o.FromYear == end);
                        delays.Add(next != null
                            ? (next, end, true)
                            : (x, end, false));
                    }
                }
            }

            if (delays.Count == 0)
            {
                return rail;
            }

            // Latest boundary first in each region, so a chain of delays does not depend on how events are named.
            delays.Sort((a, b) =>
            {
                var c = string.CompareOrdinal(a.Entry.RegionId, b.Entry.RegionId);
                if (c == 0) c = b.Year.CompareTo(a.Year);
                return c != 0 ? c : string.CompareOrdinal(a.Entry.CivId, b.Entry.CivId);
            });

            // Original entry -> its changed copy; the original rail's entries are never modified.
            var copies = new Dictionary<OwnershipEntry, OwnershipEntry>();
            var removed = new HashSet<OwnershipEntry>();
            OwnershipEntry Current(OwnershipEntry o) => copies.TryGetValue(o, out var c) ? c : o;
            OwnershipEntry Copy(OwnershipEntry o)
            {
                if (!copies.TryGetValue(o, out var c))
                {
                    c = new OwnershipEntry { RegionId = o.RegionId, CivId = o.CivId, FromYear = o.FromYear, ToYear = o.ToYear, CauseEventId = o.CauseEventId };
                    copies[o] = c;
                }

                return c;
            }

            // A boundary linked to several cancelled events (e.g. an ending and its successor's start) moves once.
            var done = new HashSet<(OwnershipEntry, bool)>();
            foreach (var d in delays)
            {
                if (!done.Add((d.Entry, d.IsStart)))
                {
                    continue;
                }

                var cell = byRegion[d.Entry.RegionId];
                var extendTo = d.Year + holdYears;
                var kept = false;
                if (d.IsStart)
                {
                    var to = Current(d.Entry).ToYear;
                    if (to.HasValue && to.Value <= extendTo)
                    {
                        removed.Add(d.Entry);
                    }
                    else
                    {
                        Copy(d.Entry).FromYear = extendTo;
                        kept = true;
                    }
                }

                // Without the delayed entry the extension stops at the region's next remaining start, if earlier.
                if (!kept)
                {
                    foreach (var o in cell)
                    {
                        var from = Current(o).FromYear;
                        if (!removed.Contains(o) && from > d.Year && from < extendTo)
                        {
                            extendTo = from;
                        }
                    }
                }

                foreach (var o in cell)
                {
                    if (!removed.Contains(o) && Current(o).ToYear == d.Year)
                    {
                        Copy(o).ToYear = extendTo;
                    }
                }
            }

            if (copies.Count == 0 && removed.Count == 0)
            {
                return rail;
            }

            var ownership = new List<OwnershipEntry>(rail.Ownership.Count);
            foreach (var o in rail.Ownership)
            {
                if (!removed.Contains(o))
                {
                    ownership.Add(Current(o));
                }
            }

            return new RailData
            {
                Events = rail.Events,
                Ownership = ownership,
                CivStages = rail.CivStages,
                Endings = rail.Endings,
                Influence = rail.Influence,
            };
        }

        /// <summary>Civilizations (ordinal) that hold some region in some year in <paramref name="after"/> but not in <paramref name="before"/>.</summary>
        public static SortedSet<string> GainedCivs(RailData before, RailData after)
        {
            var gained = new SortedSet<string>(StringComparer.Ordinal);
            if (before == after)
            {
                return gained;
            }

            var held = new Dictionary<(string Region, string Civ), List<OwnershipEntry>>();
            foreach (var o in before.Ownership)
            {
                if (!held.TryGetValue((o.RegionId, o.CivId), out var list))
                {
                    list = new List<OwnershipEntry>();
                    held[(o.RegionId, o.CivId)] = list;
                }

                list.Add(o);
            }

            foreach (var list in held.Values)
            {
                list.Sort((a, b) => a.FromYear.CompareTo(b.FromYear));
            }

            foreach (var o in after.Ownership)
            {
                // Walk the civilization's earlier intervals in the region as far as they cover this entry without a gap.
                var covered = o.FromYear;
                if (held.TryGetValue((o.RegionId, o.CivId), out var list))
                {
                    foreach (var h in list)
                    {
                        if (h.FromYear <= covered && (h.ToYear ?? double.PositiveInfinity) > covered)
                        {
                            covered = h.ToYear ?? double.PositiveInfinity;
                        }
                    }
                }

                if (covered < (o.ToYear ?? double.PositiveInfinity))
                {
                    gained.Add(o.CivId);
                }
            }

            return gained;
        }
    }
}
