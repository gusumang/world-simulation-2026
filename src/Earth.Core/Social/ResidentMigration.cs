using System;
using System.Collections.Generic;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Social
{
    /// <summary>Residents of held regions follow the migration flows in the same ratio as the population numbers.</summary>
    public static class ResidentMigration
    {
        /// <summary>
        /// A held source region sends round(Amount x residents / start population) residents per flow (picked in id order).
        /// They move to a held destination (and decide again) or disappear when the destination is not held (it then lives as numbers only).
        /// </summary>
        public static void Follow(SimWorld world, SimOptions options, IReadOnlyList<(string Src, string Dst, double Amount)> flows, IReadOnlyDictionary<string, double> startPopulation)
        {
            var next = new Dictionary<string, int>(StringComparer.Ordinal);
            var pool = new Dictionary<string, IReadOnlyList<Resident>>(StringComparer.Ordinal);
            foreach (var f in flows)
            {
                if (!IsHeld(world, f.Src) || !startPopulation.TryGetValue(f.Src, out var start) || !(start > 0))
                {
                    continue;
                }

                if (!pool.TryGetValue(f.Src, out var residents))
                {
                    residents = world.ResidentsOf(f.Src);
                    pool[f.Src] = residents;
                    next[f.Src] = 0;
                }

                var n = (int)Math.Round(f.Amount * residents.Count / start);
                var held = IsHeld(world, f.Dst);
                for (var i = 0; i < n && next[f.Src] < residents.Count; i++)
                {
                    var r = residents[next[f.Src]++];
                    if (held)
                    {
                        r.Action = "";
                        world.MoveResident(r, f.Dst);
                    }
                    else
                    {
                        world.RemoveResident(r);
                    }
                }
            }
        }

        private static bool IsHeld(SimWorld world, string regionId) =>
            world.Holds.TryGetValue(regionId, out var h) && h.Active;
    }
}
