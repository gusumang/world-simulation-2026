using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.Rail;
using Earth.Core.Causality;
using Earth.Core.Diplomacy;
using Earth.Core.Rail;
using Earth.Core.World;

namespace Earth.Core.Wars
{
    public static partial class WarEngine
    {
        /// <summary>
        /// A conquered region stays with the conqueror. When the rail's owner for it changes, that civilization gets a
        /// chance to take it back (only if it is at war with the conqueror or holds a grudge); otherwise, or when the
        /// window runs out, the conquest is settled and the rail is re-based on the new owner. A settled cell of a modern rail
        /// civ can still go back to it (<see cref="Return"/>).
        /// </summary>
        public static void Reclaim(SimWorld world, WarConfig cfg, DiplomacyConfig dip, RailData rail, double historyFidelity, double years)
        {
            foreach (var regionId in new List<string>(world.OwnerOverrides.Keys))
            {
                var over = world.OwnerOverrides[regionId];
                if (over.Kind != OverrideKind.Conquest)
                {
                    continue;
                }

                var current = RailOwnership.OwnerAt(rail, regionId, world.Year) ?? "";
                if (current == over.RailOwnerId)
                {
                    over.RailChangedYear = null;
                    continue;
                }

                over.RailChangedYear = over.RailChangedYear ?? world.Year;
                if (current.Length == 0
                    || world.Civ(current) == null
                    || RegionsOf(world, current).Count == 0
                    || world.Year - over.RailChangedYear.Value > cfg.ReclaimWindowYears)
                {
                    Settle(world, over, current);
                    continue;
                }

                if (current == over.CivId)
                {
                    world.OwnerOverrides.Remove(regionId);
                    continue;
                }

                var grudge = DiplomacyEngine.Axes(world, dip, current, over.CivId).Grudge;
                if (years <= 0 || !(AtWar(world, current, over.CivId) || grudge >= cfg.ReclaimMinGrudge))
                {
                    continue;
                }

                var theirs = Strength(world, over.CivId);
                var ratio = theirs > 0 ? Strength(world, current) / theirs : cfg.ReclaimStrengthMax;
                var since = world.Year - over.ConqueredYear;
                var chance = ReclaimChance(cfg, historyFidelity, years, since, ratio, grudge);
                if (world.Rng.Get("reclaim:" + regionId).NextDouble() < chance)
                {
                    TakeBack(world, over, current, historyFidelity, since, ratio, grudge);
                }
            }
        }

        /// <summary>Probability that the old owner takes the region back during <paramref name="years"/>.</summary>
        public static double ReclaimChance(WarConfig cfg, double historyFidelity, double years, double yearsSinceConquest, double strengthRatio, double grudge)
        {
            var time = Math.Pow(0.5, Math.Max(0, yearsSinceConquest) / cfg.ReclaimHalfLifeYears);
            var strength = Math.Max(cfg.ReclaimStrengthMin, Math.Min(cfg.ReclaimStrengthMax, strengthRatio));
            return 1 - Math.Exp(-cfg.ReclaimRatePerYear * years * historyFidelity * time * strength * (1 + grudge));
        }

        private static void Settle(SimWorld world, OwnerOverride over, string current)
        {
            if (current == over.CivId)
            {
                world.OwnerOverrides.Remove(over.RegionId);
                return;
            }

            over.RailOwnerId = current;
            over.RailChangedYear = null;
        }

        private static void TakeBack(SimWorld world, OwnerOverride over, string newOwner, double fidelity, double since, double ratio, double grudge)
        {
            var conqueror = over.CivId;
            var ev = new CausalEvent { Kind = "region.reclaimed", Time = world.Year, RegionId = over.RegionId, SummaryKey = "region.reclaimed" };
            ev.TopInputs.Add(new CausalInput { Name = "HistoryFidelity", Contribution = fidelity });
            ev.TopInputs.Add(new CausalInput { Name = "TimeSinceConquest", Contribution = since });
            ev.TopInputs.Add(new CausalInput { Name = "Strength", Contribution = ratio });
            ev.TopInputs.Add(new CausalInput { Name = "Grudge", Contribution = grudge });
            CivTags.Append(ev, newOwner, conqueror);
            Transfer(world, over, newOwner, "region.reclaim", ev);
            DiplomacyEngine.Record(world, newOwner, conqueror, RelationEventKind.Conquered, 0.5, new[] { ev.Id });
        }

        /// <summary>Hands an overridden region to a new owner: the event follows the conquest that made the override, which is removed.</summary>
        private static void Transfer(SimWorld world, OwnerOverride over, string newOwner, string stream, CausalEvent ev)
        {
            if (world.Causality.Get(over.ConquestCausalId) != null)
            {
                ev.CauseIds.Add(over.ConquestCausalId);
            }

            world.Causality.AppendNew(stream, ev);
            world.Regions[over.RegionId].OwnerCivId = newOwner;
            world.OwnerOverrides.Remove(over.RegionId);
        }
    }
}
