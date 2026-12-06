using System.Collections.Generic;
using Earth.Contracts.Rail;
using Earth.Core.Save;

namespace Earth.Core.Sim
{
    /// <summary>
    /// "What if I had not intervened?" (design §9-3): a second simulation restored from a checkpoint that replays the real
    /// world's input log without the excluded inputs. Call <see cref="Start"/> on the thread that owns the time machine;
    /// <see cref="Advance"/> may then run on another thread, since it only touches its own world, its own copied options and
    /// the (locked) input log. The caller keeps it from running ahead of the real world.
    /// </summary>
    public sealed class ShadowRunner
    {
        private readonly InputReplay _replay;

        private ShadowRunner(Simulation sim, SimOptions options, InputReplay replay)
        {
            Simulation = sim;
            Options = options;
            _replay = replay;
        }

        public Simulation Simulation { get; }

        public SimOptions Options { get; }

        /// <param name="fromEntry">The input log's Count when the checkpoint was made.</param>
        /// <param name="excluded">Seq of the inputs to leave out (an intervention is skipped, an answer becomes Keep).</param>
        public static ShadowRunner Start(TimeMachine timeMachine, string checkpointId, RailData rail, SimOptions options, InputLog log, int fromEntry, IReadOnlyCollection<int> excluded)
        {
            var copy = options.Copy();
            var sim = new Simulation(timeMachine.World(checkpointId), rail, copy);
            return new ShadowRunner(sim, copy, new InputReplay(sim, log, fromEntry, excluded));
        }

        /// <summary>Follows the real world up to <paramref name="targetTicks"/> ticks done (normally the real world's TicksDone).</summary>
        public void Advance(long targetTicks)
        {
            _replay.AdvanceTo(targetTicks);
        }
    }
}
