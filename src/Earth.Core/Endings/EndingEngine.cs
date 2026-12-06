using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Interventions;
using Earth.Contracts.Rail;
using Earth.Core.Civilization;
using Earth.Core.Rail;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Endings
{
    /// <summary>Polity endings: how a civ ends, who gets its land, and the rules that end civs on their own.</summary>
    public static partial class EndingEngine
    {
        /// <summary>The ending rules act only when Endings, EmergentCivs and Traits are all on.</summary>
        public static bool On(SimOptions options)
        {
            return options.Endings && options.EmergentCivs && options.Traits;
        }

        /// <summary>One world tick of the ending rules: lifespans, pressure, secession, enforcement, cleanup. Does nothing unless Endings, EmergentCivs and Traits are all on.</summary>
        public static void Tick(SimWorld world, SimOptions options, RailData rail, double years)
        {
            if (!On(options))
            {
                return;
            }

            Lifespans(world, options);
            Pressure(world, options, rail, years);
            Secede(world, options, rail, years);
            Enforce(world, options, rail, years);
            Cleanup(world, options, rail);
        }

        /// <summary>
        /// From EmergentLifespanFromYear on, gives every living emergent civ without one an end year: now plus a lifespan drawn
        /// between the config's min and max.
        /// </summary>
        public static void Lifespans(SimWorld world, SimOptions options)
        {
            var cfg = options.EndingRules;
            if (!cfg.EmergentLifespans || world.Year < cfg.EmergentLifespanFromYear)
            {
                return;
            }

            foreach (var civId in world.Civs.Keys)
            {
                if (FoundingEngine.IsEmergent(civId) && !world.EmergentEnds.ContainsKey(civId))
                {
                    var r = world.Rng.Get("ending:lifespan:" + civId).NextDouble();
                    world.EmergentEnds[civId] = world.Year + cfg.EmergentLifespanMinYears + r * (cfg.EmergentLifespanMaxYears - cfg.EmergentLifespanMinYears);
                }
            }
        }

        // Civs the ending rules pull toward an end: rail civs with a final end year (scaled by history fidelity and by how far
        // interventions freed them), then emergent civs with a lifespan (full strength, the config's causes, Fragmentation).
        private static IEnumerable<(string Id, double End, CivEndingEntry? Entry, double Fidelity)> Targets(SimWorld world, SimOptions options, RailData rail)
        {
            foreach (var civId in RailOwnership.EndingCivIds(rail))
            {
                yield return (civId, RailOwnership.FinalEndYear(rail, civId)!.Value, RailOwnership.EndingOf(rail, civId), RailPull(world, options.HistoryFidelity, civId));
            }

            foreach (var kv in world.EmergentEnds.ToList())
            {
                var entry = new CivEndingEntry { CivId = kv.Key, Mode = EndMode.Fragmentation, Causes = options.EndingRules.EmergentCauses, Basis = EndBasis.Assumed };
                yield return (kv.Key, kv.Value, entry, 1);
            }
        }

        /// <summary>How far interventions freed a civ from the rail's pull toward its end (0 = not at all, 1 = fully).</summary>
        public static double Freedom(SimWorld world, string civId)
        {
            return world.RailFreedom.TryGetValue(civId, out var f) ? f : 0;
        }

        /// <summary>How hard the rail pulls on a civ: history fidelity × (1 − freedom).</summary>
        public static double RailPull(SimWorld world, double historyFidelity, string civId)
        {
            return historyFidelity * (1 - Freedom(world, civId));
        }

        /// <summary>How readily a living civ that outlived its rail end gives a held site to its successor: (1 − health) × (1 − freedom).</summary>
        public static double Yield(SimWorld world, string civId)
        {
            return (1 - Health(world, world.Civ(civId)!, Own(world, civId))) * (1 - Freedom(world, civId));
        }

        /// <summary>
        /// Frees every living civ an intervention touches (the civ targets, the owners of the region targets, the person
        /// target's civ) by FreedomPerStrength times its strength, up to 1. Does nothing unless the ending rules are on.
        /// </summary>
        public static void Free(SimWorld world, SimOptions options, Intervention i)
        {
            if (!On(options))
            {
                return;
            }

            var touched = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var id in new[] { i.TargetId }.Concat(i.ExtraTargetIds))
            {
                var civId = id == null ? null
                    : i.Target == TargetKind.Civ ? id
                    : i.Target == TargetKind.Region ? world.Region(id)?.OwnerCivId
                    : i.Target == TargetKind.Person ? world.Person(id)?.CivId
                    : null;
                if (civId != null && world.Civ(civId) != null)
                {
                    touched.Add(civId);
                }
            }

            foreach (var civId in touched)
            {
                world.RailFreedom[civId] = Math.Min(1, Freedom(world, civId) + options.EndingRules.FreedomPerStrength * i.Strength);
            }
        }

        /// <summary>The ids of the regions a civ owns, in ordinal order.</summary>
        public static List<string> Own(SimWorld world, string civId)
        {
            var ids = new List<string>();
            foreach (var region in world.Regions.Values)
            {
                if (region.OwnerCivId == civId)
                {
                    ids.Add(region.Id);
                }
            }

            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>The first <c>split:&lt;parent&gt;:&lt;n&gt;</c> id (n from 1) that no living or ended civ uses.</summary>
        public static string NewSplitId(SimWorld world, string parentId)
        {
            return NewSplitId(world, parentId, new List<string>());
        }

        // Also skips ids already chosen for fragments that do not exist yet.
        private static string NewSplitId(SimWorld world, string parentId, List<string> taken)
        {
            // A fragment of a fragment is numbered under the original civ, so names do not chain ("X(분열 5)", not "X(분열 1·1·1)").
            while (parentId.StartsWith("split:", StringComparison.Ordinal) && parentId.LastIndexOf(':') > 5)
            {
                parentId = parentId.Substring(6, parentId.LastIndexOf(':') - 6);
            }

            for (var n = 1; ; n++)
            {
                var id = "split:" + parentId + ":" + n;
                if (!world.Civs.ContainsKey(id) && !world.EndedCivs.ContainsKey(id) && !taken.Contains(id))
                {
                    return id;
                }
            }
        }
    }
}
