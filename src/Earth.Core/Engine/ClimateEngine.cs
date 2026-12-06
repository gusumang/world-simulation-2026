using System;
using System.Collections.Generic;
using Earth.Contracts.World;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Engine
{
    /// <summary>Reads a region's climate and resources (plan 4f-3a). Pure functions; no state.</summary>
    public static class ClimateEngine
    {
        public static readonly string[] ResourceKeys = { "farmland", "metal", "timber", "luxury" };

        /// <summary>The region's own climate, else the terrain estimate, else normal.</summary>
        public static RegionClimate Base(RegionState region, ClimateConfig cfg)
        {
            if (region.Climate != null)
            {
                return region.Climate;
            }

            return cfg.TerrainClimate.TryGetValue(region.Terrain, out var c) ? c : new RegionClimate();
        }

        /// <summary>Base climate plus the era offset for <paramref name="year"/> (null = no offset), temperature and rainfall clamped to [0,1].</summary>
        public static RegionClimate Effective(RegionState region, ClimateConfig cfg, double? year)
        {
            var b = Base(region, cfg);
            if (year == null)
            {
                return b;
            }

            var (t, r) = cfg.History.OffsetAt(year.Value);
            return new RegionClimate { Temperature = Clamp01(b.Temperature + t), Rainfall = Clamp01(b.Rainfall + r), Variability = b.Variability, Zone = b.Zone };
        }

        public static double Suitability(RegionClimate c)
        {
            return Clamp01(1 - 1.2 * Math.Abs(c.Temperature - 0.55) - 1.0 * Math.Abs(c.Rainfall - 0.6));
        }

        public static double Disease(RegionClimate c)
        {
            return Clamp01(4 * Math.Max(0, c.Temperature - 0.5) * Math.Max(0, c.Rainfall - 0.5));
        }

        /// <summary>The yearly push on Food and on the population growth rate from climate and farmland (plan 4f-3a).</summary>
        public static (double FoodPerYear, double GrowthPerYear) Drive(RegionState region, ClimateConfig cfg, double? year)
        {
            var c = Effective(region, cfg, year);
            var suit = Suitability(c);
            var food = cfg.FoodSuitPerYear * (suit - 0.5) + cfg.FoodFarmlandPerYear * (Resource(region, "farmland") - 0.5);
            var growth = cfg.PopSuitGrowth * (suit - 0.5) - cfg.DiseaseGrowth * Disease(c);
            return (food, growth);
        }

        public static double Resource(RegionState region, string key)
        {
            return region.Resources.TryGetValue(key, out var v) ? v : 0.5;
        }

        /// <summary>Population share of the listed regions that have the given Terrain; 0 when nobody lives there.</summary>
        public static double TerrainShare(SimWorld world, IReadOnlyList<string> regionIds, string terrain)
        {
            double total = 0;
            double match = 0;
            foreach (var id in regionIds)
            {
                var r = world.Regions[id];
                total += r.Population;
                if (r.Terrain == terrain)
                {
                    match += r.Population;
                }
            }

            return total > 0 ? match / total : 0;
        }

        /// <summary>How different the resources of two regions are, 0..1 (mean absolute difference over the four resources).</summary>
        public static double Complement(RegionState a, RegionState b)
        {
            double sum = 0;
            foreach (var key in ResourceKeys)
            {
                sum += Math.Abs(Resource(a, key) - Resource(b, key));
            }

            return sum / ResourceKeys.Length;
        }

        /// <summary>1 + MetalStrength x (metal - 0.5): what a region's metal does to its military strength.</summary>
        public static double MetalFactor(RegionState region, ClimateConfig cfg)
        {
            return 1 + cfg.MetalStrength * (Resource(region, "metal") - 0.5);
        }

        /// <summary>1 + MountainDefense x (population share on mountain regions) for a defender's regions.</summary>
        public static double DefenseFactor(SimWorld world, IReadOnlyList<string> regionIds, ClimateConfig cfg)
        {
            return 1 + cfg.MountainDefense * TerrainShare(world, regionIds, "mountain");
        }

        /// <summary>
        /// How much easier a trade route between two civilizations opens: complementary resources on their border
        /// regions always count; coast share counts only when <paramref name="useTerrain"/> (the Climate option) is on.
        /// </summary>
        public static double TradeOpenFactor(SimWorld world, WorldAdjacency adjacency, string civA, string civB, ClimateConfig cfg, bool useTerrain)
        {
            var borders = adjacency.BorderPairs(world, civA, civB);
            if (borders.Count == 0)
            {
                return 1;
            }

            double comp = 0;
            foreach (var (x, y) in borders)
            {
                comp += Complement(world.Regions[x], world.Regions[y]);
            }

            var factor = 1 + cfg.ResourceComplement * comp / borders.Count;
            if (useTerrain)
            {
                var coast = (TerrainShare(world, WarEngine.RegionsOf(world, civA), "coast") + TerrainShare(world, WarEngine.RegionsOf(world, civB), "coast")) / 2;
                factor += cfg.CoastTrade * coast;
            }

            return factor;
        }

        /// <summary>1 + LuxuryTrade x (mean luxury of the two border regions - 0.5): scales the Trade gain of a route.</summary>
        public static double LuxuryFactor(RegionState a, RegionState b, ClimateConfig cfg)
        {
            return 1 + cfg.LuxuryTrade * ((Resource(a, "luxury") + Resource(b, "luxury")) / 2 - 0.5);
        }

        /// <summary>How eager a region is to explore: timber always counts, a coast terrain only when <paramref name="useTerrain"/> is on.</summary>
        public static double ExploreFactor(RegionState explorer, ClimateConfig cfg, bool useTerrain)
        {
            var coast = useTerrain && explorer.Terrain == "coast" ? 1 : 0;
            return 1 + cfg.CoastExplore * coast + cfg.TimberExplore * (Resource(explorer, "timber") - 0.5);
        }

        private static double Clamp01(double x)
        {
            return Math.Clamp(x, 0.0, 1.0);
        }
    }
}
