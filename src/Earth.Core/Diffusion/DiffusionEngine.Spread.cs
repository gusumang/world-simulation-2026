using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Diplomacy;
using Earth.Core.Ideology;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Diffusion
{
    public static partial class DiffusionEngine
    {
        /// <summary>How open civ <paramref name="a"/> is to civ <paramref name="b"/>'s leanings: 1 for the same official ideology, 0 once they are <c>SpreadBlock</c> apart.</summary>
        public static double Block(DiffusionConfig cfg, CivState a, CivState b)
        {
            var distance = IdeologyEngine.OfficialDistance(a, b) ?? cfg.MissingIdeologyDistance;
            return Math.Max(0, 1 - distance / cfg.SpreadBlock);
        }

        /// <summary>One region's leaning move this year (6 axes) towards its foreign neighbours' civs; null when nothing can reach it.</summary>
        public static double[]? SpreadDelta(SimWorld w, SimOptions o, WorldAdjacency? adjacency, RegionState r)
        {
            var civ = r.OwnerCivId == null ? null : w.Civ(r.OwnerCivId);
            if (adjacency == null || !TraitEngine.Has(civ) || r.Leanings.Length != IdeologyAxes.Names.Length)
            {
                return null;
            }

            var cfg = o.DiffusionRules;
            var neighbours = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var id in adjacency.NeighborsOf(r.Id))
            {
                var other = w.Region(id)?.OwnerCivId;
                if (other != null && other != civ!.Id && TraitEngine.Has(w.Civ(other)))
                {
                    neighbours.Add(other);
                }
            }

            if (neighbours.Count == 0)
            {
                return null;
            }

            var receiving = civ!.Society.PressFreedom * (0.5 + 0.5 * civ.Society.Literacy);
            var factor = cfg.SpreadRate * cfg.SpreadEra[(int)civ.Stage] * receiving;
            var trade = Policies.PolicyEngine.Excess(WarEngine.Var(r, CoreVariable.Trade));
            var sums = new double[IdeologyAxes.Names.Length];
            foreach (var id in neighbours)
            {
                var other = w.Civ(id)!;
                var weight = Block(cfg, civ, other) * (w.TradeRoutes.ContainsKey(PairKey.Of(civ.Id, id)) ? 1 + trade : 1);
                var values = IdeologyAxes.Of(other);
                for (var i = 0; i < sums.Length; i++)
                {
                    sums[i] += weight * (values[i] - r.Leanings[i]);
                }
            }

            return sums.Select(s => factor * s / neighbours.Count).ToArray();
        }

        /// <summary>Moves every region's leanings by its yearly delta; all deltas come from the year-start leanings.</summary>
        public static void Spread(SimWorld w, SimOptions o)
        {
            var adjacency = o.EffectiveAdjacency(w);
            var deltas = new List<(RegionState Region, double[] Delta)>();
            foreach (var r in w.Regions.Values.OrderBy(x => x.Id, StringComparer.Ordinal))
            {
                var d = SpreadDelta(w, o, adjacency, r);
                if (d != null)
                {
                    deltas.Add((r, d));
                }
            }

            foreach (var (r, d) in deltas)
            {
                for (var i = 0; i < d.Length; i++)
                {
                    r.Leanings[i] += d[i];
                }
            }
        }
    }
}
