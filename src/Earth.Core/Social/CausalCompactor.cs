using System;
using Earth.Core.World;

namespace Earth.Core.Social
{
    /// <summary>
    /// Drops the detailed inputs of per-person causal events once the people are long dead (their generation plus two more); civ:, historical: and office: tags stay.
    /// Ids, cause links, summary keys and region records stay, so the cause chain can still be walked backwards.
    /// </summary>
    public static class CausalCompactor
    {
        // Tags that name a civ, a historical figure or an office stay for good so those links can still be read after compaction.
        private static bool IsKept(string name) =>
            name.StartsWith("civ:", StringComparison.Ordinal) || name.StartsWith("historical:", StringComparison.Ordinal) || name.StartsWith("office:", StringComparison.Ordinal);

        /// <summary>Returns how many events were compacted now.</summary>
        public static int Compact(SimWorld world, SocialConfig c)
        {
            var keepYears = c.Retention.PersonGenerations * c.GenerationYears;
            var count = 0;
            foreach (var e in world.Causality.All)
            {
                if (e.PersonIds.Count == 0 || e.TopInputs.Count == 0)
                {
                    continue;
                }

                var expired = true;
                foreach (var id in e.PersonIds)
                {
                    var p = world.Person(id);
                    if (p == null || !p.DeathYear.HasValue || world.Year < p.DeathYear.Value + keepYears)
                    {
                        expired = false;
                        break;
                    }
                }

                if (expired)
                {
                    if (e.TopInputs.RemoveAll(t => !IsKept(t.Name)) > 0)
                    {
                        count++;
                    }
                }
            }

            return count;
        }
    }
}
