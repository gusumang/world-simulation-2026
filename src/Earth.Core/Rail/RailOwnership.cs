using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Earth.Contracts.Rail;
using Earth.Contracts.World;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Rail
{
    /// <summary>Sets region owners and civilization stages from the rail for the world's current year.</summary>
    public static class RailOwnership
    {
        private sealed class Index
        {
            public readonly Dictionary<string, OwnershipEntry[]> Ownership = new Dictionary<string, OwnershipEntry[]>(StringComparer.Ordinal);
            public readonly Dictionary<string, (double Year, string[] Sites)> Founding = new Dictionary<string, (double, string[])>(StringComparer.Ordinal);
            public readonly Dictionary<string, double> FinalEnd = new Dictionary<string, double>(StringComparer.Ordinal);
            public readonly Dictionary<string, CivEndingEntry> Endings = new Dictionary<string, CivEndingEntry>(StringComparer.Ordinal);
            public readonly Dictionary<string, CivStageEntry[]> Stages = new Dictionary<string, CivStageEntry[]>(StringComparer.Ordinal);
            public readonly Dictionary<string, double> Influence = new Dictionary<string, double>(StringComparer.Ordinal);
            public readonly Dictionary<string, int> MaxCells = new Dictionary<string, int>(StringComparer.Ordinal);
        }

        // The rail is read-only during a run, so its per-region/per-civ sorted lists are built once.
        private static readonly ConditionalWeakTable<RailData, Index> Cache = new ConditionalWeakTable<RailData, Index>();

        /// <summary>The owner the rail names for a region in a year, or null.</summary>
        public static string? OwnerAt(RailData rail, string regionId, double year)
        {
            return OwnerAt(Cache.GetValue(rail, Build), regionId, year);
        }

        /// <summary>Civilizations the rail gives land to, in ordinal order.</summary>
        public static IReadOnlyList<string> RailCivIds(RailData rail)
        {
            var ids = new List<string>(Cache.GetValue(rail, Build).Founding.Keys);
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>True when the rail gives the civilization land at some time.</summary>
        public static bool IsRailCiv(RailData rail, string civId)
        {
            return Cache.GetValue(rail, Build).Founding.ContainsKey(civId);
        }

        /// <summary>True for a rail civilization before its final end year (always, if its ownership never ends): it leads its region.</summary>
        public static bool InRailTime(RailData rail, string civId, double year)
        {
            return IsRailCiv(rail, civId) && !(FinalEndYear(rail, civId) <= year);
        }

        /// <summary>The civilization's influence score (1 to 10), or null if the rail has none for it.</summary>
        public static double? Influence(RailData rail, string civId)
        {
            return Cache.GetValue(rail, Build).Influence.TryGetValue(civId, out var s) ? s : (double?)null;
        }

        /// <summary>The most cells the rail gives the civilization at the same time (0 if none).</summary>
        public static int MaxCells(RailData rail, string civId)
        {
            return Cache.GetValue(rail, Build).MaxCells.TryGetValue(civId, out var n) ? n : 0;
        }

        /// <summary>The year a civilization first gets land in the rail, or null.</summary>
        public static double? FoundingYear(RailData rail, string civId)
        {
            return Cache.GetValue(rail, Build).Founding.TryGetValue(civId, out var f) ? f.Year : (double?)null;
        }

        /// <summary>The regions the rail gives a civilization in its first year (ordinal order, no duplicates).</summary>
        public static IReadOnlyList<string> FoundingSites(RailData rail, string civId)
        {
            return Cache.GetValue(rail, Build).Founding.TryGetValue(civId, out var f) ? f.Sites : new string[0];
        }

        /// <summary>The last year a civilization holds land in the rail (largest toYear), or null if any of its entries is open or it has none.</summary>
        public static double? FinalEndYear(RailData rail, string civId)
        {
            return Cache.GetValue(rail, Build).FinalEnd.TryGetValue(civId, out var y) ? y : (double?)null;
        }

        /// <summary>The ending the rail records for a civilization, or null.</summary>
        public static CivEndingEntry? EndingOf(RailData rail, string civId)
        {
            return Cache.GetValue(rail, Build).Endings.TryGetValue(civId, out var e) ? e : null;
        }

        /// <summary>Rail civilizations that have a final end year, in ordinal order.</summary>
        public static IReadOnlyList<string> EndingCivIds(RailData rail)
        {
            var ids = new List<string>(Cache.GetValue(rail, Build).FinalEnd.Keys);
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>
        /// The living civilization that keeps a region after the rail has ended it: among the region's entries that ended
        /// at or before the world's year and were the civilization's final end, the latest one whose civilization is alive.
        /// None once the civilization the rail now names for the region is alive, unless interventions fully freed the
        /// holder (docs/endings.md §8).
        /// </summary>
        public static string? HolderAt(SimWorld world, RailData rail, string regionId)
        {
            var index = Cache.GetValue(rail, Build);
            if (!index.Ownership.TryGetValue(regionId, out var entries))
            {
                return null;
            }

            string? holder = null;
            var holderEnd = double.NegativeInfinity;
            foreach (var e in entries)
            {
                if (e.ToYear.HasValue && e.ToYear.Value <= world.Year && e.ToYear.Value > holderEnd
                    && index.FinalEnd.TryGetValue(e.CivId, out var finalEnd) && e.ToYear.Value == finalEnd
                    && world.Civ(e.CivId) != null)
                {
                    holder = e.CivId;
                    holderEnd = e.ToYear.Value;
                }
            }

            if (holder == null)
            {
                return null;
            }

            var railOwner = OwnerAt(index, regionId, world.Year);
            return railOwner != null && railOwner != holder && world.Civ(railOwner) != null && Endings.EndingEngine.Freedom(world, holder) < 1
                ? null
                : holder;
        }

        /// <summary>The stage the rail names for a civilization in a year, or null.</summary>
        public static CivStage? StageAt(RailData rail, string civId, double year)
        {
            if (!Cache.GetValue(rail, Build).Stages.TryGetValue(civId, out var entries))
            {
                return null;
            }

            return LastStartedBy(entries, e => e.Year, year)?.Stage;
        }

        /// <summary>
        /// With <paramref name="emergent"/> the rail only pulls: land of a civilization that has not been founded stays
        /// unowned (and the civilization is not created), and civilization stages are not applied. With
        /// <paramref name="holdEndings"/> (and emergent) a living civilization keeps the cells it held when the rail ended it.
        /// </summary>
        public static void Apply(SimWorld world, RailData rail, bool emergent = false, bool holdEndings = false)
        {
            var index = Cache.GetValue(rail, Build);
            List<string>? dead = null;

            foreach (var region in world.Regions.Values)
            {
                region.OwnerCivId = null;
                var owner = OwnerAt(index, region.Id, world.Year);
                if (emergent && holdEndings)
                {
                    owner = HolderAt(world, rail, region.Id) ?? owner;
                }

                if (emergent && owner != null && world.Civ(owner) == null)
                {
                    owner = null;
                }

                if (owner != null)
                {
                    region.OwnerCivId = owner;

                    // A civilization that owns land must exist in the world so it can be targeted.
                    if (world.Civ(owner) == null)
                    {
                        world.Civs[owner] = new CivState { Id = owner, Name = owner };
                    }
                }

                // A conquest beats the rail: the rail only pulls (see WarEngine.Reclaim).
                if (world.OwnerOverrides.TryGetValue(region.Id, out var over))
                {
                    if (over.Kind == OverrideKind.Settlement && owner != null)
                    {
                        (dead ??= new List<string>()).Add(region.Id);
                    }
                    else if (over.Kind == OverrideKind.Secession && owner != null && owner != over.RailOwnerId)
                    {
                        (dead ??= new List<string>()).Add(region.Id);
                    }
                    else if (world.Civ(over.CivId) != null)
                    {
                        region.OwnerCivId = over.CivId;
                    }
                    else
                    {
                        (dead ??= new List<string>()).Add(region.Id);
                    }
                }
            }

            if (dead != null)
            {
                foreach (var id in dead)
                {
                    world.OwnerOverrides.Remove(id);
                }
            }

            // With emergent civilizations the stage follows technology (StageEngine); the rail only pulls.
            foreach (var pair in emergent ? new Dictionary<string, CivStageEntry[]>() : index.Stages)
            {
                var entry = LastStartedBy(pair.Value, e => e.Year, world.Year);
                if (entry == null)
                {
                    continue;
                }

                var civ = world.Civ(pair.Key);
                if (civ == null)
                {
                    civ = new CivState { Id = pair.Key, Name = pair.Key };
                    world.Civs[pair.Key] = civ;
                }

                civ.Stage = entry.Stage;
            }
        }

        private static string? OwnerAt(Index index, string regionId, double year)
        {
            if (!index.Ownership.TryGetValue(regionId, out var entries))
            {
                return null;
            }

            var entry = LastStartedBy(entries, e => e.FromYear, year);
            return entry != null && (entry.ToYear == null || year < entry.ToYear.Value) ? entry.CivId : null;
        }

        private static Index Build(RailData rail)
        {
            var index = new Index();
            foreach (var group in Group(rail.Ownership, o => o.RegionId))
            {
                var list = group.Value;
                list.Sort((a, b) => a.FromYear.CompareTo(b.FromYear));
                index.Ownership[group.Key] = list.ToArray();
            }

            foreach (var group in Group(rail.Ownership, o => o.CivId))
            {
                var first = double.PositiveInfinity;
                foreach (var o in group.Value)
                {
                    first = Math.Min(first, o.FromYear);
                }

                var open = false;
                var last = double.NegativeInfinity;
                foreach (var o in group.Value)
                {
                    if (o.ToYear.HasValue)
                    {
                        last = Math.Max(last, o.ToYear.Value);
                    }
                    else
                    {
                        open = true;
                    }
                }

                if (!open)
                {
                    index.FinalEnd[group.Key] = last;
                }

                var sites = new SortedSet<string>(StringComparer.Ordinal);
                foreach (var o in group.Value)
                {
                    if (o.FromYear == first)
                    {
                        sites.Add(o.RegionId);
                    }
                }

                index.Founding[group.Key] = (first, new List<string>(sites).ToArray());

                // Most entries open at once: an entry counts from its fromYear up to (not including) its toYear.
                var changes = new List<(double Year, int Delta)>();
                foreach (var o in group.Value)
                {
                    changes.Add((o.FromYear, 1));
                    if (o.ToYear.HasValue)
                    {
                        changes.Add((o.ToYear.Value, -1));
                    }
                }

                changes.Sort((a, b) => a.Year != b.Year ? a.Year.CompareTo(b.Year) : a.Delta.CompareTo(b.Delta));
                int held = 0, most = 0;
                foreach (var c in changes)
                {
                    held += c.Delta;
                    most = Math.Max(most, held);
                }

                index.MaxCells[group.Key] = most;
            }

            foreach (var e in rail.Influence)
            {
                index.Influence[e.CivId] = e.Score;
            }

            foreach (var e in rail.Endings)
            {
                index.Endings[e.CivId] = e;
            }

            foreach (var group in Group(rail.CivStages, s => s.CivId))
            {
                var list = group.Value;
                list.Sort((a, b) => a.Year.CompareTo(b.Year));
                index.Stages[group.Key] = list.ToArray();
            }

            return index;
        }

        private static Dictionary<string, List<T>> Group<T>(List<T> items, Func<T, string> key)
        {
            var result = new Dictionary<string, List<T>>(StringComparer.Ordinal);
            foreach (var item in items)
            {
                var k = key(item);
                if (!result.TryGetValue(k, out var list))
                {
                    list = new List<T>();
                    result[k] = list;
                }

                list.Add(item);
            }

            return result;
        }

        /// <summary>The last entry (sorted ascending by start) whose start is at or before the year, or null.</summary>
        private static T? LastStartedBy<T>(T[] sorted, Func<T, double> start, double year) where T : class
        {
            var lo = 0;
            var hi = sorted.Length - 1;
            T? found = null;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                if (start(sorted[mid]) <= year)
                {
                    found = sorted[mid];
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            return found;
        }
    }
}
