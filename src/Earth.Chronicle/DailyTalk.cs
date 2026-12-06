using System;
using Earth.Contracts.World;

namespace Earth.Chronicle
{
    /// <summary>Condition matching for everyday talk. Only facts the screen already knows are used.</summary>
    public static class DailyTalk
    {
        /// <summary>A variable at or above High is "high", at or below Low is "low".</summary>
        public const double High = 0.65, Low = 0.35;

        private static readonly string[] StageKo = { "선사", "중세", "전근대", "근현대", "현대", "미래" };
        private static readonly string[] SeasonKo = { "봄", "여름", "가을", "겨울" };
        private static readonly string[] HourKo = { "새벽", "아침", "낮", "저녁", "밤" };

        public static string StageName(CivStage stage) => StageKo[(int)stage];

        public static int HourIndex(long clockMinutes)
        {
            var h = (int)(((clockMinutes / 60) % 24 + 24) % 24);
            if (h >= 4 && h <= 5) return 0;
            if (h >= 6 && h <= 9) return 1;
            if (h >= 10 && h <= 16) return 2;
            if (h >= 17 && h <= 19) return 3;
            return 4;
        }

        private static readonly int[] MonthStart = { 0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334 };

        /// <summary>0 spring, 1 summer, 2 autumn, 3 winter. 365-day year (real month lengths) starting 1 January 00:00, like the stage clock; the southern hemisphere is six months behind.</summary>
        public static int SeasonIndex(long clockMinutes, bool southern)
        {
            var day = (int)(((clockMinutes / 1440) % 365 + 365) % 365);
            var month = 12;
            for (var i = 1; i < 12; i++)
            {
                if (day < MonthStart[i])
                {
                    month = i;
                    break;
                }
            }

            if (southern) month = (month + 5) % 12 + 1;
            if (month >= 3 && month <= 5) return 0;
            if (month >= 6 && month <= 8) return 1;
            if (month >= 9 && month <= 11) return 2;
            return 3;
        }

        private static readonly string[] HourId = { "dawn", "morning", "day", "evening", "night" };
        private static readonly string[] SeasonId = { "spring", "summer", "autumn", "winter" };

        public static bool Matches(DailyTemplate d, FeedSituation s, FeedCell c)
        {
            if (d.Stage != null && Array.IndexOf(d.Stage, s.Stage.ToString()) < 0) return false;
            if (d.Hour != null && Array.IndexOf(d.Hour, HourId[HourIndex(s.ClockMinutes)]) < 0) return false;
            if (d.Season != null && Array.IndexOf(d.Season, SeasonId[SeasonIndex(s.ClockMinutes, c.Southern)]) < 0) return false;
            if (d.War != null && d.War.Value != s.AtWar) return false;
            if (d.Trade != null && d.Trade.Value != s.HasTrade) return false;
            if (d.Coast != null && d.Coast.Value != c.Coastal) return false;
            return Level(d.Food, c.Food) && Level(d.Stability, c.Stability) && Level(d.Faith, c.Faith);
        }

        private static bool Level(string? want, double v)
        {
            if (want == null) return true;
            return want == "high" ? v >= High : want == "low" ? v <= Low : true;
        }

        public static string Situation(FeedSituation s, FeedCell c)
        {
            var text = StageKo[(int)s.Stage] + " · " + SeasonKo[SeasonIndex(s.ClockMinutes, c.Southern)] + " " + HourKo[HourIndex(s.ClockMinutes)];
            if (s.AtWar) text += " · 전쟁 중";
            if (s.HasTrade) text += " · 무역로 있음";
            return text + " · " + c.RegionId;
        }
    }
}
