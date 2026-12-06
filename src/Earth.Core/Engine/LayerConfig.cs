using System;
using System.Collections.Generic;
using Earth.Contracts.World;

namespace Earth.Core.Engine
{
    /// <summary>One edge of the influence layer: Source's distance from neutral pushes Target by PerYear.</summary>
    public sealed class Influence
    {
        public CoreVariable Target { get; set; }

        public CoreVariable Source { get; set; }

        public double PerYear { get; set; }
    }

    /// <summary>Designed starting values for the variable engine (Claude's design values; tunable).</summary>
    public sealed class LayerConfig
    {
        public List<Influence> Influences { get; set; } = new List<Influence>();

        /// <summary>Pull of every variable but Technology toward 0.5 (see VariableEngine.SubStep).</summary>
        public double MeanReversionPerYear { get; set; } = 0.01;

        /// <summary>
        /// Multiplier on the engine's yearly Technology change: min(Max, Floor + AtZero × e^(Growth × tech)). The floor keeps
        /// prehistory slow and steady (~40,000 years below Medieval); the exponential takes over around Medieval so
        /// invention speeds up (centuries from Early Modern on). Max ≤ 0 turns the curve off (multiplier 1).
        /// </summary>
        public double TechnologySpeedFloor { get; set; } = 0.03;

        public double TechnologySpeedAtZero { get; set; } = 6.3e-6;

        public double TechnologySpeedGrowth { get; set; } = 25;

        public double TechnologySpeedMax { get; set; } = 0.3;

        /// <summary>
        /// Year gate on technology (the frontier): the engine cannot raise Technology above the level interpolated from
        /// these (year, level) points; before the first point the first level, after the last no limit. Interventions and
        /// trade diffusion are not capped, and a region already above it is not pulled down. Empty = off. Default points:
        /// the world-best technology scale of data/history/civ-era-state-notes.md (draft, unverified) plus 2026 = 0.90
        /// (macro-criteria maxTechnology).
        /// </summary>
        public double[] TechnologyFrontierYears { get; set; } = { -3000, -1000, 0, 500, 1000, 1500, 1800, 1900, 1950, 2000, 2026 };

        public double[] TechnologyFrontierLevels { get; set; } = { 0.08, 0.15, 0.25, 0.27, 0.37, 0.50, 0.62, 0.76, 0.84, 0.88, 0.90 };

        /// <summary>The ceiling: <see cref="TechnologyFrontier"/>, but 1 (no limit) with no gate or past its last year.</summary>
        public double TechnologyCeiling(double year)
        {
            var ys = TechnologyFrontierYears;
            return ys.Length == 0 || year >= ys[ys.Length - 1] ? 1 : TechnologyFrontier(year);
        }

        /// <summary>Technology the food edge counts as neutral: the frontier, at most 0.5; 0.5 with no gate (docs/core.md §4).</summary>
        public double TechnologyNeutral(double year)
        {
            var frontier = TechnologyFrontier(year);
            return double.IsNaN(frontier) ? 0.5 : Math.Min(0.5, frontier);
        }

        /// <summary>The frontier level at <paramref name="year"/> (held at the end points); NaN with no gate.</summary>
        public double TechnologyFrontier(double year)
        {
            var ys = TechnologyFrontierYears;
            if (ys.Length == 0)
            {
                return double.NaN;
            }

            if (year <= ys[0] || year >= ys[ys.Length - 1])
            {
                return TechnologyFrontierLevels[year <= ys[0] ? 0 : ys.Length - 1];
            }

            var i = 1;
            while (year > ys[i])
            {
                i++;
            }

            var t = (year - ys[i - 1]) / (ys[i] - ys[i - 1]);
            return TechnologyFrontierLevels[i - 1] + t * (TechnologyFrontierLevels[i] - TechnologyFrontierLevels[i - 1]);
        }

        public double TechnologySpeed(double tech)
        {
            return TechnologySpeedMax <= 0 ? 1 : Math.Min(TechnologySpeedMax, TechnologySpeedFloor + TechnologySpeedAtZero * Math.Exp(TechnologySpeedGrowth * tech));
        }

        /// <summary>Long steps are split into substeps of at most this many years (keeps the explicit update stable).</summary>
        public double MaxStepYears { get; set; } = 5;

        public double PopulationGrowthFood { get; set; } = 0.02;

        public double PopulationGrowthStability { get; set; } = 0.01;

        /// <summary>log10 of the population that maps to level 1.0 (7 = ten million).</summary>
        public double PopulationLogScale { get; set; } = 7;

        /// <summary>Hard ceiling for a region's population; prevents numeric overflow over very long steps.</summary>
        public double PopulationCap { get; set; } = 1e10;

        public static LayerConfig Default()
        {
            var cfg = new LayerConfig();
            cfg.Influences.Add(Edge(CoreVariable.Food, CoreVariable.Technology, 0.02));
            cfg.Influences.Add(Edge(CoreVariable.Food, CoreVariable.Population, -0.03));
            cfg.Influences.Add(Edge(CoreVariable.Technology, CoreVariable.Trade, 0.01));
            cfg.Influences.Add(Edge(CoreVariable.Trade, CoreVariable.Stability, 0.02));
            cfg.Influences.Add(Edge(CoreVariable.Stability, CoreVariable.Faith, 0.01));
            cfg.Influences.Add(Edge(CoreVariable.Stability, CoreVariable.Military, -0.01));
            cfg.Influences.Add(Edge(CoreVariable.Military, CoreVariable.Food, 0.01));
            cfg.Influences.Add(Edge(CoreVariable.Faith, CoreVariable.Stability, 0.005));
            return cfg;
        }

        /// <summary>A deep copy (a shadow world must not share the list its Simulation may add economy edges to).</summary>
        public LayerConfig Copy()
        {
            var c = (LayerConfig)MemberwiseClone();
            c.Influences = Influences.ConvertAll(i => new Influence { Target = i.Target, Source = i.Source, PerYear = i.PerYear });
            c.TechnologyFrontierYears = (double[])TechnologyFrontierYears.Clone();
            c.TechnologyFrontierLevels = (double[])TechnologyFrontierLevels.Clone();
            return c;
        }

        /// <summary>
        /// Adds the economy chain: less food makes food dearer, dear food and low stability breed unrest, unrest erodes
        /// stability; price and unrest also damp themselves. Edges already present are not added twice.
        /// </summary>
        public LayerConfig AddEconomyEdges()
        {
            AddOnce(Edge(CoreVariable.FoodPrice, CoreVariable.Food, -0.15));
            AddOnce(Edge(CoreVariable.FoodPrice, CoreVariable.FoodPrice, -0.15));
            AddOnce(Edge(CoreVariable.Unrest, CoreVariable.FoodPrice, 0.10));
            AddOnce(Edge(CoreVariable.Unrest, CoreVariable.Stability, -0.05));
            AddOnce(Edge(CoreVariable.Unrest, CoreVariable.Unrest, -0.10));
            AddOnce(Edge(CoreVariable.Stability, CoreVariable.Unrest, -0.05));
            return this;
        }

        private void AddOnce(Influence edge)
        {
            if (!Influences.Exists(i => i.Target == edge.Target && i.Source == edge.Source))
            {
                Influences.Add(edge);
            }
        }

        private static Influence Edge(CoreVariable target, CoreVariable source, double perYear)
        {
            return new Influence { Target = target, Source = source, PerYear = perYear };
        }
    }
}
