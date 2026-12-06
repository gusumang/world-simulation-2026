using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Contracts.World;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Social
{
    public static class ResidentEngine
    {
        private const string Path = "ResidentEngine";

        /// <summary>The region's share of its civ's resident cap by population ratio; unowned land uses the per-region cap.</summary>
        public static int CivShare(SimWorld world, SocialConfig c, RegionState r)
        {
            if (r.Population < 1)
            {
                return 0;
            }

            if (r.OwnerCivId == null)
            {
                return (int)Math.Min(Math.Floor(r.Population), c.MaxResidentsPerRegion);
            }

            double total = 0;
            foreach (var other in world.Regions.Values)
            {
                if (other.OwnerCivId == r.OwnerCivId)
                {
                    total += other.Population;
                }
            }

            return total <= 0 ? 0 : (int)Math.Floor(c.MaxResidentsPerCiv * r.Population / total);
        }

        public static int TargetResidents(SimWorld world, RegionState r, SocialConfig c)
        {
            if (r.Population < 1)
            {
                return 0;
            }

            return (int)Math.Min(Math.Floor(r.Population), CivShare(world, c, r));
        }

        /// <summary>Starts keeping a region's residents: continues stored ones if the user left less than a lifespan ago, otherwise makes new ones.</summary>
        public static void Hold(SimWorld world, SimOptions options, string regionId)
        {
            var region = world.Region(regionId) ?? throw new ContractException(Path, "unknown region '" + regionId + "'");
            var c = options.Social;
            world.Holds.TryGetValue(regionId, out var hold);
            if (hold != null && hold.Active)
            {
                return;
            }

            var cap = region.OwnerCivId == null ? c.MaxTotalResidents : c.MaxResidentsPerCiv;
            var remaining = cap - ActiveResidentCount(world, region.OwnerCivId);
            var resume = hold != null && world.Year - hold.SinceYear <= c.LifespanYears;
            if (resume)
            {
                if (world.ResidentCount(regionId) > remaining)
                {
                    throw new ContractException(Path, "resident budget exhausted");
                }

                hold!.Active = true;
                SoTickEngine.CatchUp(world, options, regionId);
            }
            else
            {
                var target = TargetResidents(world, region, c);
                if (target >= 1 && remaining <= 0)
                {
                    throw new ContractException(Path, "resident budget exhausted");
                }

                RemoveResidents(world, regionId);
                hold = new RegionHold { RegionId = regionId, Active = true, SinceYear = world.Year };
                world.Holds[regionId] = hold;
                Populate(world, region, Math.Min(target, remaining));
            }

            var ev = new CausalEvent { Kind = "hold.started", Time = world.Year, RegionId = regionId, SummaryKey = "hold.started" };
            ev.TopInputs.Add(new CausalInput { Name = "residents", Contribution = world.ResidentsOf(regionId).Count });
            ev.TopInputs.Add(new CausalInput { Name = "resumed", Contribution = resume ? 1 : 0 });
            world.Causality.AppendNew("hold", ev);
        }

        /// <summary>Stops keeping the region. Its residents stay stored for a possible return.</summary>
        public static void Release(SimWorld world, string regionId)
        {
            if (!world.Holds.TryGetValue(regionId, out var hold) || !hold.Active)
            {
                return;
            }

            hold.Active = false;
            var ev = new CausalEvent { Kind = "hold.ended", Time = world.Year, RegionId = regionId, SummaryKey = "hold.ended" };
            ev.TopInputs.Add(new CausalInput { Name = "births", Contribution = hold.Births });
            ev.TopInputs.Add(new CausalInput { Name = "deaths", Contribution = hold.Deaths });
            world.Causality.AppendNew("hold", ev);
        }

        /// <summary>Residents of all held regions (test helper).</summary>
        public static int ActiveResidentCount(SimWorld world)
        {
            var n = 0;
            foreach (var hold in world.Holds.Values)
            {
                if (hold.Active)
                {
                    n += world.ResidentCount(hold.RegionId);
                }
            }

            return n;
        }

        /// <summary>Residents of held regions owned by <paramref name="civId"/> (null: unowned land).</summary>
        public static int ActiveResidentCount(SimWorld world, string? civId)
        {
            var n = 0;
            foreach (var hold in world.Holds.Values)
            {
                if (hold.Active && world.Regions.TryGetValue(hold.RegionId, out var r) && r.OwnerCivId == civId)
                {
                    n += world.ResidentCount(hold.RegionId);
                }
            }

            return n;
        }

        private static void RemoveResidents(SimWorld world, string regionId)
        {
            foreach (var r in world.ResidentsOf(regionId))
            {
                world.RemoveResident(r);
            }
        }

        private static void Populate(SimWorld world, RegionState region, int count)
        {
            var rng = world.Rng.Get("hold:" + region.Id);
            var lineages = new List<KeyValuePair<string, double>>(region.Lineage.Shares);
            lineages.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            for (var i = 0; i < count; i++)
            {
                var age = rng.NextDouble() * 60;
                var female = rng.NextDouble() < 0.5;
                var roll = rng.NextDouble();
                var lineage = lineages.Count > 0 ? lineages[lineages.Count - 1].Key : "";
                double acc = 0;
                foreach (var l in lineages)
                {
                    acc += l.Value;
                    if (roll < acc)
                    {
                        lineage = l.Key;
                        break;
                    }
                }

                world.AddResident(region.Id, world.Year - age, female, lineage, null);
            }
        }
    }
}
