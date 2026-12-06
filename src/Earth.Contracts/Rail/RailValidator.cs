using System.Collections.Generic;
using System.Linq;

namespace Earth.Contracts.Rail
{
    public static class RailValidator
    {
        public static void Validate(RailData d, string sourceName)
        {
            var byId = new Dictionary<string, RailEvent>();
            foreach (var e in d.Events)
            {
                if (byId.ContainsKey(e.Id))
                {
                    throw new ContractException(sourceName, "duplicate event id '" + e.Id + "'");
                }

                byId[e.Id] = e;
            }

            foreach (var e in d.Events)
            {
                var civs = new HashSet<string>();
                foreach (var c in e.CivIds)
                {
                    if (!civs.Add(c))
                    {
                        throw new ContractException(sourceName, "event '" + e.Id + "': duplicate civIds entry '" + c + "'");
                    }
                }

                foreach (var c in e.LoserCivIds)
                {
                    if (!civs.Contains(c))
                    {
                        throw new ContractException(sourceName, "event '" + e.Id + "': loserCivIds entry '" + c + "' is not in civIds");
                    }
                }

                if (!(e.Pull >= 0 && e.Pull <= 1))
                {
                    throw new ContractException(sourceName, "event '" + e.Id + "': pull must be between 0 and 1, got " + e.Pull);
                }

                foreach (var p in e.Effects.Concat(e.FlipEffects))
                {
                    if (double.IsNaN(p.Delta) || double.IsInfinity(p.Delta))
                    {
                        throw new ContractException(sourceName, "event '" + e.Id + "': effect on " + p.Variable + " has a non-finite delta");
                    }
                }

                foreach (var c in e.Conditions)
                {
                    if (double.IsNaN(c.Weight) || double.IsInfinity(c.Weight))
                    {
                        throw new ContractException(sourceName, "event '" + e.Id + "': condition on " + c.Variable + " has a non-finite weight");
                    }
                }

                if (e.FlipEffects.Count > 0 && !e.IsDecisionPoint)
                {
                    throw new ContractException(sourceName, "event '" + e.Id + "': flipEffects need isDecisionPoint");
                }

                foreach (var id in e.PreconditionIds)
                {
                    if (!byId.ContainsKey(id))
                    {
                        throw new ContractException(sourceName, "event '" + e.Id + "': unknown precondition '" + id + "'");
                    }
                }

                foreach (var id in e.ConsequenceIds)
                {
                    if (!byId.ContainsKey(id))
                    {
                        throw new ContractException(sourceName, "event '" + e.Id + "': unknown consequence '" + id + "'");
                    }
                }
            }

            CheckNoPreconditionCycle(byId, sourceName);
            CheckOwnership(d.Ownership, sourceName);
            foreach (var o in d.Ownership)
            {
                CheckCause(o.CauseEventId, "ownership of '" + o.RegionId + "' by '" + o.CivId + "'", byId, sourceName);
            }

            foreach (var e in d.Endings)
            {
                CheckCause(e.CauseEventId, "ending of civilization '" + e.CivId + "'", byId, sourceName);
            }

            CheckEndings(d, sourceName);
            CheckInfluence(d, sourceName);
        }

        private static void CheckInfluence(RailData d, string sourceName)
        {
            var owners = new HashSet<string>(d.Ownership.Select(o => o.CivId));
            var seen = new HashSet<string>();
            foreach (var e in d.Influence)
            {
                if (!seen.Add(e.CivId))
                {
                    throw new ContractException(sourceName, "duplicate influence for civilization '" + e.CivId + "'");
                }

                if (!owners.Contains(e.CivId))
                {
                    throw new ContractException(sourceName, "influence for civilization '" + e.CivId + "' has no ownership in the rail");
                }

                if (!(e.Score >= 1 && e.Score <= 10))
                {
                    throw new ContractException(sourceName, "influence for civilization '" + e.CivId + "' must be between 1 and 10, got " + e.Score);
                }
            }
        }

        private static void CheckCause(string? causeEventId, string what, Dictionary<string, RailEvent> byId, string sourceName)
        {
            if (causeEventId != null && !(byId.TryGetValue(causeEventId, out var cause) && cause.IsDecisionPoint))
            {
                throw new ContractException(sourceName, what + ": causeEventId '" + causeEventId + "' is not a decision-point event");
            }
        }

        private static void CheckEndings(RailData d, string sourceName)
        {
            var open = new Dictionary<string, bool>();
            foreach (var o in d.Ownership)
            {
                open.TryGetValue(o.CivId, out var wasOpen);
                open[o.CivId] = wasOpen || !o.ToYear.HasValue;
            }

            var seen = new HashSet<string>();
            foreach (var e in d.Endings)
            {
                if (!seen.Add(e.CivId))
                {
                    throw new ContractException(sourceName, "duplicate ending for civilization '" + e.CivId + "'");
                }

                if (!open.TryGetValue(e.CivId, out var isOpen))
                {
                    throw new ContractException(sourceName, "ending for civilization '" + e.CivId + "' has no ownership in the rail");
                }

                if (isOpen)
                {
                    throw new ContractException(sourceName, "ending for civilization '" + e.CivId + "': its ownership never ends (an entry has no toYear)");
                }
            }
        }

        private static void CheckNoPreconditionCycle(Dictionary<string, RailEvent> byId, string sourceName)
        {
            // 0 = unvisited, 1 = on the current path, 2 = done.
            var state = new Dictionary<string, int>();
            foreach (var id in byId.Keys)
            {
                Visit(id, byId, state, sourceName);
            }
        }

        private static void Visit(string id, Dictionary<string, RailEvent> byId, Dictionary<string, int> state, string sourceName)
        {
            state.TryGetValue(id, out var s);
            if (s == 2)
            {
                return;
            }

            if (s == 1)
            {
                throw new ContractException(sourceName, "precondition cycle involving event '" + id + "'");
            }

            state[id] = 1;
            foreach (var pre in byId[id].PreconditionIds)
            {
                Visit(pre, byId, state, sourceName);
            }

            state[id] = 2;
        }

        private static void CheckOwnership(List<OwnershipEntry> entries, string sourceName)
        {
            foreach (var group in entries.GroupBy(o => o.RegionId))
            {
                var ordered = group.OrderBy(o => o.FromYear).ToList();
                for (var i = 0; i < ordered.Count; i++)
                {
                    var current = ordered[i];
                    if (current.ToYear.HasValue && current.ToYear.Value <= current.FromYear)
                    {
                        throw new ContractException(sourceName, "region '" + group.Key + "': toYear " + current.ToYear + " must be after fromYear " + current.FromYear);
                    }

                    if (i > 0)
                    {
                        var previous = ordered[i - 1];
                        var previousEnd = previous.ToYear ?? double.PositiveInfinity;
                        if (current.FromYear < previousEnd)
                        {
                            throw new ContractException(sourceName, "region '" + group.Key + "': ownership by '" + previous.CivId + "' and '" + current.CivId + "' overlaps");
                        }
                    }
                }
            }
        }
    }
}
