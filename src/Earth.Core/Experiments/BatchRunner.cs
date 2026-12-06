using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Earth.Core.Sim;

namespace Earth.Core.Experiments
{
    public sealed class RunReport
    {
        public long Seed { get; set; }

        public long Ticks { get; set; }

        /// <summary>Wall-clock time of the run. For reporting only; never feeds back into the simulation.</summary>
        public long ElapsedMs { get; set; }

        public WorldMetrics Metrics { get; set; } = new WorldMetrics();
    }

    /// <summary>Runs one world per seed, one after another, and records the end state and run time.</summary>
    public static class BatchRunner
    {
        public static List<RunReport> Run(Func<long, Simulation> make, IEnumerable<long> seeds)
        {
            var result = new List<RunReport>();
            foreach (var seed in seeds)
            {
                var sim = make(seed);
                var sw = Stopwatch.StartNew();
                var ticks = sim.Run(p => false);
                sw.Stop();
                result.Add(new RunReport { Seed = seed, Ticks = ticks, ElapsedMs = sw.ElapsedMilliseconds, Metrics = WorldMetrics.Of(sim.World) });
            }

            return result;
        }

        /// <summary>Largest minus smallest value of the picked metric across runs (0 when empty).</summary>
        public static double Spread(IReadOnlyList<RunReport> runs, Func<WorldMetrics, double> pick)
        {
            if (runs.Count == 0)
            {
                return 0;
            }

            var values = runs.Select(r => pick(r.Metrics)).ToList();
            return values.Max() - values.Min();
        }
    }
}
