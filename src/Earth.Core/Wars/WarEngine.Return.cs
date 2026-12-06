using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.Rail;
using Earth.Core.Causality;
using Earth.Core.Endings;
using Earth.Core.Rail;
using Earth.Core.World;

namespace Earth.Core.Wars
{
    public static partial class WarEngine
    {
        /// <summary>
        /// A cell the rail now gives to a living modern rail civ (one without a rail end year) but another civ holds by an
        /// override goes back to it without war, at <see cref="ReturnChance"/>, even after Reclaim settled the override;
        /// the holder's freedom (interventions) slows it and a fully freed holder keeps the cell (docs/wars.md, modern return).
        /// </summary>
        public static void Return(SimWorld world, WarConfig cfg, RailData rail, double historyFidelity, double years)
        {
            if (years <= 0 || historyFidelity <= 0 || cfg.ModernReturnRatePerYear <= 0)
            {
                return;
            }

            List<(OwnerOverride Over, string Owner)>? returned = null;
            foreach (var over in world.OwnerOverrides.Values)
            {
                var owner = RailOwnership.OwnerAt(rail, over.RegionId, world.Year);
                if (owner == null || owner == over.CivId || RailOwnership.FinalEndYear(rail, owner) != null || world.Civ(owner) == null)
                {
                    continue;
                }

                var chance = ReturnChance(cfg, EndingEngine.RailPull(world, historyFidelity, over.CivId), years);
                if (chance > 0 && world.Rng.Get("return:" + over.RegionId).NextDouble() < chance)
                {
                    (returned ??= new List<(OwnerOverride, string)>()).Add((over, owner));
                }
            }

            foreach (var (over, owner) in returned ?? new List<(OwnerOverride, string)>())
            {
                var ev = new CausalEvent { Kind = "region.returned", Time = world.Year, RegionId = over.RegionId, SummaryKey = "region.returned" };
                ev.TopInputs.Add(new CausalInput { Name = "civ:" + over.CivId, Contribution = 1 });
                CivTags.Append(ev, owner);
                Transfer(world, over, owner, "region.return", ev);
            }
        }

        /// <summary>Probability that a held modern rail cell returns during <paramref name="years"/>, given the rail's pull on the holder.</summary>
        public static double ReturnChance(WarConfig cfg, double pull, double years)
        {
            return 1 - Math.Exp(-cfg.ModernReturnRatePerYear * years * pull);
        }
    }
}
