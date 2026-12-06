using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Core.Causality;
using Earth.Core.World;

namespace Earth.Core.Sim
{
    /// <summary>A new causal event whose cause chain reaches a traced intervention or answered event.</summary>
    public sealed class TracedEvent
    {
        public string EventId { get; set; } = "";

        public string? RegionId { get; set; }

        public string Kind { get; set; } = "";

        /// <summary>The traced intervention or event it descends from.</summary>
        public string RootId { get; set; } = "";
    }

    /// <summary>
    /// Follows where interventions spread (design §8-2): after each step, only the causal events added since the last
    /// <see cref="Observe"/> are read, and an event is a descendant when one of its causes is. Read-only: the world is unchanged.
    /// The pruner may drop old migration flows and unheld trade deals anywhere in the log, so the place where reading stopped
    /// is kept as the last event it cannot drop, plus the ids of droppable events already read after it.
    /// </summary>
    public sealed class InterventionTrace
    {
        private readonly SimWorld _world;
        private readonly int _maxTicks;
        private readonly SortedDictionary<string, (long Start, HashSet<string> Family)> _roots =
            new SortedDictionary<string, (long, HashSet<string>)>(StringComparer.Ordinal);

        private readonly HashSet<string> _readAfterAnchor = new HashSet<string>(StringComparer.Ordinal);
        private CausalEvent? _anchor;

        /// <param name="maxTicks">World ticks each root is traced for (design §12: 50).</param>
        public InterventionTrace(SimWorld world, int maxTicks = 50)
        {
            _world = world;
            _maxTicks = maxTicks;
            MoveAnchor(world.Causality.All, 0, world.Causality.All.Count);
        }

        /// <summary>Starts tracing a causal event (an intervention, or "rail:&lt;id&gt;" of an answered event). Call it before the next Observe.</summary>
        public void Track(string rootCausalId, long tick)
        {
            _roots[rootCausalId] = (tick, new HashSet<string>(StringComparer.Ordinal) { rootCausalId });
        }

        public bool IsTracking(string rootCausalId)
        {
            return _roots.ContainsKey(rootCausalId);
        }

        /// <summary>The descendants among the events added since the last call (one line per root), then ends roots traced for maxTicks.</summary>
        public List<TracedEvent> Observe(long tick)
        {
            var found = new List<TracedEvent>();
            var all = _world.Causality.All;
            var start = TailStart(all);
            for (var i = start; i < all.Count; i++)
            {
                var e = all[i];
                if (_readAfterAnchor.Contains(e.Id))
                {
                    continue;
                }

                foreach (var root in _roots)
                {
                    var family = root.Value.Family;
                    if (!family.Contains(e.Id) && HasCauseIn(e, family))
                    {
                        family.Add(e.Id);
                        found.Add(new TracedEvent { EventId = e.Id, RegionId = e.RegionId, Kind = e.Kind, RootId = root.Key });
                    }
                }
            }

            MoveAnchor(all, start, all.Count);

            List<string>? ended = null;
            foreach (var root in _roots)
            {
                if (tick - root.Value.Start >= _maxTicks)
                {
                    (ended ??= new List<string>()).Add(root.Key);
                }
            }

            ended?.ForEach(id => _roots.Remove(id));

            return found;
        }

        private static bool HasCauseIn(CausalEvent e, HashSet<string> family)
        {
            foreach (var cause in e.CauseIds)
            {
                if (family.Contains(cause))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Index right after the anchor (0 when there is none yet).</summary>
        private int TailStart(IReadOnlyList<CausalEvent> all)
        {
            var i = all.Count;
            while (i > 0 && !ReferenceEquals(all[i - 1], _anchor))
            {
                i--;
            }

            return i;
        }

        private void MoveAnchor(IReadOnlyList<CausalEvent> all, int from, int to)
        {
            var last = to - 1;
            while (last >= from && CausalPruner.Prunable(all[last]))
            {
                last--;
            }

            if (last >= from)
            {
                _anchor = all[last];
                _readAfterAnchor.Clear();
            }

            for (var i = Math.Max(last + 1, from); i < to; i++)
            {
                _readAfterAnchor.Add(all[i].Id);
            }
        }
    }
}
