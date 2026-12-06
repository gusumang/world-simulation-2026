using System.Collections.Generic;
using Earth.Contracts.World;

namespace Earth.Core.Engine
{
    /// <summary>Climate, resource and geography settings (plan 4f-3a). Values are Claude's design drafts; tunable.</summary>
    public sealed class ClimateConfig
    {
        /// <summary>Climate used for a region without its own Climate, by Terrain; terrain not listed counts as 0.5 everywhere.</summary>
        public Dictionary<string, RegionClimate> TerrainClimate { get; set; } = new Dictionary<string, RegionClimate>
        {
            { "desert", C(0.80, 0.10, 0.75) },
            { "steppe", C(0.45, 0.30, 0.65) },
            { "plain", C(0.50, 0.50, 0.50) },
            { "forest", C(0.45, 0.65, 0.40) },
            { "jungle", C(0.85, 0.90, 0.35) },
            { "mountain", C(0.30, 0.55, 0.45) },
            { "coast", C(0.55, 0.60, 0.40) },
            { "river", C(0.55, 0.55, 0.30) },
        };

        public ClimateHistory History { get; set; } = ClimateHistory.Default();

        /// <summary>Food per year per unit of (suitability - 0.5).</summary>
        public double FoodSuitPerYear { get; set; } = 0.02;

        public double FoodFarmlandPerYear { get; set; } = 0.02;

        /// <summary>Population growth rate per unit of (suitability - 0.5).</summary>
        public double PopSuitGrowth { get; set; } = 0.01;

        /// <summary>Population growth rate lost per unit of disease.</summary>
        public double DiseaseGrowth { get; set; } = 0.01;

        /// <summary>Strength multiplier is 1 + MetalStrength x (metal - 0.5).</summary>
        public double MetalStrength { get; set; } = 0.4;

        /// <summary>Defender strength multiplier is 1 + MountainDefense x (population share on mountain regions).</summary>
        public double MountainDefense { get; set; } = 0.5;

        public double CoastTrade { get; set; } = 0.5;

        public double ResourceComplement { get; set; } = 1.0;

        public double LuxuryTrade { get; set; } = 0.5;

        public double CoastExplore { get; set; } = 0.5;

        public double TimberExplore { get; set; } = 0.3;

        /// <summary>Drought chance factor gains this per unit of (0.5 - rainfall).</summary>
        public double DroughtDry { get; set; } = 2.0;

        /// <summary>Drought chance factor gains this per unit of (variability - 0.5).</summary>
        public double DroughtVariability { get; set; } = 2.0;

        /// <summary>Lowest drought chance factor (even the wettest, steadiest region can have a drought).</summary>
        public double DroughtMinFactor { get; set; } = 0.2;

        private static RegionClimate C(double t, double r, double v)
        {
            return new RegionClimate { Temperature = t, Rainfall = r, Variability = v };
        }
    }
}
