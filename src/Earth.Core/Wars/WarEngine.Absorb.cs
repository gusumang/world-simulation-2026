using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.Rail;
using Earth.Core.Causality;
using Earth.Core.Rail;
using Earth.Core.World;

namespace Earth.Core.Wars
{
    public static partial class WarEngine
    {
        /// <summary>
        /// A cell of a civ outside the rail that touches the land of a rail civ in its rail time is absorbed by that rail civ
        /// (the ordinal-first one if several), at <see cref="WarConfig.AbsorbRatePerYear"/>, while the rail civ is under its cell cap
        /// (rail-civs-lead design §2-3). The cell is held as a settlement, so the rail's own owner for it still takes it.
        /// </summary>
        public static void Absorb(SimWorld world, WarConfig cfg, RailData rail, WorldAdjacency? adjacency, double years)
        {
            if (adjacency == null || years <= 0 || cfg.AbsorbRatePerYear <= 0)
            {
                return;
            }

            // Borders are read from the owners at the start, so a cell absorbed now does not pass the border on this tick.
            var start = new Dictionary<string, string>(StringComparer.Ordinal);
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var r in world.Regions.Values)
            {
                if (r.OwnerCivId != null)
                {
                    start[r.Id] = r.OwnerCivId;
                    counts[r.OwnerCivId] = (counts.TryGetValue(r.OwnerCivId, out var n) ? n : 0) + 1;
                }
            }

            var chance = 1 - Math.Exp(-cfg.AbsorbRatePerYear * years);
            foreach (var region in world.Regions.Values)
            {
                var owner = region.OwnerCivId;
                if (owner == null || RailOwnership.IsRailCiv(rail, owner))
                {
                    continue;
                }

                string? taker = null;
                foreach (var n in adjacency.NeighborsOf(region.Id))
                {
                    if (!start.TryGetValue(n, out var o) || (taker != null && string.CompareOrdinal(o, taker) >= 0)
                        || !RailOwnership.InRailTime(rail, o, world.Year) || world.Civ(o) == null)
                    {
                        continue;
                    }

                    // A civ without a cap may grow without end.
                    if (!(CellCap(cfg, rail, o) is int cap) || counts[o] < cap)
                    {
                        taker = o;
                    }
                }

                if (taker == null || world.Rng.Get("absorb:" + region.Id).NextDouble() >= chance)
                {
                    continue;
                }

                var ev = new CausalEvent { Kind = "region.absorbed", Time = world.Year, RegionId = region.Id, SummaryKey = "region.absorbed" };
                ev.TopInputs.Add(new CausalInput { Name = "civ:" + owner, Contribution = 1 });
                CivTags.Append(ev, taker);
                world.Causality.AppendNew("region.absorb", ev);
                region.OwnerCivId = taker;
                world.OwnerOverrides[region.Id] = new OwnerOverride
                {
                    Kind = OverrideKind.Settlement,
                    RegionId = region.Id,
                    CivId = taker,
                    ConqueredYear = world.Year,
                    ConquestCausalId = ev.Id,
                };
                counts[owner]--;
                counts[taker]++;
            }
        }
    }
}
