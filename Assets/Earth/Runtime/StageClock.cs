using System;

namespace Earth.Unity
{
    /// <summary>The region stage's own clock: real seconds become game minutes, and the date it shows.</summary>
    public static class StageClock
    {
        public const double MinutesPerYear = 525600;

        /// <summary>Game minutes per real second for speed keys 1/2/3.</summary>
        public static readonly float[] MinutesPerSecond = { 1f, 10f, 60f };

        public static readonly string[] SpeedNames = { "1분/초", "10분/초", "1시간/초" };

        private static readonly int[] MonthDays = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

        /// <summary>"Y년 M월 D일 HH:MM" on a 365-day calendar; the year's fraction 0 is 1 January 00:00, rounded to the minute.</summary>
        public static string Format(double years)
        {
            var year = (long)Math.Floor(years);
            var minutes = (long)Math.Round((years - year) * MinutesPerYear);
            if (minutes >= MinutesPerYear)
            {
                year++;
                minutes = 0;
            }

            var day = (int)(minutes / 1440);
            var month = 0;
            while (day >= MonthDays[month])
            {
                day -= MonthDays[month];
                month++;
            }

            var minuteOfDay = minutes % 1440;
            return $"{year}년 {month + 1}월 {day + 1}일 {minuteOfDay / 60:00}:{minuteOfDay % 60:00}";
        }
    }
}
