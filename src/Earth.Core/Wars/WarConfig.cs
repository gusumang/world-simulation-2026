namespace Earth.Core.Wars
{
    /// <summary>All war tuning values (design values, to be adjusted by playtests).</summary>
    public sealed class WarConfig
    {
        public double ScarcityWeight { get; set; } = 2.0;

        public double GreedWeight { get; set; } = 0.5;

        public double GreedMinRatio { get; set; } = 1.2;

        public double ReligionWeight { get; set; } = 1.0;

        public double RevengeWeight { get; set; } = 2.0;

        public double MinScore { get; set; } = 0.3;

        public double RatePerYear { get; set; } = 0.05;

        public double CooldownYears { get; set; } = 50;

        public double JoinRateAllyPerYear { get; set; } = 1.0;

        public double JoinRateOpinionPerYear { get; set; } = 0.3;

        public double JoinOpinion { get; set; } = 0.3;

        public double DriftPerYear { get; set; } = 0.1;

        public double NoisePerYear { get; set; } = 0.05;

        public double NoiseMaxYears { get; set; } = 5;

        /// <summary>Most cells a civ outside the rail (an emergent civ or any fragment) may hold; war and settlement stop adding cells at this size. About the largest rail civ (mali 22).</summary>
        public int MaxEmergentCells { get; set; } = 20;

        /// <summary>A rail civ with an influence score may hold this many cells per point, or the most the rail gives it at once if that is more.</summary>
        public double CellsPerInfluence { get; set; } = 3;

        /// <summary>Chance per year that a cell of a civ outside the rail, touching a rail civ's land, is absorbed by it.</summary>
        public double AbsorbRatePerYear { get; set; } = 0.02;

        /// <summary>Chance per year that a cell of a modern rail civ held by another civ returns to it (WarEngine.Return).</summary>
        public double ModernReturnRatePerYear { get; set; } = 0.05;

        public double ConquestThreshold { get; set; } = 0.5;

        public double CasualtyRatePerYear { get; set; } = 0.02;

        public double MaxLossPerTick { get; set; } = 0.1;

        public double MilitaryLossFactor { get; set; } = 0.5;

        public double ExhaustionFraction { get; set; } = 0.3;

        public double MaxWarYears { get; set; } = 30;

        public double ReclaimRatePerYear { get; set; } = 0.2;

        public double ReclaimHalfLifeYears { get; set; } = 50;

        public double ReclaimWindowYears { get; set; } = 40;

        public double ReclaimMinGrudge { get; set; } = 0.2;

        public double ReclaimStrengthMin { get; set; } = 0.25;

        public double ReclaimStrengthMax { get; set; } = 2.0;
    }
}
