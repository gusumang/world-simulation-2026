using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.Interventions;
using Earth.Contracts.World;
using Earth.Core.World;

namespace Earth.Core.Engine
{
    /// <summary>
    /// Natural droughts. Each region draws from its own random stream, with a chance that depends on its climate (dry
    /// and erratic regions suffer more) and the years passed. A drought cuts Food, which the economy edges turn into price and unrest.
    /// </summary>
    public static class DroughtEngine
    {
        /// <summary>Returns the ids (ordinal order) of the regions that had a drought.</summary>
        public static List<string> Tick(SimWorld world, EconomyConfig cfg, ClimateConfig climate, double? eraYear, LayerConfig layers, double years, Civilization.TraitConfig? traits = null)
        {
            var hit = new List<string>();
            if (years <= 0)
            {
                return hit;
            }

            foreach (var region in world.Regions.Values)
            {
                var c = ClimateEngine.Effective(region, climate, eraYear);
                var dry = climate.DroughtDry * (0.5 - c.Rainfall);
                var variability = climate.DroughtVariability * (c.Variability - 0.5);
                var factor = Math.Max(climate.DroughtMinFactor, 1 + dry + variability);
                var perYear = Math.Min(1.0, cfg.DroughtChancePerYear * factor);
                var chance = 1.0 - Math.Pow(1.0 - perYear, years);
                if (world.Rng.Get("drought:" + region.Id).NextDouble() >= chance)
                {
                    continue;
                }

                PressureApplier.Apply(world, new[] { new Pressure { Variable = CoreVariable.Food, RegionId = region.Id, Delta = cfg.DroughtFoodDelta } }, layers);
                var ev = new CausalEvent { Kind = "nature.drought", Time = world.Year, RegionId = region.Id, SummaryKey = "nature.drought" };
                ev.TopInputs.Add(new CausalInput { Name = "dry", Contribution = dry });
                ev.TopInputs.Add(new CausalInput { Name = "variability", Contribution = variability });
                world.Causality.AppendNew("nature", ev);
                if (traits != null)
                {
                    Civilization.TraitEngine.OnDrought(world, traits, region.Id);
                }

                hit.Add(region.Id);
            }

            return hit;
        }
    }
}
