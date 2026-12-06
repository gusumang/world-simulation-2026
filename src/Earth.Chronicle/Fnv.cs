using System.Text;

namespace Earth.Chronicle
{
    public static class Fnv
    {
        private const ulong OffsetBasis = 0xcbf29ce484222325UL;
        private const ulong Prime = 0x100000001b3UL;

        /// <summary>FNV-1a 64 over the UTF-8 bytes of the parts joined with '\u001f' (same algorithm as Earth.Core StableHash).</summary>
        public static ulong Hash(params string[] parts)
        {
            var hash = OffsetBasis;
            foreach (var b in Encoding.UTF8.GetBytes(string.Join("\u001f", parts)))
            {
                hash ^= b;
                hash *= Prime;
            }

            return hash;
        }
    }
}
