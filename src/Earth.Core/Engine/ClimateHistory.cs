using System.Collections.Generic;
using System.IO;
using Earth.Contracts;

namespace Earth.Core.Engine
{
    /// <summary>One point of the world-wide climate offset curve (added to every region's own temperature and rainfall).</summary>
    public sealed class ClimatePoint
    {
        public double Year { get; set; }

        public double Temperature { get; set; }

        public double Rainfall { get; set; }
    }

    /// <summary>The world-wide climate offset over time: ice age, warm periods, little ice age, modern warming (plan 4f-3a). Claude's draft; tunable.</summary>
    public sealed class ClimateHistory
    {
        public List<ClimatePoint> Points { get; set; } = new List<ClimatePoint>();

        /// <summary>Linear between points, the end values outside the range.</summary>
        public (double T, double R) OffsetAt(double year)
        {
            if (Points.Count == 0)
            {
                return (0, 0);
            }

            var first = Points[0];
            if (year <= first.Year)
            {
                return (first.Temperature, first.Rainfall);
            }

            for (var i = 1; i < Points.Count; i++)
            {
                var a = Points[i - 1];
                var b = Points[i];
                if (year <= b.Year)
                {
                    var f = (year - a.Year) / (b.Year - a.Year);
                    return (a.Temperature + f * (b.Temperature - a.Temperature), a.Rainfall + f * (b.Rainfall - a.Rainfall));
                }
            }

            var last = Points[Points.Count - 1];
            return (last.Temperature, last.Rainfall);
        }

        public static ClimateHistory Default()
        {
            var h = new ClimateHistory();
            h.Points.Add(P(-100000, -0.20, -0.08));
            h.Points.Add(P(-20000, -0.30, -0.12));
            h.Points.Add(P(-10000, -0.10, -0.03));
            h.Points.Add(P(-6000, 0.04, 0.04));
            h.Points.Add(P(-2000, 0, 0));
            h.Points.Add(P(950, 0.03, 0));
            h.Points.Add(P(1300, -0.02, 0));
            h.Points.Add(P(1650, -0.06, -0.01));
            h.Points.Add(P(1850, -0.03, 0));
            h.Points.Add(P(1950, 0, 0));
            h.Points.Add(P(2020, 0.05, 0));
            h.Points.Add(P(2200, 0.12, -0.02));
            return h;
        }

        public static ClimateHistory Load(string path)
        {
            return JsonContracts.Load<ClimateHistory>(File.ReadAllText(path), path);
        }

        private static ClimatePoint P(double year, double t, double r)
        {
            return new ClimatePoint { Year = year, Temperature = t, Rainfall = r };
        }
    }
}
