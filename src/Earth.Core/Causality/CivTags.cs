using System;
using System.Collections.Concurrent;
using Earth.Contracts.Causality;

namespace Earth.Core.Causality
{
    /// <summary>
    /// "civ:&lt;id&gt;" tags on causal events, so the screen can tell which countries an event belongs to. Tags always go
    /// at the end of TopInputs and their order is the role (country detail design §5-1). No engine reads the new tags.
    /// </summary>
    public static class CivTags
    {
        public const string Prefix = "civ:";

        // Shadow worlds run on other threads.
        private static readonly ConcurrentDictionary<string, string> Cache = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

        /// <summary>The tag of a civ: the same string instance every time.</summary>
        public static string Of(string civId)
        {
            return Cache.GetOrAdd(civId, id => Prefix + id);
        }

        /// <summary>Appends the civs' tags in order, skipping nulls and tags the event already has.</summary>
        public static void Append(CausalEvent e, params string?[] civIds)
        {
            foreach (var id in civIds)
            {
                if (id == null)
                {
                    continue;
                }

                var tag = Of(id);
                if (!Has(e, tag))
                {
                    e.TopInputs.Add(new CausalInput { Name = tag, Contribution = 1 });
                }
            }
        }

        internal static bool Has(CausalEvent e, string tag)
        {
            foreach (var input in e.TopInputs)
            {
                if (input.Name == tag)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
