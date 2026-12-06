using System;
using System.Collections.Generic;
using System.Globalization;
using Earth.Contracts;
using Earth.Contracts.Causality;

namespace Earth.Core.Causality
{
    /// <summary>In-memory causal record. Every appended event is validated, so a cause always exists and is not later than its effect.</summary>
    public sealed class CausalLog : ICausalLog
    {
        private const string Path = "CausalLog";

        private readonly Dictionary<string, CausalEvent> _byId = new Dictionary<string, CausalEvent>(StringComparer.Ordinal);
        private readonly List<CausalEvent> _all = new List<CausalEvent>();

        public long Counter { get; set; }

        /// <summary>All events in the order they were appended.</summary>
        public IReadOnlyList<CausalEvent> All => _all;

        public void Append(CausalEvent e)
        {
            if (_byId.ContainsKey(e.Id))
            {
                throw new ContractException(Path, "duplicate event id '" + e.Id + "'");
            }

            CausalEventValidator.Validate(e, Get);
            _byId[e.Id] = e;
            _all.Add(e);
        }

        /// <summary>Gives the event the next "prefix#000001" id and appends it. If validation fails the id is handed back, so a rejected event leaves no trace.</summary>
        public void AppendNew(string prefix, CausalEvent e)
        {
            var saved = Counter;
            e.Id = NextId(prefix);
            try
            {
                Append(e);
            }
            catch
            {
                Counter = saved;
                throw;
            }
        }

        public CausalEvent? Get(string id)
        {
            return _byId.TryGetValue(id, out var e) ? e : null;
        }

        public IReadOnlyList<CausalEvent> CausesOf(string eventId)
        {
            var e = Require(eventId);
            var result = new List<CausalEvent>();
            foreach (var causeId in e.CauseIds)
            {
                result.Add(Require(causeId));
            }

            return result;
        }

        /// <summary>The cause chain walked backwards, nearest causes first, without duplicates, up to maxDepth steps.</summary>
        public IReadOnlyList<CausalEvent> ChainBack(string eventId, int maxDepth)
        {
            var start = Require(eventId);
            var result = new List<CausalEvent>();
            var seen = new HashSet<string>(StringComparer.Ordinal) { start.Id };
            var queue = new Queue<(CausalEvent ev, int depth)>();
            queue.Enqueue((start, 0));

            while (queue.Count > 0)
            {
                var (current, depth) = queue.Dequeue();
                if (depth >= maxDepth)
                {
                    continue;
                }

                foreach (var causeId in current.CauseIds)
                {
                    if (!seen.Add(causeId))
                    {
                        continue;
                    }

                    var cause = Require(causeId);
                    result.Add(cause);
                    queue.Enqueue((cause, depth + 1));
                }
            }

            return result;
        }

        /// <summary>A deterministic id such as "intervention#000001".</summary>
        public string NextId(string prefix)
        {
            Counter++;
            return prefix + "#" + Counter.ToString("D6", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Drops the matching events and takes their ids out of the remaining events' causes, so every cause still exists.
        /// The counter stays, so later ids do not change. Returns how many were dropped.
        /// </summary>
        public int RemoveWhere(Predicate<CausalEvent> drop)
        {
            var gone = new HashSet<string>(StringComparer.Ordinal);
            _all.RemoveAll(e => drop(e) && gone.Add(e.Id));
            if (gone.Count == 0)
            {
                return 0;
            }

            foreach (var id in gone)
            {
                _byId.Remove(id);
            }

            foreach (var e in _all)
            {
                e.CauseIds.RemoveAll(gone.Contains);
            }

            return gone.Count;
        }

        /// <summary>Replaces the whole content (used when restoring a saved state). Events must be in append order.</summary>
        public void Load(IEnumerable<CausalEvent> events, long counter)
        {
            _byId.Clear();
            _all.Clear();
            foreach (var e in events)
            {
                Append(e);
            }

            Counter = counter;
        }

        private CausalEvent Require(string id)
        {
            var e = Get(id);
            if (e == null)
            {
                throw new ContractException(Path, "unknown event id '" + id + "'");
            }

            return e;
        }
    }
}
