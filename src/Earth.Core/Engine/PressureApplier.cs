using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Interventions;
using Earth.Contracts.World;
using Earth.Core.World;

namespace Earth.Core.Engine
{
    /// <summary>
    /// Applies (already clamped) pressures to the world. A pressure targets one region, all regions of one
    /// civilization, or every region. All pressures are checked before any is applied, so a bad one
    /// leaves the world untouched.
    /// </summary>
    public static class PressureApplier
    {
        private const string Path = "PressureApplier";

        public static void Apply(SimWorld world, IEnumerable<Pressure> pressures, LayerConfig cfg)
        {
            var list = new List<Pressure>(pressures);
            var targets = new List<List<RegionState>>();
            foreach (var p in list)
            {
                if (double.IsNaN(p.Delta) || double.IsInfinity(p.Delta))
                {
                    throw new ContractException(Path, "pressure on " + p.Variable + " has a non-finite delta " + p.Delta);
                }

                targets.Add(Resolve(world, p));
            }

            for (var i = 0; i < list.Count; i++)
            {
                foreach (var region in targets[i])
                {
                    ApplyTo(region, list[i], cfg);
                }
            }
        }

        private static List<RegionState> Resolve(SimWorld world, Pressure p)
        {
            var result = new List<RegionState>();
            if (p.RegionId != null)
            {
                var region = world.Region(p.RegionId);
                if (region == null)
                {
                    throw new ContractException(Path, "pressure targets unknown region '" + p.RegionId + "'");
                }

                result.Add(region);
            }
            else if (p.CivId != null)
            {
                if (world.Civ(p.CivId) == null)
                {
                    throw new ContractException(Path, "pressure targets unknown civilization '" + p.CivId + "'");
                }

                foreach (var region in world.Regions.Values)
                {
                    if (region.OwnerCivId == p.CivId)
                    {
                        result.Add(region);
                    }
                }
            }
            else
            {
                result.AddRange(world.Regions.Values);
            }

            return result;
        }

        private static void ApplyTo(RegionState region, Pressure p, LayerConfig cfg)
        {
            VariableEngine.ValidateRegion(region);
            VariableEngine.EnsureVariables(region);
            if (p.Variable == CoreVariable.Population)
            {
                var population = region.Population * (1.0 + p.Delta);
                region.Population = Math.Min(Math.Max(population, 1.0), cfg.PopulationCap);
                region.Variables[CoreVariable.Population] = VariableEngine.PopulationLevel(region.Population, cfg);
            }
            else
            {
                var value = region.Variables[p.Variable] * (1.0 + p.Delta);
                region.Variables[p.Variable] = value < 0 ? 0 : (value > 1 ? 1 : value);
            }
        }
    }
}
