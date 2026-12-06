using System.Collections.Generic;
using Earth.Contracts.Causality;

namespace Earth.Chronicle
{
    public static class CivTagReader
    {
        private const string Prefix = "civ:";

        /// <summary>The "civ:" tags of the event, in tag order (the order is the role).</summary>
        public static IReadOnlyList<string> CivsOf(CausalEvent e)
        {
            var list = new List<string>();
            foreach (var input in e.TopInputs)
            {
                if (input.Name.StartsWith(Prefix, System.StringComparison.Ordinal))
                {
                    list.Add(input.Name.Substring(Prefix.Length));
                }
            }

            return list;
        }
    }
}
