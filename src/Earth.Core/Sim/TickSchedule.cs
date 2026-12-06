using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Time;

namespace Earth.Core.Sim
{
    /// <summary>
    /// Maps tick numbers to history years. The timeline is cut into pieces at the era ends and, when a band table is
    /// given, at the band ends. Each piece has a whole number of ticks (from the band's tick length, or from the
    /// minutes per era without bands) and years are interpolated inside the piece, so a piece's last tick lands
    /// exactly on its end year with no accumulated drift, and the next tick uses the next piece's tick length.
    /// </summary>
    public sealed class TickSchedule
    {
        private const string Path = "TickSchedule";

        private sealed class Segment
        {
            public int EraIndex;
            public int BandIndex = -1;
            public double Start;
            public double End;
            public long Ticks;
            public long Offset;
        }

        private readonly List<Segment> _segments = new List<Segment>();
        private readonly IReadOnlyList<TickBand>? _bands;

        /// <param name="futureYears">Length of the Future era in years (0 = no future).</param>
        /// <param name="endYear">Optional earlier end year; the last tick lands exactly on it.</param>
        /// <param name="bands">Year bands with their tick length; null keeps the minutes-per-era schedule.</param>
        public TickSchedule(TimeConfig cfg, double futureYears, double? endYear = null, IReadOnlyList<TickBand>? bands = null)
        {
            TimeMath.Validate(cfg);
            if (double.IsNaN(futureYears) || double.IsInfinity(futureYears) || futureYears < 0)
            {
                throw new ContractException(Path, "futureYears must be a finite number >= 0, got " + futureYears);
            }

            _bands = bands;
            var full = new List<Segment>();
            for (var i = 0; i < 5; i++)
            {
                full.Add(new Segment
                {
                    EraIndex = i,
                    Start = i == 0 ? cfg.StartYear : cfg.EraEndYears[i - 1],
                    End = cfg.EraEndYears[i],
                    Ticks = TicksOf(cfg, i),
                });
            }

            if (futureYears > 0)
            {
                var start = (double)cfg.EraEndYears[4];
                full.Add(new Segment { EraIndex = 5, Start = start, End = start + futureYears, Ticks = TicksOf(cfg, 5) });
            }

            if (bands != null)
            {
                ValidateBands(bands, full[full.Count - 1].End);
                full = SplitByBands(full, bands);
            }

            if (endYear.HasValue)
            {
                var lastEnd = full[full.Count - 1].End;
                var e = endYear.Value;
                if (double.IsNaN(e) || e <= cfg.StartYear || e > lastEnd)
                {
                    throw new ContractException(Path, "endYear " + e + " must be after the start year " + cfg.StartYear + " and not after the last era end " + lastEnd);
                }

                full = Truncate(full, e);
            }

            long offset = 0;
            foreach (var s in full)
            {
                s.Offset = offset;
                offset += s.Ticks;
                _segments.Add(s);
            }

            TotalTicks = offset;
        }

        public long TotalTicks { get; }

        /// <summary>Year at the start of the given tick; tick == TotalTicks gives the final end year.</summary>
        public double YearAtTick(long tick)
        {
            if (tick < 0 || tick > TotalTicks)
            {
                throw new ContractException(Path, "tick " + tick + " is outside 0.." + TotalTicks);
            }

            foreach (var s in _segments)
            {
                if (tick <= s.Offset + s.Ticks)
                {
                    var local = tick - s.Offset;
                    return local == s.Ticks ? s.End : s.Start + (s.End - s.Start) * local / s.Ticks;
                }
            }

            throw new ContractException(Path, "tick " + tick + " not found");
        }

        public Era EraOfTick(long tick) => (Era)SegmentOfTick(tick).EraIndex;

        /// <summary>The band the given tick belongs to; null when the schedule has no bands.</summary>
        public TickBand? BandOfTick(long tick)
        {
            var s = SegmentOfTick(tick);
            return _bands == null ? null : _bands[s.BandIndex];
        }

        private Segment SegmentOfTick(long tick)
        {
            if (tick < 0 || tick >= TotalTicks)
            {
                throw new ContractException(Path, "tick " + tick + " is outside 0.." + (TotalTicks - 1));
            }

            foreach (var s in _segments)
            {
                if (tick < s.Offset + s.Ticks)
                {
                    return s;
                }
            }

            throw new ContractException(Path, "tick " + tick + " not found");
        }

        private static long TicksOf(TimeConfig cfg, int era) => (long)Math.Round(cfg.MinutesPerEra[era] * 60.0 / cfg.SecondsPerTickAt1x);

        private static void ValidateBands(IReadOnlyList<TickBand> bands, double scheduleEnd)
        {
            if (bands.Count == 0)
            {
                throw new ContractException(Path, "bands must not be empty");
            }

            var previous = double.NegativeInfinity;
            foreach (var b in bands)
            {
                if (!(b.UntilYear > previous))
                {
                    throw new ContractException(Path, "band '" + b.Name + "' ends at " + b.UntilYear + ", which is not after " + previous);
                }

                if (double.IsNaN(b.TickYears) || double.IsInfinity(b.TickYears) || b.TickYears <= 0)
                {
                    throw new ContractException(Path, "band '" + b.Name + "' tick length must be a finite number > 0, got " + b.TickYears);
                }

                previous = b.UntilYear;
            }

            if (previous < scheduleEnd)
            {
                throw new ContractException(Path, "the last band ends at " + previous + " but the schedule runs to " + scheduleEnd);
            }
        }

        private static List<Segment> SplitByBands(List<Segment> full, IReadOnlyList<TickBand> bands)
        {
            var result = new List<Segment>();
            foreach (var s in full)
            {
                var from = s.Start;
                for (var i = 0; i < bands.Count && from < s.End; i++)
                {
                    var to = Math.Min(s.End, bands[i].UntilYear);
                    if (to <= from)
                    {
                        continue;
                    }

                    result.Add(new Segment
                    {
                        EraIndex = s.EraIndex,
                        BandIndex = i,
                        Start = from,
                        End = to,
                        Ticks = Math.Max(1, (long)Math.Round((to - from) / bands[i].TickYears)),
                    });
                    from = to;
                }
            }

            return result;
        }

        private static List<Segment> Truncate(List<Segment> full, double e)
        {
            var result = new List<Segment>();
            foreach (var s in full)
            {
                if (s.Start >= e)
                {
                    break;
                }

                if (e >= s.End)
                {
                    result.Add(s);
                    continue;
                }

                var ticks = (long)Math.Floor(s.Ticks * (e - s.Start) / (s.End - s.Start));
                if (ticks < 1)
                {
                    throw new ContractException(Path, "endYear " + e + " is too close to the start of its era to hold a tick");
                }

                s.Ticks = ticks;
                s.End = e;
                result.Add(s);
                break;
            }

            return result;
        }
    }
}
