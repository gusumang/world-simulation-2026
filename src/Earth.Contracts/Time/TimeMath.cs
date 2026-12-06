using System;

namespace Earth.Contracts.Time
{
    public static class TimeMath
    {
        private const string Path = "TimeConfig";
        private const int EraCount = 6;

        public static int TotalMinutes(TimeConfig c)
        {
            var total = 0;
            foreach (var m in c.MinutesPerEra)
            {
                total += m;
            }

            return total;
        }

        /// <summary>Eras are half-open: [start, end). Years before StartYear are outside the simulation.</summary>
        public static Era EraOfYear(TimeConfig c, double year)
        {
            if (year < c.StartYear)
            {
                throw new ContractException("TimeMath.EraOfYear", "year " + year + " is before the simulation start " + c.StartYear);
            }

            for (var i = 0; i < c.EraEndYears.Length; i++)
            {
                if (year < c.EraEndYears[i])
                {
                    return (Era)i;
                }
            }

            return Era.Future;
        }

        /// <summary>Average history years per tick at 1x. Null for Future (its length is undecided).</summary>
        public static double? YearsPerTick(TimeConfig c, Era era)
        {
            Validate(c);
            if (era == Era.Future)
            {
                return null;
            }

            var i = (int)era;
            double start = i == 0 ? c.StartYear : c.EraEndYears[i - 1];
            double end = c.EraEndYears[i];
            var ticks = c.MinutesPerEra[i] * 60.0 / c.SecondsPerTickAt1x;
            return (end - start) / ticks;
        }

        public static void Validate(TimeConfig c)
        {
            if (c.EraEndYears.Length != EraCount - 1)
            {
                throw new ContractException(Path, "eraEndYears must have " + (EraCount - 1) + " entries, got " + c.EraEndYears.Length);
            }

            if (c.MinutesPerEra.Length != EraCount)
            {
                throw new ContractException(Path, "minutesPerEra must have " + EraCount + " entries, got " + c.MinutesPerEra.Length);
            }

            if (!(c.SecondsPerTickAt1x > 0))
            {
                throw new ContractException(Path, "secondsPerTickAt1x must be positive, got " + c.SecondsPerTickAt1x);
            }

            if (c.StartYear >= c.EraEndYears[0])
            {
                throw new ContractException(Path, "startYear " + c.StartYear + " must be before the first era end " + c.EraEndYears[0]);
            }

            for (var i = 1; i < c.EraEndYears.Length; i++)
            {
                if (c.EraEndYears[i] <= c.EraEndYears[i - 1])
                {
                    throw new ContractException(Path, "eraEndYears must be strictly increasing (" + (Era)(i - 1) + " ends at " + c.EraEndYears[i - 1] + ", " + (Era)i + " ends at " + c.EraEndYears[i] + ")");
                }
            }

            for (var i = 0; i < c.MinutesPerEra.Length; i++)
            {
                if (c.MinutesPerEra[i] <= 0)
                {
                    throw new ContractException(Path, "minutes for " + (Era)i + " must be positive, got " + c.MinutesPerEra[i]);
                }
            }
        }
    }
}
