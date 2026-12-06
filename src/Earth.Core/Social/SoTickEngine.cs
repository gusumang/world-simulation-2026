using System;
using System.Collections.Generic;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Social
{
    /// <summary>Advances the residents of held regions in soticks: ageing, death and birth. The region's own numbers stay the reference.</summary>
    public static class SoTickEngine
    {
        /// <summary>How many soticks a stretch of years takes: one per SoTickYears, at least 1, at most MaxSoTicksPerStep, and fewer for huge crowds.</summary>
        public static int StepCount(SocialConfig c, double years, int residents, double? soTickYears = null)
        {
            var steps = (int)Math.Min(c.MaxSoTicksPerStep, Math.Max(1, Math.Ceiling(years / (soTickYears ?? c.SoTickYears) - 1e-6)));
            var byBudget = (int)Math.Max(1, Math.Min(int.MaxValue, c.MaxResidentSoTicksPerStep / Math.Max(1, residents)));
            return Math.Min(steps, byBudget);
        }

        /// <summary>The times of <paramref name="steps"/> equal steps from <paramref name="from"/>; the last one is exactly <paramref name="to"/>.</summary>
        public static double[] SoTickTimes(double from, double to, int steps)
        {
            var times = new double[steps];
            var h = (to - from) / steps;
            for (var i = 0; i < steps; i++)
            {
                times[i] = i == steps - 1 ? to : from + (i + 1) * h;
            }

            return times;
        }

        /// <summary>Advances every held (active) region over [fromYear, toYear], in region id order.</summary>
        public static void TickActive(SimWorld world, SimOptions options, double fromYear, double toYear, double? soTickYears = null)
        {
            var ids = new List<string>();
            foreach (var hold in world.Holds.Values)
            {
                if (hold.Active)
                {
                    ids.Add(hold.RegionId);
                }
            }

            foreach (var id in ids)
            {
                var steps = StepCount(options.Social, toYear - fromYear, world.ResidentCount(id), soTickYears);
                Advance(world, options, id, fromYear, toYear, steps, options.ResidentAI);
            }
        }

        /// <summary>Brings stored residents up to the current year after the user was away, in steps of at most CatchUpStepYears.</summary>
        public static void CatchUp(SimWorld world, SimOptions options, string regionId)
        {
            var hold = world.Holds[regionId];
            var gap = world.Year - hold.SinceYear;
            if (gap <= 0)
            {
                return;
            }

            var steps = (int)Math.Max(1, Math.Ceiling(gap / options.Social.CatchUpStepYears - 1e-9));
            Advance(world, options, regionId, hold.SinceYear, world.Year, steps);
        }

        /// <summary>Runs <paramref name="steps"/> equal soticks over [fromYear, toYear] for one region.</summary>
        public static void Advance(SimWorld world, SimOptions options, string regionId, double fromYear, double toYear, int steps, bool decide = false)
        {
            var c = options.Social;
            var region = world.Regions[regionId];
            var hold = world.Holds[regionId];
            var rng = world.Rng.Get("sotick:" + regionId);
            var alive = new List<Resident>(world.ResidentsOf(regionId));
            var others = ResidentEngine.ActiveResidentCount(world, region.OwnerCivId) - (hold.Active ? alive.Count : 0);
            var target = ResidentEngine.TargetResidents(world, region, c);
            var h = (toYear - fromYear) / steps;
            var times = SoTickTimes(fromYear, toYear, steps);
            foreach (var t in times)
            {
                var start = alive.Count;
                var excess = Math.Max(0, start - target) / (double)Math.Max(1, start);
                var survivors = new List<Resident>(alive.Count);
                foreach (var r in alive)
                {
                    var age = t - r.BirthYear;
                    var rate = c.DeathBasePerYear + c.DeathAgeScalePerYear * Math.Exp(c.DeathAgeGrowth * age) + c.ExcessDeathPerYear * excess;
                    if (rng.NextDouble() < 1 - Math.Exp(-rate * h))
                    {
                        world.RemoveResident(r);
                        hold.Deaths++;
                    }
                    else
                    {
                        survivors.Add(r);
                    }
                }

                var k = Math.Min(2.0, target / (double)Math.Max(1, survivors.Count));
                var fertileCandidates = survivors.Count;
                for (var m = 0; m < fertileCandidates; m++)
                {
                    var mother = survivors[m];
                    if (!mother.IsFemale)
                    {
                        continue;
                    }

                    var age = t - mother.BirthYear;
                    if (age < c.FertileFromAge || age >= c.FertileToAge)
                    {
                        continue;
                    }

                    if (rng.NextDouble() >= 1 - Math.Exp(-c.BirthPerYear * k * h))
                    {
                        continue;
                    }

                    var full = region.OwnerCivId == null
                        ? survivors.Count >= c.MaxResidentsPerRegion || others + survivors.Count >= c.MaxTotalResidents
                        : survivors.Count >= target || others + survivors.Count >= c.MaxResidentsPerCiv;
                    if (full)
                    {
                        continue;
                    }

                    survivors.Add(world.AddResident(regionId, t, rng.NextDouble() < 0.5, mother.LineageId, mother.Id));
                    hold.Births++;
                }

                alive = survivors;
                if (decide)
                {
                    ResidentAI.Tick(world, options, regionId, t, h, alive);
                }
            }

            hold.SinceYear = toYear;
        }
    }
}
