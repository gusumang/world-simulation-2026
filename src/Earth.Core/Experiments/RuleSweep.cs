using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Core.Decisions;
using Earth.Core.Sim;
using Earth.Core.Social;

namespace Earth.Core.Experiments
{
    public sealed class SweepRun
    {
        public int VariantIndex { get; set; }

        public long Seed { get; set; }

        public bool Passed { get; set; }

        public List<string> Reasons { get; set; } = new List<string>();

        public int Decisions { get; set; }

        public WorldMetrics Metrics { get; set; } = new WorldMetrics();
    }

    public sealed class SweepResult
    {
        public List<SweepRun> Runs { get; } = new List<SweepRun>();

        /// <summary>Decision logs (JSON Lines) of the worlds that passed the criteria, in run order.</summary>
        public List<string> PassingLogs { get; } = new List<string>();

        public double PassRate => Runs.Count == 0 ? 0 : Runs.Count(r => r.Passed) / (double)Runs.Count;
    }

    /// <summary>Runs one world per (rule variant, seed), filters them by the macro criteria and keeps the decision logs of the survivors.</summary>
    public static class RuleSweep
    {
        /// <param name="make">Builds a world for a seed and a rule variant; it must write its resident choices to the given log.</param>
        public static SweepResult Run(Func<long, SocialConfig, DecisionLog, Simulation> make, IEnumerable<SocialConfig> variants, IEnumerable<long> seeds, MacroCriteria criteria)
        {
            var result = new SweepResult();
            var seedList = seeds.ToList();
            var index = 0;
            foreach (var variant in variants)
            {
                foreach (var seed in seedList)
                {
                    var log = new DecisionLog();
                    var sim = make(seed, variant, log);
                    sim.Run(p => false);
                    var metrics = WorldMetrics.Of(sim.World);
                    var check = MacroFilter.Check(metrics, criteria);
                    result.Runs.Add(new SweepRun
                    {
                        VariantIndex = index,
                        Seed = seed,
                        Passed = check.Passed,
                        Reasons = check.Reasons,
                        Decisions = log.Records.Count,
                        Metrics = metrics,
                    });
                    if (check.Passed)
                    {
                        result.PassingLogs.Add(log.ToJsonLines());
                    }
                }

                index++;
            }

            return result;
        }
    }
}
