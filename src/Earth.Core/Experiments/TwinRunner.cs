using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Experiments
{
    public sealed class TwinSample
    {
        public long Tick { get; set; }

        public double Distance { get; set; }
    }

    public sealed class TwinReport
    {
        public List<TwinSample> Samples { get; } = new List<TwinSample>();

        /// <summary>The tick of the first sample where the two worlds' hashes differ; null if they never do.</summary>
        public long? FirstDivergenceTick { get; set; }

        public bool FinalHashDiffers { get; set; }

        public double FinalDistance { get; set; }

        public long TotalTicks { get; set; }
    }

    /// <summary>Runs two copies of a world side by side, one with a small change, and measures how far they drift apart.</summary>
    public static class TwinRunner
    {
        public static TwinReport Compare(Func<Simulation> make, Action<SimWorld> perturb, int sampleEveryTicks)
        {
            if (sampleEveryTicks < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(sampleEveryTicks));
            }

            var a = make();
            var b = make();
            perturb(b.World);
            var report = new TwinReport { TotalTicks = a.TotalTicks };
            long tick = 0;
            while (!Done(a) || !Done(b))
            {
                Advance(a);
                Advance(b);
                tick++;
                if (tick % sampleEveryTicks == 0)
                {
                    Sample(report, a, b, tick);
                }
            }

            var ma = WorldMetrics.Of(a.World);
            var mb = WorldMetrics.Of(b.World);
            report.FinalHashDiffers = ma.Hash != mb.Hash;
            report.FinalDistance = WorldMetrics.Distance(ma, mb);
            if (report.FinalHashDiffers && report.FirstDivergenceTick == null)
            {
                report.FirstDivergenceTick = tick;
            }

            return report;
        }

        private static bool Done(Simulation s)
        {
            return s.IsFinished && !s.IsPaused;
        }

        private static void Advance(Simulation s)
        {
            foreach (var p in s.PendingPauses.ToList())
            {
                s.ResolvePause(p.Id, false);
            }

            if (!s.IsFinished)
            {
                s.Step();
            }
        }

        private static void Sample(TwinReport report, Simulation a, Simulation b, long tick)
        {
            var ma = WorldMetrics.Of(a.World);
            var mb = WorldMetrics.Of(b.World);
            report.Samples.Add(new TwinSample { Tick = tick, Distance = WorldMetrics.Distance(ma, mb) });
            if (report.FirstDivergenceTick == null && ma.Hash != mb.Hash)
            {
                report.FirstDivergenceTick = tick;
            }
        }
    }
}
