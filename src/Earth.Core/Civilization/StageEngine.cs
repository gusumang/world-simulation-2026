using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.Rail;
using Earth.Contracts.World;
using Earth.Core.Rail;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Civilization
{
    /// <summary>Civilization stages follow technology; the rail's stage only pulls (independent of the world era).</summary>
    public static class StageEngine
    {
        /// <summary>The highest stage whose threshold <paramref name="tech"/> reaches (a new civ is born at it, not at Prehistory).</summary>
        public static CivStage StageFor(double tech, StageConfig cfg)
        {
            var s = (int)CivStage.Prehistory;
            while (s < (int)CivStage.Future && tech >= cfg.Thresholds[s + 1])
            {
                s++;
            }

            return (CivStage)s;
        }

        /// <summary>Civilizations that own at least one region (a landless one's stage stands still until it gets land).</summary>
        public static HashSet<string> Landed(SimWorld world)
        {
            var landed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var region in world.Regions.Values)
            {
                if (region.OwnerCivId != null)
                {
                    landed.Add(region.OwnerCivId);
                }
            }

            return landed;
        }

        /// <summary>
        /// Each living civilization that owns land now but was not in <paramref name="landedBefore"/> (newly founded, or back
        /// after centuries without land, by any path) takes its land's stage at once. A rail civ starts no lower than one stage
        /// under its rail stage: land below that stage's threshold is lifted to it, so the stage holds.
        /// </summary>
        public static void Reland(SimWorld world, StageConfig cfg, RailData rail, HashSet<string> landedBefore)
        {
            var now = Landed(world);
            now.ExceptWith(landedBefore);
            foreach (var id in now)
            {
                var civ = world.Civ(id);
                if (civ == null)
                {
                    continue;
                }

                var railStage = RailOwnership.StageAt(rail, id, world.Year);
                if (railStage != null && railStage.Value > CivStage.Prehistory)
                {
                    var floor = cfg.Thresholds[(int)railStage.Value - 1];
                    foreach (var region in world.Regions.Values)
                    {
                        if (region.OwnerCivId == id && WarEngine.Var(region, CoreVariable.Technology) < floor)
                        {
                            region.Variables[CoreVariable.Technology] = floor;
                        }
                    }
                }

                civ.Stage = StageFor(CivTechnology(world, id), cfg);
            }
        }

        /// <summary>Population-weighted technology of a civilization's regions; NaN when it owns none.</summary>
        public static double CivTechnology(SimWorld world, string civId)
        {
            double weighted = 0, population = 0, plain = 0;
            var count = 0;
            foreach (var region in world.Regions.Values)
            {
                if (region.OwnerCivId != civId)
                {
                    continue;
                }

                var tech = WarEngine.Var(region, CoreVariable.Technology);
                var pop = Math.Max(0, region.Population);
                weighted += tech * pop;
                population += pop;
                plain += tech;
                count++;
            }

            if (count == 0)
            {
                return double.NaN;
            }

            return population > 0 ? weighted / population : plain / count;
        }

        public static void Tick(SimWorld world, SimOptions options, RailData rail, double years)
        {
            if (!options.EmergentCivs || years <= 0)
            {
                return;
            }

            var cfg = options.Stages;
            foreach (var civ in world.Civs.Values)
            {
                var tech = CivTechnology(world, civ.Id);
                if (double.IsNaN(tech))
                {
                    continue;
                }

                var s = (int)civ.Stage;
                var railStage = RailOwnership.StageAt(rail, civ.Id, world.Year);
                var railAhead = railStage != null && (int)railStage.Value > s;
                var canAdvance = s < (int)CivStage.Future
                    && (tech >= cfg.Thresholds[s + 1] || (railAhead && tech >= cfg.Thresholds[s + 1] - cfg.RailPullSlack));
                var shouldFall = !canAdvance && s > (int)CivStage.Prehistory && tech < cfg.Thresholds[s] - cfg.Hysteresis;
                if (!canAdvance && !shouldFall)
                {
                    continue;
                }

                var rate = cfg.AdvanceRatePerYear * years;
                if (canAdvance && railAhead)
                {
                    rate *= 1 + cfg.RailPullBoost * options.HistoryFidelity;
                }

                if (world.Rng.Get("stage:" + civ.Id).NextDouble() >= 1 - Math.Exp(-rate))
                {
                    continue;
                }

                var ev = new CausalEvent { Kind = "civ.stage", Time = world.Year, SummaryKey = "civ.stage" };
                ev.TopInputs.Add(new CausalInput { Name = TraitEngine.CivTag(civ.Id), Contribution = 1 });
                ev.TopInputs.Add(new CausalInput { Name = "technology", Contribution = tech });
                ev.TopInputs.Add(new CausalInput { Name = "railStage", Contribution = railStage == null ? -1 : (int)railStage.Value });
                ev.TopInputs.Add(new CausalInput { Name = canAdvance ? "up" : "down", Contribution = 1 });
                world.Causality.AppendNew("stage", ev);
                civ.Stage = (CivStage)(canAdvance ? s + 1 : s - 1);
            }
        }
    }
}
