using System;
using System.Collections.Generic;
using Earth.Contracts.Interventions;
using Earth.Contracts.Rail;
using Earth.Contracts.World;
using Earth.Core.Engine;
using Earth.Core.World;

namespace Earth.Core.Rail
{
    /// <summary>
    /// Applies a rail event's pushes. A push names its region or civ, else it targets the event's regions (all regions
    /// if the event has none). Regions and civs this world does not have (history branched) are skipped. Pushes are
    /// clamped like interventions.
    /// </summary>
    public static class RailEffects
    {
        /// <param name="scale">Multiplies every push before the clamp (a Scale answer to a decision point).</param>
        public static void Apply(SimWorld world, RailEvent e, IReadOnlyList<Pressure> effects, ClampPolicy clamp, LayerConfig layers, double scale = 1)
        {
            var pressures = new List<Pressure>();
            foreach (var effect in effects)
            {
                var delta = Math.Min(Math.Max(effect.Delta * scale, -clamp.MaxLossFraction), clamp.MaxGainFraction);
                foreach (var regionId in Targets(world, e, effect))
                {
                    pressures.Add(new Pressure { Variable = effect.Variable, RegionId = regionId, Delta = delta });
                }
            }

            PressureApplier.Apply(world, pressures, layers);
        }

        /// <summary>The regions of the event that this world has (history may have branched).</summary>
        public static List<RegionState> EventRegions(SimWorld world, RailEvent e)
        {
            var regions = new List<RegionState>();
            foreach (var id in e.RegionIds)
            {
                var r = world.Region(id);
                if (r != null)
                {
                    regions.Add(r);
                }
            }

            return regions;
        }

        private static List<string> Targets(SimWorld world, RailEvent e, Pressure effect)
        {
            var ids = new List<string>();
            if (effect.RegionId != null)
            {
                if (world.Region(effect.RegionId) != null)
                {
                    ids.Add(effect.RegionId);
                }
            }
            else if (effect.CivId != null)
            {
                foreach (var region in world.Regions.Values)
                {
                    if (region.OwnerCivId == effect.CivId)
                    {
                        ids.Add(region.Id);
                    }
                }
            }
            else if (e.RegionIds.Count > 0)
            {
                foreach (var r in EventRegions(world, e))
                {
                    ids.Add(r.Id);
                }
            }
            else
            {
                ids.AddRange(world.Regions.Keys);
            }

            return ids;
        }
    }
}
