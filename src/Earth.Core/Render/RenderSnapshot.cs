using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Core.Causality;
using Earth.Contracts.Render;
using Earth.Contracts.Time;
using Earth.Contracts.World;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Render
{
    /// <summary>
    /// Copies the world into an <see cref="IRenderView"/>. The world frame, villages and markers are copied at capture; a
    /// region frame is deep-copied the first time it is asked for (most hosts never ask), so ask before the next Step.
    /// </summary>
    public static class RenderSnapshot
    {
        public static IRenderView Capture(SimWorld world, SimOptions options, IRenderView? previous)
        {
            var seq = (previous?.Seq ?? 0) + 1;
            var before = new Dictionary<string, RegionSummary>(StringComparer.Ordinal);
            if (previous != null)
            {
                foreach (var r in previous.World.Regions)
                {
                    before[r.Id] = r;
                }
            }

            var summaries = new List<RegionSummary>(world.Regions.Count);
            foreach (var region in world.Regions.Values)
            {
                var owner = region.OwnerCivId;
                var stage = (owner == null ? null : world.Civ(owner))?.Stage ?? CivStage.Prehistory;
                var zone = region.Climate?.Zone ?? "";
                var changed = before.TryGetValue(region.Id, out var old) && old.OwnerCivId == owner && old.Stage == stage && old.Zone == zone
                    ? old.ChangedSeq
                    : seq;
                summaries.Add(new RegionSummary
                {
                    Id = region.Id,
                    OwnerCivId = owner,
                    Stage = stage,
                    Population = region.Population,
                    Zone = zone,
                    ChangedSeq = changed,
                });
            }

            var civs = new List<CivFrame>(world.Civs.Count);
            foreach (var c in world.Civs.Values)
            {
                civs.Add(new CivFrame { Id = c.Id, DisplayName = c.Name, CultureId = c.Culture, Stage = c.Stage });
            }

            var frame = new WorldFrame
            {
                Year = world.Year,
                Era = TimeMath.EraOfYear(options.Time, world.Year),
                Seed = world.Seed,
                Regions = summaries,
                Civs = civs,
            };
            var (newEvents, anchor, readAfterAnchor) = ReadNewEvents(world, previous as Snapshot);
            return new Snapshot(seq, frame, world, options.Adjacency, RecentEvents(world), Villages(world), Markers(world, options), newEvents, anchor, readAfterAnchor);
        }

        /// <summary>
        /// Same anchor idea as InterventionTrace: the last event the pruner cannot drop marks where the previous snapshot stopped
        /// reading, and the droppable ones already read after it are remembered by id. No previous snapshot or a lost anchor
        /// (load, time machine) = nothing new, and the anchor moves to the end of the log.
        /// </summary>
        private static (List<CausalEvent> New, CausalEvent? Anchor, HashSet<string> ReadAfter) ReadNewEvents(SimWorld world, Snapshot? previous)
        {
            var all = world.Causality.All;
            var result = new List<CausalEvent>();
            var readAfter = new HashSet<string>(StringComparer.Ordinal);
            var anchor = previous?.Anchor;
            var begin = 0;
            if (previous != null && !ReferenceEquals(previous.Log, world.Causality))
            {
                // A different log (load or time machine), even when the previous snapshot had no anchor.
                previous = null;
                anchor = null;
            }

            if (previous != null)
            {
                if (anchor != null)
                {
                    begin = all.Count;
                    while (begin > 0 && !ReferenceEquals(all[begin - 1], anchor))
                    {
                        begin--;
                    }

                    if (begin == 0)
                    {
                        // Anchor not in this log: a load or time machine. Start over from the end.
                        previous = null;
                        anchor = null;
                    }
                }

                if (previous != null)
                {
                    readAfter.UnionWith(previous.ReadAfterAnchor);
                    for (var i = begin; i < all.Count; i++)
                    {
                        if (!readAfter.Contains(all[i].Id))
                        {
                            result.Add(all[i]);
                        }
                    }
                }
            }

            var last = all.Count - 1;
            while (last >= begin && CausalPruner.Prunable(all[last]))
            {
                last--;
            }

            if (last >= begin)
            {
                anchor = all[last];
                readAfter.Clear();
            }

            for (var i = Math.Max(last + 1, begin); i < all.Count; i++)
            {
                readAfter.Add(all[i].Id);
            }

            return (result, anchor, readAfter);
        }

        private static Dictionary<string, VillageFrame> Villages(SimWorld world)
        {
            var result = new Dictionary<string, VillageFrame>(StringComparer.Ordinal);
            var year = world.Year + world.TickCursorYears;
            foreach (var hold in world.Holds.Values)
            {
                if (!hold.Active)
                {
                    continue;
                }

                var residents = new List<ResidentFrame>();
                foreach (var r in world.ResidentsOf(hold.RegionId))
                {
                    residents.Add(new ResidentFrame { Id = r.Id, ActionId = r.Action ?? "", Age = year - r.BirthYear, IsFemale = r.IsFemale });
                }

                result[hold.RegionId] = new VillageFrame { RegionId = hold.RegionId, Year = year, Residents = residents };
            }

            return result;
        }

        private static List<Marker> Markers(SimWorld world, SimOptions options)
        {
            var result = new List<Marker>();
            var adjacency = options.Adjacency;
            if (adjacency != null)
            {
                foreach (var war in world.Wars.Values)
                {
                    var pairs = adjacency.BorderPairs(world, war.AttackerId, war.DefenderId);
                    if (pairs.Count > 0)
                    {
                        result.Add(new Marker { Kind = MarkerKind.Army, FromRegionId = pairs[0].Item1, ToRegionId = pairs[0].Item2, CivId = war.AttackerId, CausalEventId = war.Id });
                    }
                }

                foreach (var route in world.TradeRoutes.Values)
                {
                    var pairs = adjacency.BorderPairs(world, route.A, route.B);
                    if (pairs.Count > 0)
                    {
                        result.Add(new Marker { Kind = MarkerKind.Caravan, FromRegionId = pairs[0].Item1, ToRegionId = pairs[0].Item2, CivId = route.A, Amount = route.Volume, CausalEventId = route.OpenCausalId });
                    }
                }
            }

            foreach (var f in world.LastMigrationFlows)
            {
                result.Add(new Marker { Kind = MarkerKind.Migrants, FromRegionId = f.Src, ToRegionId = f.Dst, Amount = f.Amount });
            }

            return result;
        }

        private static Dictionary<string, List<string>> RecentEvents(SimWorld world)
        {
            var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            if (world.LastTickFromYear is not double from)
            {
                return result;
            }

            // The log is in time order: only the events from the start of the last tick on.
            var all = world.Causality.All;
            var start = all.Count;
            while (start > 0 && all[start - 1].Time >= from)
            {
                start--;
            }

            for (var i = start; i < all.Count; i++)
            {
                var e = all[i];
                if (e.RegionId == null)
                {
                    continue;
                }

                if (!result.TryGetValue(e.RegionId, out var list))
                {
                    list = new List<string>();
                    result[e.RegionId] = list;
                }

                list.Add(e.Id);
            }

            return result;
        }

        private sealed class Snapshot : IRenderView
        {
            private readonly Dictionary<string, RegionFrame> _regions = new Dictionary<string, RegionFrame>(StringComparer.Ordinal);
            private readonly Dictionary<string, CivState> _civDetails = new Dictionary<string, CivState>(StringComparer.Ordinal);
            private readonly SimWorld _sim;
            private readonly WorldAdjacency? _adjacency;
            private readonly Dictionary<string, List<string>> _recent;
            private readonly Dictionary<string, VillageFrame> _villages;

            public Snapshot(long seq, WorldFrame world, SimWorld sim, WorldAdjacency? adjacency, Dictionary<string, List<string>> recent, Dictionary<string, VillageFrame> villages, List<Marker> markers, List<CausalEvent> newEvents, CausalEvent? anchor, HashSet<string> readAfterAnchor)
            {
                NewEvents = newEvents;
                Log = sim.Causality;
                Anchor = anchor;
                ReadAfterAnchor = readAfterAnchor;
                Seq = seq;
                World = world;
                _sim = sim;
                _adjacency = adjacency;
                _recent = recent;
                _villages = villages;
                Markers = markers;
            }

            public long Seq { get; }

            public WorldFrame World { get; }

            public IReadOnlyList<Marker> Markers { get; }

            public IReadOnlyList<CausalEvent> NewEvents { get; }

            /// <summary>The log this snapshot read; a different log next time means a load or time machine.</summary>
            public CausalLog Log { get; }

            /// <summary>Last event the pruner cannot drop that this snapshot has read (null = none yet).</summary>
            public CausalEvent? Anchor { get; }

            /// <summary>Ids of droppable events already read after the anchor.</summary>
            public HashSet<string> ReadAfterAnchor { get; }

            public CausalEvent? Event(string id) => _sim.Causality.Get(id);

            public IReadOnlyList<CausalEvent> CivEvents(string civId)
            {
                var tag = CivTags.Of(civId);
                var result = new List<CausalEvent>();
                foreach (var e in _sim.Causality.All)
                {
                    if (CivTags.Has(e, tag))
                    {
                        result.Add(e);
                    }
                }

                return result;
            }

            public CivState? CivDetail(string civId)
            {
                if (_civDetails.TryGetValue(civId, out var copy))
                {
                    return copy;
                }

                var civ = _sim.Civ(civId);
                if (civ == null)
                {
                    return null;
                }

                copy = JsonContracts.Load<CivState>(JsonContracts.Save(civ), "RenderSnapshot");
                _civDetails[civId] = copy;
                return copy;
            }

            public RegionFrame? Region(string regionId)
            {
                if (_regions.TryGetValue(regionId, out var frame))
                {
                    return frame;
                }

                if (!_sim.Regions.TryGetValue(regionId, out var region))
                {
                    return null;
                }

                frame = new RegionFrame
                {
                    State = JsonContracts.Load<RegionState>(JsonContracts.Save(region), "RenderSnapshot"),
                    NeighborIds = _adjacency?.NeighborsOf(regionId) ?? Array.Empty<string>(),
                    RecentEventIds = _recent.TryGetValue(regionId, out var ids) ? ids : (IReadOnlyList<string>)Array.Empty<string>(),
                };
                _regions[regionId] = frame;
                return frame;
            }

            public VillageFrame? Village(string regionId) => _villages.TryGetValue(regionId, out var v) ? v : null;
        }
    }
}
