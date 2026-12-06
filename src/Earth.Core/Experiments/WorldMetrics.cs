using System;
using System.Linq;
using Earth.Core.World;

namespace Earth.Core.Experiments
{
    /// <summary>Macro numbers of a world, for comparing runs (civ count, wars, population, highest stage).</summary>
    public sealed class WorldMetrics
    {
        public int CivCount { get; set; }

        public int WarCount { get; set; }

        public double TotalPopulation { get; set; }

        public int MaxStage { get; set; }

        public int ResidentCount { get; set; }

        /// <summary>The largest population of any single region at the end state (an approximation of the peak).</summary>
        public double PeakPopulation { get; set; }

        /// <summary>The highest Technology variable of any region at the end state.</summary>
        public double MaxTechnology { get; set; }

        public string Hash { get; set; } = "";

        public static WorldMetrics Of(SimWorld world)
        {
            return new WorldMetrics
            {
                CivCount = world.Civs.Count,
                WarCount = world.Wars.Count,
                TotalPopulation = world.Regions.Values.Sum(r => r.Population),
                MaxStage = world.Civs.Values.Select(c => (int)c.Stage).DefaultIfEmpty(0).Max(),
                ResidentCount = world.Regions.Keys.Sum(id => world.ResidentCount(id)),
                PeakPopulation = world.Regions.Values.Select(r => r.Population).DefaultIfEmpty(0).Max(),
                MaxTechnology = world.Regions.Values.Select(r => r.Variables.TryGetValue(Earth.Contracts.World.CoreVariable.Technology, out var v) ? v : 0.0).DefaultIfEmpty(0).Max(),
                Hash = world.Hash(),
            };
        }

        /// <summary>A metric by its criteria name, or null when the name is unknown.</summary>
        public double? Get(string name)
        {
            switch (name)
            {
                case "civCount": return CivCount;
                case "warCount": return WarCount;
                case "totalPopulation": return TotalPopulation;
                case "maxStage": return MaxStage;
                case "peakPopulation": return PeakPopulation;
                case "maxTechnology": return MaxTechnology;
                default: return null;
            }
        }

        /// <summary>Sum of relative differences of the numeric items. 0 when equal.</summary>
        public static double Distance(WorldMetrics a, WorldMetrics b)
        {
            return Rel(a.CivCount, b.CivCount) + Rel(a.WarCount, b.WarCount) + Rel(a.TotalPopulation, b.TotalPopulation)
                 + Rel(a.MaxStage, b.MaxStage) + Rel(a.ResidentCount, b.ResidentCount);
        }

        private static double Rel(double x, double y)
        {
            return Math.Abs(x - y) / Math.Max(Math.Max(Math.Abs(x), Math.Abs(y)), 1.0);
        }
    }
}
