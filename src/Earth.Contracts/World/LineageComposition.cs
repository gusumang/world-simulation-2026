using System.Collections.Generic;

namespace Earth.Contracts.World
{
    /// <summary>Share of each founder lineage (ancestry group) in a population. Shares sum to 1.</summary>
    public sealed class LineageComposition
    {
        private const double Tolerance = 1e-6;

        public Dictionary<string, double> Shares { get; set; } = new Dictionary<string, double>();

        public void Validate(string path)
        {
            if (Shares.Count == 0)
            {
                throw new ContractException(path, "lineage composition is empty; shares must sum to 1");
            }

            double sum = 0;
            foreach (var pair in Shares)
            {
                if (double.IsNaN(pair.Value) || double.IsInfinity(pair.Value) || pair.Value < 0)
                {
                    throw new ContractException(path, "lineage share '" + pair.Key + "' must be a finite number >= 0, got " + pair.Value);
                }

                sum += pair.Value;
            }

            if (System.Math.Abs(sum - 1.0) > Tolerance)
            {
                throw new ContractException(path, "lineage shares must sum to 1, got " + sum);
            }
        }

        public static LineageComposition Normalize(Dictionary<string, double> raw)
        {
            double sum = 0;
            foreach (var pair in raw)
            {
                if (double.IsNaN(pair.Value) || double.IsInfinity(pair.Value) || pair.Value < 0)
                {
                    throw new ContractException("LineageComposition.Normalize", "share '" + pair.Key + "' must be a finite number >= 0, got " + pair.Value);
                }

                sum += pair.Value;
            }

            if (sum <= 0)
            {
                throw new ContractException("LineageComposition.Normalize", "shares must have a positive total, got " + sum);
            }

            var result = new LineageComposition();
            foreach (var pair in raw)
            {
                result.Shares[pair.Key] = pair.Value / sum;
            }

            return result;
        }
    }
}
