using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Contracts.Interventions;
using Earth.Contracts.Rail;
using Earth.Contracts.World;
using Earth.Core.Causality;
using Earth.Core.Engine;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Rail
{
    public sealed class RailTickResult
    {
        public List<string> FiredEventIds { get; } = new List<string>();

        public List<string> SkippedEventIds { get; } = new List<string>();

        public List<PauseRequest> Pauses { get; } = new List<PauseRequest>();
    }

    /// <summary>
    /// Plays the history rail. History is a pull, not a script: an event happens with probability
    /// Pull x fidelity (from its own random stream), an event whose preconditions did not happen is
    /// blocked, and a decision point is not fired until the user resolves it.
    /// An event whose precondition is not decided yet (it is later in the same tick, or it is a decision
    /// point waiting for the user) WAITS and is reconsidered later; it is only blocked when a precondition
    /// is known not to have happened. A decision point is different (event-outcome design 6-2): it is blocked only
    /// when the user undid it (<see cref="RailUndo"/>), waits up to <see cref="WaitYears"/> for the civilizations
    /// it needs, and otherwise passes without a window. Progress is kept in world.Rail, so the runner holds no state
    /// (only a cache of the undone set, keyed on Cancelled) and checkpoints restore it exactly.
    /// </summary>
    public sealed class RailRunner
    {
        /// <summary>How long after its year a decision point waits for missing civilizations.</summary>
        public const double WaitYears = 30;

        private enum Readiness
        {
            Ready,
            Wait,
            Blocked,
            ActorsMissing,
        }

        private readonly RailData _rail;
        private readonly List<RailEvent> _events;
        private readonly Dictionary<string, RailEvent> _byId = new Dictionary<string, RailEvent>(StringComparer.Ordinal);
        private readonly double _fidelity;
        private readonly ClampPolicy _clamp;
        private readonly LayerConfig _layers;
        private string[]? _undoneKey;
        private SortedSet<string> _undone = new SortedSet<string>(StringComparer.Ordinal);

        public RailRunner(RailData rail, double historyFidelity = 1.0, ClampPolicy? clamp = null, LayerConfig? layers = null)
        {
            if (double.IsNaN(historyFidelity) || historyFidelity < 0 || historyFidelity > 1)
            {
                throw new ContractException("RailRunner", "historyFidelity must be between 0 and 1, got " + historyFidelity);
            }

            _fidelity = historyFidelity;
            _clamp = clamp ?? new ClampPolicy();
            _layers = layers ?? LayerConfig.Default();
            _rail = rail;
            _events = new List<RailEvent>(rail.Events);
            _events.Sort(Compare);
            foreach (var e in _events)
            {
                _byId[e.Id] = e;
            }
        }

        /// <summary>
        /// Processes the events dated in [fromYear, toYear) (or up to toYear when inclusiveEnd, used on the final
        /// tick) plus events that are still waiting from earlier ticks. The very first call also sweeps events
        /// dated before fromYear.
        /// </summary>
        public RailTickResult Advance(SimWorld world, double fromYear, double toYear, bool inclusiveEnd = false)
        {
            var result = new RailTickResult();
            var progress = world.Rail;
            var lower = progress.SweepDone ? fromYear : double.NegativeInfinity;
            progress.SweepDone = true;

            var open = CollectOpenEvents(progress, lower, toYear, inclusiveEnd);

            var progressMade = true;
            while (progressMade && open.Count > 0)
            {
                progressMade = false;
                for (var i = 0; i < open.Count; i++)
                {
                    var e = open[i];
                    var readiness = Evaluate(world, e, out var causes);
                    if (readiness == Readiness.Wait)
                    {
                        continue;
                    }

                    Decide(world, e, readiness, causes, result);
                    progress.Deferred.Remove(e.Id);
                    open.RemoveAt(i);
                    i--;
                    progressMade = true;
                }
            }

            foreach (var waiting in open)
            {
                progress.Deferred.Add(waiting.Id);
            }

            return result;
        }

        /// <summary>The user's answer to a decision point: flip=false lets history happen, flip=true reverses it.</summary>
        public void Resolve(SimWorld world, string railEventId, bool flip)
        {
            Resolve(world, railEventId, flip ? PauseAnswer.Reverse : PauseAnswer.Keep);
        }

        /// <summary>
        /// Keep: history happens. Cancel: it does not (dependents are blocked), no effects. Reverse: Cancel plus FlipEffects.
        /// Scale: it happens with Effects times the answer's strength.
        /// </summary>
        public void Resolve(SimWorld world, string railEventId, PauseAnswer answer)
        {
            if (!world.Rail.Pending.Contains(railEventId) || !_byId.TryGetValue(railEventId, out var e))
            {
                throw new ContractException("RailRunner", "no pending decision point '" + railEventId + "'");
            }

            world.Rail.Pending.Remove(railEventId);
            Evaluate(world, e, out var causes);
            if (answer.Kind == PauseAnswerKind.Cancel || answer.Kind == PauseAnswerKind.Reverse)
            {
                world.Rail.Cancelled.Add(railEventId);
                Log(world, e, "rail.reversed", causes);
                if (answer.Kind == PauseAnswerKind.Reverse)
                {
                    RailEffects.Apply(world, e, e.FlipEffects, _clamp, _layers);
                }
            }
            else
            {
                Fire(world, e, causes, answer.Strength);
            }
        }

        private static int Compare(RailEvent a, RailEvent b)
        {
            var byYear = a.Year.CompareTo(b.Year);
            return byYear != 0 ? byYear : string.CompareOrdinal(a.Id, b.Id);
        }

        /// <summary>Unhandled events that are due: those in the window plus the deferred ones, in (Year, Id) order.</summary>
        private List<RailEvent> CollectOpenEvents(RailProgress progress, double lower, double toYear, bool inclusiveEnd)
        {
            var start = FirstIndexAtOrAfter(lower);
            var open = new List<RailEvent>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (var i = start; i < _events.Count; i++)
            {
                var e = _events[i];
                if (e.Year > toYear || (e.Year == toYear && !inclusiveEnd))
                {
                    break;
                }

                if (!Handled(progress, e.Id) && seen.Add(e.Id))
                {
                    open.Add(e);
                }
            }

            foreach (var id in progress.Deferred)
            {
                if (_byId.TryGetValue(id, out var e) && !Handled(progress, id) && seen.Add(id))
                {
                    open.Add(e);
                }
            }

            open.Sort(Compare);
            return open;
        }

        private int FirstIndexAtOrAfter(double year)
        {
            var lo = 0;
            var hi = _events.Count;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (_events[mid].Year < year)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid;
                }
            }

            return lo;
        }

        private Readiness Evaluate(SimWorld world, RailEvent e, out List<string> firedCauses)
        {
            var progress = world.Rail;
            firedCauses = new List<string>();
            var decision = e.IsDecisionPoint;
            if (decision && Undone(progress).Contains(e.Id))
            {
                return Readiness.Blocked;
            }

            var blocked = false;
            var waiting = false;

            foreach (var preId in e.PreconditionIds)
            {
                if (!_byId.TryGetValue(preId, out var pre) || pre.Year > e.Year)
                {
                    // Unknown, or dated after the event: it cannot have caused it. Only the undone set blocks a decision point.
                    blocked = true;
                }
                else if (progress.Fired.Contains(preId))
                {
                    firedCauses.Add("rail:" + preId);
                }
                else if (progress.Skipped.Contains(preId) || progress.Cancelled.Contains(preId))
                {
                    blocked = true;
                }
                else
                {
                    waiting = true;
                }
            }

            if (blocked && !decision)
            {
                return Readiness.Blocked;
            }

            if (waiting)
            {
                return Readiness.Wait;
            }

            return decision ? Actors(world, e) : Readiness.Ready;
        }

        /// <summary>
        /// A decision point needs the civilizations in CivIds that the original rail founds before its year. Ready when
        /// all are alive; it waits while one is missing, none has ended and the world is within WaitYears of its year.
        /// </summary>
        private Readiness Actors(SimWorld world, RailEvent e)
        {
            var missing = false;
            foreach (var c in e.CivIds)
            {
                if (!(RailOwnership.FoundingYear(_rail, c) < e.Year) || world.Civ(c) != null)
                {
                    continue;
                }

                if (world.EndedCivs.ContainsKey(c))
                {
                    return Readiness.ActorsMissing;
                }

                missing = true;
            }

            if (!missing)
            {
                return Readiness.Ready;
            }

            return world.Year < e.Year + WaitYears ? Readiness.Wait : Readiness.ActorsMissing;
        }

        /// <summary>The undone set for the progress's Cancelled, recomputed only when Cancelled differs from the last call.</summary>
        private SortedSet<string> Undone(RailProgress progress)
        {
            if (_undoneKey == null || !_undoneKey.SequenceEqual(progress.Cancelled))
            {
                _undoneKey = new string[progress.Cancelled.Count];
                progress.Cancelled.CopyTo(_undoneKey);
                _undone = RailUndo.Undone(_events, progress.Cancelled);
            }

            return _undone;
        }

        private void Decide(SimWorld world, RailEvent e, Readiness readiness, List<string> causes, RailTickResult result)
        {
            var progress = world.Rail;
            if (readiness == Readiness.Blocked || readiness == Readiness.ActorsMissing)
            {
                var missing = readiness == Readiness.ActorsMissing;
                progress.Skipped.Add(e.Id);
                result.SkippedEventIds.Add(e.Id);
                Log(world, e, missing ? "rail.skipped" : "rail.blocked", causes, missing ? "actors_missing" : null);
            }
            else if (e.IsDecisionPoint)
            {
                // One that waited past its own tick opens in the world's year.
                var year = progress.Deferred.Contains(e.Id) ? world.Year : e.Year;
                progress.Pending.Add(e.Id);
                result.Pauses.Add(new PauseRequest
                {
                    Id = "decision:" + e.Id,
                    Kind = PauseKind.DecisionPoint,
                    RailEventId = e.Id,
                    RegionId = e.RegionIds.Count > 0 ? e.RegionIds[0] : null,
                    Year = year,
                    Reason = e.NameKo,
                    CausalEventId = "rail:" + e.Id,
                });
            }
            else
            {
                var chance = Chance(world, e, _fidelity);
                var draw = world.Rng.Get("rail:" + e.Id).NextDouble();
                if (draw < chance)
                {
                    Fire(world, e, causes);
                    result.FiredEventIds.Add(e.Id);
                }
                else
                {
                    progress.Skipped.Add(e.Id);
                    result.SkippedEventIds.Add(e.Id);
                    Log(world, e, "rail.skipped", causes);
                }
            }
        }

        /// <summary>
        /// (Pull + sum of Weight x (average of Variable over the event's existing regions - 0.5)) x fidelity, within 0..1.
        /// With no existing region the conditions add nothing.
        /// </summary>
        public static double Chance(SimWorld world, RailEvent e, double fidelity)
        {
            var shift = 0.0;
            var regions = RailEffects.EventRegions(world, e);
            if (regions.Count > 0)
            {
                foreach (var c in e.Conditions)
                {
                    var sum = 0.0;
                    foreach (var r in regions)
                    {
                        sum += r.Variables.TryGetValue(c.Variable, out var x) ? x : 0.5;
                    }

                    shift += c.Weight * (sum / regions.Count - 0.5);
                }
            }

            return Math.Min(Math.Max((e.Pull + shift) * fidelity, 0.0), 1.0);
        }

        private static bool Handled(RailProgress p, string id)
        {
            return p.Fired.Contains(id) || p.Skipped.Contains(id) || p.Cancelled.Contains(id) || p.Pending.Contains(id);
        }

        private void Fire(SimWorld world, RailEvent e, List<string> causes, double scale = 1)
        {
            world.Rail.Fired.Add(e.Id);
            world.Rail.LastFiredCausalId = "rail:" + e.Id;
            Log(world, e, "rail.event", causes);
            RailEffects.Apply(world, e, e.Effects, _clamp, _layers, scale);
        }

        private static void Log(SimWorld world, RailEvent e, string kind, List<string> causes, string? input = null)
        {
            var ev = new CausalEvent
            {
                Id = "rail:" + e.Id,
                Kind = kind,
                Time = e.Year,
                RegionId = e.RegionIds.Count > 0 ? e.RegionIds[0] : null,
                SummaryKey = kind + "." + e.Id,
            };
            ev.CauseIds.AddRange(causes);
            if (input != null)
            {
                ev.TopInputs.Add(new CausalInput { Name = input, Contribution = 1 });
            }

            foreach (var id in e.RegionIds)
            {
                CivTags.Append(ev, world.Region(id)?.OwnerCivId);
            }

            world.Causality.Append(ev);
        }
    }
}
