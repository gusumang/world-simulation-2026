using System;
using Earth.Contracts;
using Earth.Contracts.World;

namespace Earth.Core.Engine
{
    /// <summary>
    /// The layered influence model of a region. Every variable is a level in [0,1] (neutral 0.5) except the
    /// absolute population, whose level is its log scale. Each substep updates all variables from the same
    /// starting values, so the result does not depend on the order variables are processed.
    /// </summary>
    public static class VariableEngine
    {
        private const string Path = "VariableEngine";

        private static readonly CoreVariable[] Variables = (CoreVariable[])Enum.GetValues(typeof(CoreVariable));

        /// <summary>One call may run at most this many substeps; bigger jumps must be split by the caller.</summary>
        public const int MaxSubsteps = 1000000;

        /// <summary>A region with a NaN or infinite value must be reported, not silently spread NaN to every variable.</summary>
        public static void ValidateRegion(RegionState region)
        {
            if (double.IsNaN(region.Population) || double.IsInfinity(region.Population))
            {
                throw new ContractException(Path, "region '" + region.Id + "': Population is not a finite number (" + region.Population + ")");
            }

            foreach (var pair in region.Variables)
            {
                if (double.IsNaN(pair.Value) || double.IsInfinity(pair.Value))
                {
                    throw new ContractException(Path, "region '" + region.Id + "': " + pair.Key + " is not a finite number (" + pair.Value + ")");
                }
            }
        }

        public static double PopulationLevel(double population, LayerConfig cfg)
        {
            var level = Math.Log10(Math.Max(population, 1.0)) / cfg.PopulationLogScale;
            return Clamp01(level);
        }

        public static void EnsureVariables(RegionState region)
        {
            foreach (var v in Variables)
            {
                if (!region.Variables.ContainsKey(v))
                {
                    region.Variables[v] = 0.5;
                }
            }
        }

        /// <summary>
        /// <paramref name="foodPerYear"/> and <paramref name="growthPerYear"/> are extra yearly pushes on Food and on the
        /// population growth rate (climate, plan 4f-3a); <paramref name="pushPerYear"/> (indexed by (int)CoreVariable) pushes
        /// every variable (civ traits, plan 4f-3b). 0/null leave the engine as it was.
        /// </summary>
        public static void Step(RegionState region, double years, LayerConfig cfg, double foodPerYear = 0, double growthPerYear = 0, double[]? pushPerYear = null, double techCeiling = 1, double techNeutral = 0.5)
        {
            if (double.IsNaN(years) || double.IsInfinity(years))
            {
                throw new ContractException(Path, "years must be finite, got " + years);
            }

            if (double.IsNaN(cfg.MaxStepYears) || double.IsInfinity(cfg.MaxStepYears) || cfg.MaxStepYears <= 0)
            {
                throw new ContractException(Path, "LayerConfig.MaxStepYears must be a finite number > 0, got " + cfg.MaxStepYears);
            }

            ValidateRegion(region);
            EnsureVariables(region);
            if (years <= 0)
            {
                return;
            }

            var wanted = Math.Ceiling(years / cfg.MaxStepYears);
            if (wanted > MaxSubsteps)
            {
                throw new ContractException(Path, "region '" + region.Id + "': " + years + " years would need " + wanted
                    + " substeps (limit " + MaxSubsteps + "); advance in smaller steps");
            }

            var substeps = (int)wanted;
            var h = years / substeps;
            for (var i = 0; i < substeps; i++)
            {
                SubStep(region, h, cfg, foodPerYear, growthPerYear, pushPerYear, techCeiling, techNeutral);
            }
        }

        private static void SubStep(RegionState region, double h, LayerConfig cfg, double foodPerYear, double growthPerYear, double[]? pushPerYear, double techCeiling, double techNeutral)
        {
            var v = region.Variables;
            v[CoreVariable.Population] = PopulationLevel(region.Population, cfg);

            var old = new double[Variables.Length];
            foreach (var variable in Variables)
            {
                old[(int)variable] = v[variable];
            }

            foreach (var target in Variables)
            {
                if (target == CoreVariable.Population)
                {
                    continue;
                }

                // Technology does not revert to 0.5 (that sat above the Medieval and Early Modern thresholds, docs/core.md §4).
                var cur = old[(int)target];
                var delta = target == CoreVariable.Technology ? 0 : cfg.MeanReversionPerYear * (0.5 - cur);
                if (target == CoreVariable.Food)
                {
                    delta += foodPerYear;
                }

                if (pushPerYear != null)
                {
                    delta += pushPerYear[(int)target];
                }

                foreach (var edge in cfg.Influences)
                {
                    if (edge.Target == target)
                    {
                        delta += edge.PerYear * Level(old[(int)edge.Source], edge.Source == CoreVariable.Technology ? techNeutral : 0.5);
                    }
                }

                var next = cur + h * delta;
                if (target == CoreVariable.Technology)
                {
                    next = Math.Min(cur + h * delta * cfg.TechnologySpeed(cur), Math.Max(cur, techCeiling));
                }

                v[target] = Clamp01(next);
            }

            var growth = cfg.PopulationGrowthFood * (old[(int)CoreVariable.Food] - 0.5)
                       + cfg.PopulationGrowthStability * (old[(int)CoreVariable.Stability] - 0.5)
                       + growthPerYear;
            var population = region.Population * Math.Exp(h * growth);
            region.Population = Math.Min(Math.Max(population, 1.0), cfg.PopulationCap);
            v[CoreVariable.Population] = PopulationLevel(region.Population, cfg);
        }

        /// <summary>
        /// A source's push: value − 0.5, except that technology between its era level (<paramref name="neutral"/>, below
        /// 0.5) and 0.5 is neutral, so ordinary prehistoric technology does not starve the world; below the era level it pushes down.
        /// </summary>
        private static double Level(double value, double neutral)
        {
            return value < neutral ? value - neutral : (value < 0.5 ? 0 : value - 0.5);
        }

        private static double Clamp01(double x)
        {
            return x < 0 ? 0 : (x > 1 ? 1 : x);
        }
    }
}
