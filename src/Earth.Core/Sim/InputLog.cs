using System.Collections.Generic;
using System.Linq;
using Earth.Contracts;
using Earth.Contracts.Interventions;
using Earth.Contracts.Providers;

namespace Earth.Core.Sim
{
    /// <summary>One user input: an intervention (Intervention, Def, Interpreter, CauseId) or a pause answer (PauseId, Answer).</summary>
    public sealed class InputEntry
    {
        /// <summary>Position in the log (0, 1, 2, ...).</summary>
        public int Seq { get; internal set; }

        /// <summary>Ticks done when the input was given.</summary>
        public long Tick { get; internal set; }

        /// <summary>Years run into the current tick (soticks) when the input was given.</summary>
        public double Cursor { get; internal set; }

        public Intervention? Intervention { get; internal set; }

        public InterventionDef? Def { get; internal set; }

        public IInterventionInterpreter? Interpreter { get; internal set; }

        public string? CauseId { get; internal set; }

        public string? PauseId { get; internal set; }

        public PauseAnswer? Answer { get; internal set; }
    }

    /// <summary>
    /// The inputs given to a simulation, in order (memory only, not saved). A shadow world reads it from another thread,
    /// so adding and reading are locked.
    /// </summary>
    public sealed class InputLog
    {
        private readonly List<InputEntry> _entries = new List<InputEntry>();

        public int Count
        {
            get
            {
                lock (_entries)
                {
                    return _entries.Count;
                }
            }
        }

        /// <summary>A copy of the entries now.</summary>
        public IReadOnlyList<InputEntry> Entries
        {
            get
            {
                lock (_entries)
                {
                    return _entries.ToArray();
                }
            }
        }

        internal bool TryGet(int seq, out InputEntry entry)
        {
            lock (_entries)
            {
                entry = seq < _entries.Count ? _entries[seq] : null!;
                return seq < _entries.Count;
            }
        }

        internal void Add(InputEntry entry)
        {
            lock (_entries)
            {
                entry.Seq = _entries.Count;
                _entries.Add(entry);
            }
        }
    }

    /// <summary>
    /// Gives a simulation (usually restored from a checkpoint) the inputs of a log at the same tick and sotick position.
    /// An excluded intervention is skipped and an excluded answer becomes Keep. An answer to a pause that is not open is
    /// skipped, an intervention the world refuses is skipped, and a pause the log does not answer is closed with Keep
    /// (a world that branched may stop elsewhere).
    /// </summary>
    public sealed class InputReplay
    {
        private readonly Simulation _sim;
        private readonly InputLog _log;
        private readonly HashSet<int> _excluded;
        private int _next;

        /// <param name="fromEntry">The log's Count when the checkpoint was made: earlier inputs are already in the restored world.</param>
        public InputReplay(Simulation sim, InputLog log, int fromEntry = 0, IReadOnlyCollection<int>? excluded = null)
        {
            _sim = sim;
            _log = log;
            _next = fromEntry;
            _excluded = excluded == null ? new HashSet<int>() : new HashSet<int>(excluded);
        }

        /// <summary>Steps until <paramref name="targetTicks"/> ticks are done, giving every logged input that is due on the way (also those at the target).</summary>
        public void AdvanceTo(long targetTicks)
        {
            while (true)
            {
                while (_log.TryGet(_next, out var entry) && Due(entry))
                {
                    Give(entry);
                    _next++;
                }

                if (_sim.TicksDone >= targetTicks || _sim.IsFinished)
                {
                    return;
                }

                while (_sim.IsPaused)
                {
                    _sim.ResolvePause(_sim.PendingPauses[0].Id, PauseAnswer.Keep);
                }

                _sim.Step();
            }
        }

        private bool Due(InputEntry e)
        {
            return e.Tick < _sim.TicksDone || (e.Tick == _sim.TicksDone && e.Cursor <= _sim.World.TickCursorYears);
        }

        private void Give(InputEntry e)
        {
            var skip = _excluded.Contains(e.Seq);
            if (e.Intervention != null)
            {
                if (skip)
                {
                    return;
                }

                try
                {
                    _sim.Intervene(e.Intervention, e.Def!, e.Interpreter!, e.CauseId);
                }
                catch (ContractException)
                {
                    // A branched world may not have the target any more (for example a civilization that never rose there).
                }
            }
            else if (_sim.PendingPauses.Any(p => p.Id == e.PauseId))
            {
                _sim.ResolvePause(e.PauseId!, skip ? PauseAnswer.Keep : e.Answer!);
            }
        }
    }
}
