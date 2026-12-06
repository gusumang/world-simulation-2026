namespace Earth.Core.Diffusion
{
    /// <summary>Numbers of literacy and the spread of leanings (plan 4e-3b). All are Claude's drafts; tunable.</summary>
    public sealed class DiffusionConfig
    {
        /// <summary>Literacy a civ heads towards at the start of each stage (index = (int)CivStage).</summary>
        public double[] LiteracyBase { get; set; } = { 0, 0.05, 0.15, 0.5, 0.9, 0.98 };

        /// <summary>Yearly share of the gap to the target literacy that closes.</summary>
        public double LiteracyRate { get; set; } = 0.02;

        /// <summary>Yearly technology push of a region = this × its civ's literacy.</summary>
        public double LiteracyTech { get; set; } = 0.01;

        /// <summary>Support sharpness is multiplied by 1 + this × literacy.</summary>
        public double LiteracySharpness { get; set; } = 2.0;

        /// <summary>Yearly share of the gap to a neighbouring civ's actual values that a region's leanings close.</summary>
        public double SpreadRate { get; set; } = 0.004;

        /// <summary>Multiplier on spread by the receiving civ's stage (index = (int)CivStage).</summary>
        public double[] SpreadEra { get; set; } = { 0.1, 0.2, 0.4, 0.8, 1, 1 };

        /// <summary>Official ideologies this far apart or more block spread entirely.</summary>
        public double SpreadBlock { get; set; } = 0.4;

        /// <summary>The distance used when either civ has no official ideology.</summary>
        public double MissingIdeologyDistance { get; set; } = 0.5;
    }
}
