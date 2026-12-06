using Earth.Core.Decisions;
using Earth.Core.Rng;

namespace Earth.Core.Social
{
    /// <summary>Residents keep no stored personality: traits and obedience come from a stable hash of the resident id.</summary>
    public static class ResidentTraits
    {
        public static double[] Traits(string residentId)
        {
            var t = new double[DecisionSpec.TraitCount];
            for (var i = 0; i < t.Length; i++)
            {
                t[i] = Unit("trait:" + residentId + ":" + i);
            }

            return t;
        }

        public static double Obedience(string residentId)
        {
            return Unit("obey:" + residentId);
        }

        /// <summary>A stable number in [0,1) for a key.</summary>
        public static double Unit(string key)
        {
            return (StableHash.Fnv1a64(key) >> 11) * (1.0 / (1UL << 53));
        }
    }
}
