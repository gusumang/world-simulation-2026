using System.Text;

namespace Earth.Core.Rng
{
    /// <summary>
    /// A hash that is identical on every machine and every run. string.GetHashCode() is randomized per
    /// process, so it must never influence simulation results.
    /// </summary>
    public static class StableHash
    {
        private const ulong OffsetBasis = 0xcbf29ce484222325UL;
        private const ulong Prime = 0x100000001b3UL;

        /// <summary>FNV-1a 64-bit over the UTF-8 bytes of the text.</summary>
        public static ulong Fnv1a64(string text)
        {
            var hash = OffsetBasis;
            foreach (var b in Encoding.UTF8.GetBytes(text))
            {
                hash ^= b;
                hash *= Prime;
            }

            return hash;
        }
    }
}
