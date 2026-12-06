using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.World;
using Earth.Core.Decisions;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Social
{
    /// <summary>
    /// Residents of a held region choose an action, carry it on for several soticks and decide again when it ends, when hunger or
    /// threat becomes severe, or when the leader's order changes. Obedient residents follow the order; the rest ask the network.
    /// </summary>
    public static class ResidentAI
    {
        private const double HoursPerYear = 8760.0;

        public static void Tick(SimWorld world, SimOptions options, string regionId, double t, double h, List<Resident> alive)
        {
            var provider = options.ResidentProvider ?? throw new ContractException("ResidentAI", "ResidentAI needs SimOptions.ResidentProvider");
            var catalog = options.ResidentCatalog ?? throw new ContractException("ResidentAI", "ResidentAI needs SimOptions.ResidentCatalog");
            if (alive.Count == 0)
            {
                return;
            }

            var c = options.Social;
            var hold = world.Holds[regionId];
            var region = world.Regions[regionId];
            var hunger = 1 - Var(region, CoreVariable.Food);
            var stability = Var(region, CoreVariable.Stability);
            var civ = region.OwnerCivId == null ? null : world.Civ(region.OwnerCivId);
            var atWar = civ != null && AtWar(world, civ.Id);
            var threat = Math.Max(1 - stability, atWar ? 1.0 : 0.0);
            var alarm = hunger >= c.InterruptHunger || threat >= c.InterruptThreat;
            var redecideAll = (alarm && !hold.Alarm) || hold.Order != hold.OrderSeen;
            hold.Alarm = alarm;
            hold.OrderSeen = hold.Order;

            var offered = catalog.AvailableAt(civ?.Stage ?? CivStage.Prehistory);
            var orderValid = hold.Order.Length > 0 && Array.IndexOf(offered, hold.Order) >= 0;
            var rng = world.Rng.Get("resident-ai:" + regionId);
            var hours = h * HoursPerYear;
            var timeOfDay = Frac(t * HoursPerYear / 24.0);
            var weather = Math.Pow(ResidentTraits.Unit("weather:" + regionId + ":" + (long)Math.Floor(t * 365.25)), 3);
            var rumor = Math.Pow(ResidentTraits.Unit("rumor:" + regionId + ":" + (long)Math.Floor(t * 52)), 2);

            foreach (var r in alive)
            {
                var resting = r.Action == "rest" || r.Action == "sleep";
                r.Fatigue = Math.Max(0, Math.Min(1, r.Fatigue + (resting ? -c.RecoveryPerHour : c.FatiguePerHour) * hours));
                if (!redecideAll && r.Action.Length > 0 && t < r.ActionUntilYear)
                {
                    continue;
                }

                var obedience = ResidentTraits.Obedience(r.Id);
                var strength = orderValid ? hold.OrderStrength : 0.0;
                string chosen;
                if (orderValid && rng.NextDouble() < obedience * strength * (alarm ? 0.5 : 1.0))
                {
                    chosen = hold.Order;
                }
                else
                {
                    var situation = new DecisionSituation
                    {
                        Traits = ResidentTraits.Traits(r.Id),
                        Hunger = hunger,
                        Safety = stability,
                        Fatigue = r.Fatigue,
                        TimeOfDay = timeOfDay,
                        Obedience = obedience,
                        OrderStrength = strength,
                        Weather = weather,
                        Rumor = rumor,
                        NeighborThreat = atWar ? 1.0 : 0.0,
                    };
                    var ctx = DecisionInputs.Build(r.Id, DecisionTier.Resident, situation, offered);
                    chosen = provider.Decide(ctx).Chosen;
                    options.ResidentLog?.Add(new DecisionRecord
                    {
                        PersonId = r.Id,
                        Tier = DecisionTier.Resident.ToString(),
                        Year = t,
                        InputNames = ctx.InputNames,
                        Inputs = ctx.Inputs,
                        Options = ctx.Options,
                        Chosen = chosen,
                    });
                }

                r.Action = chosen;
                var span = c.ActionSoTicksMax - c.ActionSoTicksMin + 1;
                r.ActionUntilYear = t + (c.ActionSoTicksMin + (int)(rng.NextDouble() * span)) * c.SoTickYears;
            }
        }

        private static double Var(RegionState r, CoreVariable v)
        {
            return r.Variables.TryGetValue(v, out var x) ? x : 0.5;
        }

        private static bool AtWar(SimWorld world, string civId)
        {
            foreach (var war in world.Wars.Values)
            {
                if (war.AttackerSide.Contains(civId) || war.DefenderSide.Contains(civId))
                {
                    return true;
                }
            }

            return false;
        }

        private static double Frac(double x)
        {
            return x - Math.Floor(x);
        }
    }
}
