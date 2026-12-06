namespace Earth.Core.Doctrine
{
    /// <summary>Rules of ideology doctrines (plan 4e-4b). Rates are per year.</summary>
    public sealed class DoctrineConfig
    {
        /// <summary>How far full radicalism pushes a shape field away from 0.5 (times 2 × (field − 0.5)).</summary>
        public double RadicalReach { get; set; } = 0.3;

        public double MixRate { get; set; } = 0.005;

        public double MixMax { get; set; } = 0.2;

        /// <summary>Distance between shape and leanings that costs no grip.</summary>
        public double DeclineFree { get; set; } = 0.08;

        public double DeclineRate { get; set; } = 0.02;

        public double RecoverRate { get; set; } = 0.01;

        public double RadicalRate { get; set; } = 0.1;

        public double RadicalDecay { get; set; } = 0.02;

        public double SplitFree { get; set; } = 0.05;

        public double SplitUnrest { get; set; } = 0.2;
    }
}
