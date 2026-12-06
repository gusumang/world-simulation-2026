using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.Rail;
using Earth.Contracts.World;
using Earth.Core.Causality;
using Earth.Core.Civilization;
using Earth.Core.Diplomacy;
using Earth.Core.Rail;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Endings
{
    public static partial class EndingEngine
    {
        /// <summary>
        /// How close a civ is to breaking apart (design 5-5): the mean of lost legitimacy, lost cell stability, cell unrest
        /// and overextension. Overextension is the cell count against the stage's base size, stretched by centralization.
        /// </summary>
        public static double Crisis(SimWorld world, SimOptions options, CivState civ, IReadOnlyList<string> own)
        {
            if (own.Count == 0)
            {
                return 0;
            }

            var stability = Mean(world, own, CoreVariable.Stability);
            var unrest = Mean(world, own, CoreVariable.Unrest);
            var bases = options.EndingRules.BaseRegionsByStage;
            var baseRegions = bases[Math.Min((int)civ.Stage, bases.Length - 1)];
            var over = Leaders.LeaderEngine.Clamp01(own.Count / (baseRegions * (0.5 + civ.PoliticalSystem.Centralization)) - 1);
            return Leaders.LeaderEngine.Clamp01(((1 - civ.PoliticalSystem.Legitimacy) + (1 - stability) + unrest + over) / 4);
        }

        /// <summary>
        /// A civ in crisis may lose a cluster of discontented cells to a new civ (design 5-5). The capital and one-cell civs
        /// never split. The cells stay with the new civ as long as the rail names the parent (OverrideKind.Secession).
        /// </summary>
        public static void Secede(SimWorld world, SimOptions options, RailData rail, double years)
        {
            var cfg = options.EndingRules;
            foreach (var civId in world.Civs.Keys.ToList())
            {
                var civ = world.Civ(civId);
                var own = Own(world, civId);
                if (civ == null || own.Count < 2)
                {
                    continue;
                }

                var crisis = Crisis(world, options, civ, own);
                if (crisis <= cfg.CrisisThreshold)
                {
                    continue;
                }

                var chance = 1 - Math.Exp(-cfg.SecedeRatePerYear * (crisis - cfg.CrisisThreshold) * years);
                if (world.Rng.Get("ending:secede:" + civId).NextDouble() < chance)
                {
                    Split(world, options, rail, civ, own, crisis);
                }
            }
        }

        private static void Split(SimWorld world, SimOptions options, RailData rail, CivState parent, List<string> own, double crisis)
        {
            var cfg = options.EndingRules;
            var capital = own.Aggregate((best, id) => world.Regions[id].Population > world.Regions[best].Population ? id : best);
            var start = own.Where(id => id != capital)
                .OrderByDescending(id => WarEngine.Var(world.Regions[id], CoreVariable.Unrest))
                .ThenBy(id => id, StringComparer.Ordinal)
                .First();
            var mean = Mean(world, own, CoreVariable.Unrest);

            var cells = new List<string> { start };
            var seen = new HashSet<string> { start };
            for (var i = 0; i < cells.Count && options.Adjacency != null; i++)
            {
                foreach (var n in options.Adjacency.NeighborsOf(cells[i]).OrderBy(id => id, StringComparer.Ordinal))
                {
                    if (n != capital && !seen.Contains(n) && world.Regions.TryGetValue(n, out var region)
                        && region.OwnerCivId == parent.Id && WarEngine.Var(region, CoreVariable.Unrest) >= mean)
                    {
                        seen.Add(n);
                        cells.Add(n);
                    }
                }
            }

            cells.Sort(StringComparer.Ordinal);
            var frag = Copy(parent, NewSplitId(world, parent.Id));
            frag.PoliticalSystem.Legitimacy = cfg.FragmentLegitimacy;
            world.Civs[frag.Id] = frag;
            foreach (var cell in cells)
            {
                // The rail owner the cell keeps: a conquered cell stays with the civ the rail names, not with the parent.
                var railOwner = world.OwnerOverrides.TryGetValue(cell, out var previous) ? previous.RailOwnerId : RailOwnership.OwnerAt(rail, cell, world.Year) ?? "";
                world.Regions[cell].OwnerCivId = frag.Id;
                world.OwnerOverrides[cell] = new OwnerOverride
                {
                    Kind = OverrideKind.Secession,
                    RegionId = cell,
                    CivId = frag.Id,
                    RailOwnerId = railOwner,
                    ConqueredYear = world.Year,
                };
            }

            parent.PoliticalSystem.Legitimacy = Leaders.LeaderEngine.Clamp01(parent.PoliticalSystem.Legitimacy - cfg.ParentLegitimacyLoss);
            var ev = TraitEngine.CivEvent(world, "civ.seceded", frag, cells);
            ev.TopInputs.Add(new CausalInput { Name = "crisis", Contribution = crisis });
            CivTags.Append(ev, parent.Id);
            world.Causality.AppendNew("civ", ev);
            DiplomacyEngine.Record(world, frag.Id, parent.Id, RelationEventKind.Betrayal, cfg.SecessionGrudge, new[] { ev.Id });
        }

        private static double Mean(SimWorld world, IReadOnlyList<string> cells, CoreVariable variable)
        {
            var sum = 0.0;
            foreach (var id in cells)
            {
                sum += WarEngine.Var(world.Regions[id], variable);
            }

            return sum / cells.Count;
        }
    }
}
