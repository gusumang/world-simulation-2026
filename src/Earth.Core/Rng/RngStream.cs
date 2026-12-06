using System;

namespace Earth.Core.Rng
{
    /// <summary>SplitMix64 generator. The whole state is one ulong, so it is cheap to snapshot and restore.</summary>
    public sealed class RngStream
    {
        private const ulong Gamma = 0x9E3779B97F4A7C15UL;

        private RngStream(ulong state)
        {
            State = state;
        }

        public ulong State { get; set; }

        public static RngStream FromState(ulong state)
        {
            return new RngStream(state);
        }

        /// <summary>SplitMix64 finalizer; also used to turn (seed, key) into a well-spread initial state.</summary>
        internal static ulong Mix64(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public ulong NextUInt64()
        {
            State += Gamma;
            return Mix64(State);
        }

        /// <summary>Uniform in [0, 1) using the top 53 bits.</summary>
        public double NextDouble()
        {
            return (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);
        }

        /// <summary>Uniform integer in [0, maxExclusive). The modulo-free bias is negligible for simulation use.</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "maxExclusive must be positive, got " + maxExclusive);
            }

            return (int)(NextDouble() * maxExclusive);
        }
    }
}
