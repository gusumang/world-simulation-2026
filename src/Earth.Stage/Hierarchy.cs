using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Render;
using Earth.Contracts.World;

namespace Earth.Stage
{
    /// <summary>The capital cell and the town cells, towns by population (ties by id); their ranks are 2, 3, …</summary>
    public sealed record Ranks(string? Capital, IReadOnlyList<string> Towns);

    /// <summary>
    /// The settlement ranks of a civ. The capital is its most populous cell (on stage or not), the towns the most populous
    /// stage cells with a quarter of the capital's people, apart from each other, at most √(stage cells). Last time's capital
    /// and towns stay until clearly overtaken (by the Slack factor), so close ranks do not flip every tick.
    /// </summary>
    public static class Hierarchy
    {
        public const double Slack = 1.5;
        public const double TownShare = 0.25;
        public const double FarmPopulation = 100;

        public static Ranks Choose(string? civId, IReadOnlyList<RegionSummary> regions, ICollection<string> stageCells,
            Func<string, string, bool> tooClose, Ranks? last)
        {
            var own = regions.Where(r => civId != null && r.OwnerCivId == civId).ToDictionary(r => r.Id, StringComparer.Ordinal);
            if (own.Count == 0)
            {
                return new Ranks(null, Array.Empty<string>());
            }

            var top = own.Values.OrderByDescending(r => r.Population).ThenBy(r => r.Id, StringComparer.Ordinal).First();
            var capital = last?.Capital != null && own.TryGetValue(last.Capital, out var kept) && kept.Population >= top.Population / Slack
                ? kept
                : top;

            var onStage = own.Values.Where(r => stageCells.Contains(r.Id)).ToList();
            var limit = (int)Math.Floor(Math.Sqrt(onStage.Count));
            var threshold = capital.Population * TownShare;
            var candidates = onStage.Where(r => r.Id != capital.Id).ToDictionary(r => r.Id, StringComparer.Ordinal);
            var towns = new List<RegionSummary>();

            void Consider(RegionSummary r, double needed)
            {
                if (towns.Count < limit && !towns.Contains(r) && r.Population >= needed
                    && !tooClose(capital.Id, r.Id) && towns.All(t => !tooClose(t.Id, r.Id)))
                {
                    towns.Add(r);
                }
            }

            foreach (var id in last?.Towns ?? Array.Empty<string>())
            {
                if (candidates.TryGetValue(id, out var r))
                {
                    Consider(r, threshold / Slack);
                }
            }

            foreach (var r in candidates.Values.OrderByDescending(r => r.Population).ThenBy(r => r.Id, StringComparer.Ordinal))
            {
                Consider(r, threshold);
            }

            return new Ranks(capital.Id, towns.OrderByDescending(r => r.Population).ThenBy(r => r.Id, StringComparer.Ordinal).Select(r => r.Id).ToList());
        }

        /// <summary>The capital's houses: 6 + 10 per tenfold people over 100, within the stage's bounds (few in prehistory, more later).</summary>
        public static int CityHouses(double population, CivStage stage = CivStage.Contemporary)
        {
            var (least, most) = stage switch
            {
                CivStage.Prehistory => (4, 10),
                CivStage.Medieval => (6, 30),
                CivStage.EarlyModern => (6, 45),
                _ => (6, 60),
            };
            return Math.Max(least, Math.Min(most, (int)Math.Round(6 + 10 * Math.Log10(Math.Max(population, 1) / 100), MidpointRounding.AwayFromZero)));
        }

        public static int TownHouses(int cityHouses, int rank) => Math.Max(4, (int)Math.Round((double)cityHouses / rank, MidpointRounding.AwayFromZero));

        public static int Farms(double population) =>
            population < FarmPopulation ? 0 : Math.Max(1, Math.Min(3, (int)Math.Ceiling(VillagePlan.Houses(population) / 3.0)));
    }
}
