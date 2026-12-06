using System;
using Earth.Contracts;

namespace Earth.Core.Decisions
{
    /// <summary>Layer sizes: inputs, exactly three hidden layers (design §7-2), outputs.</summary>
    public sealed class MlpShape
    {
        public int Inputs { get; set; }

        public int[] Hidden { get; set; } = Array.Empty<int>();

        public int Outputs { get; set; }

        public void Validate()
        {
            if (Hidden == null || Hidden.Length != 3)
            {
                throw new ContractException("MlpShape", "exactly 3 hidden layers are required");
            }

            if (Inputs <= 0 || Outputs <= 0 || Array.Exists(Hidden, h => h <= 0))
            {
                throw new ContractException("MlpShape", "all layer sizes must be positive");
            }
        }

        /// <summary>Layer widths from input to output.</summary>
        public int[] Dims()
        {
            return new[] { Inputs, Hidden[0], Hidden[1], Hidden[2], Outputs };
        }
    }
}
