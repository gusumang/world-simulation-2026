using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Rail;
using Earth.Contracts.World;
using Earth.Core.Diplomacy;
using Earth.Core.Rail;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Endings
{
    public static partial class EndingEngine
    {
        /// <summary>The lower of a civ's legitimacy and the mean stability of its cells (a civ without cells has only legitimacy).</summary>
        public static double Health(SimWorld world, CivState civ, IReadOnlyList<string> own)
        {
            var legitimacy = civ.PoliticalSystem.Legitimacy;
            if (own.Count == 0)
            {
                return legitimacy;
            }

            return Math.Min(legitimacy, Mean(world, own, CoreVariable.Stability));
        }

        /// <summary>
        /// Past E + GraceYears a rail civ, or an emergent civ past its lifespan, is overdue and ends by chance, the more likely
        /// the weaker it is. After OverdueMaxYears it is left alone for good (Averted). Rail civs are left alone when history
        /// fidelity is 0.
        /// </summary>
        public static void Enforce(SimWorld world, SimOptions options, RailData rail, double years)
        {
            var cfg = options.EndingRules;
            foreach (var (civId, end, entry, fidelity) in Targets(world, options, rail))
            {
                var civ = world.Civ(civId);
                if (civ == null || fidelity <= 0 || world.Year < end + cfg.GraceYears)
                {
                    continue;
                }

                world.Endings.TryGetValue(civId, out var ending);
                if (ending != null && ending.Phase != EndingPhase.Pressure && ending.Phase != EndingPhase.Overdue)
                {
                    continue;
                }

                if (ending == null)
                {
                    ending = new CivEnding { CivId = civId, Phase = EndingPhase.Pressure, StartYear = world.Year };
                    world.Endings[civId] = ending;
                }

                if (world.Year >= end + cfg.OverdueMaxYears)
                {
                    ending.Phase = EndingPhase.Averted;
                    continue;
                }

                ending.Phase = EndingPhase.Overdue;
                var chance = 1 - Math.Exp(-cfg.EnforceRatePerYear * fidelity * (1 - Health(world, civ, Own(world, civId))) * years);
                if (world.Rng.Get("ending:enforce:" + civId).NextDouble() < chance)
                {
                    var causes = ending.CausalId.Length > 0 ? new[] { ending.CausalId } : new string[0];
                    End(world, options, rail, civId, entry?.Mode ?? EndMode.Absorbed, true, causes);
                }
            }
        }

        /// <summary>
        /// Ends every civ that owns no cell. The mode is Conquest when a conquest took land from it, else Fragmentation.
        /// </summary>
        public static void Cleanup(SimWorld world, SimOptions options, RailData rail)
        {
            foreach (var civId in world.Civs.Keys.ToList())
            {
                if (Own(world, civId).Count > 0)
                {
                    continue;
                }

                // The rail may still hand land back to a rail civ before its end year.
                // A rail civ with an open entry has no end year yet: it is continuing.
                if (RailOwnership.InRailTime(rail, civId, world.Year))
                {
                    continue;
                }

                var conquest = LastConquestAgainst(world, civId);
                End(world, options, rail, civId, conquest != null ? EndMode.Conquest : EndMode.Fragmentation, false, conquest != null ? new[] { conquest } : new string[0]);
            }
        }

        // The war.conquest event behind the latest Conquered record against the civ, or null.
        private static string? LastConquestAgainst(SimWorld world, string civId)
        {
            RelationRecord? latest = null;
            foreach (var relation in world.Relations.Values)
            {
                foreach (var record in relation.Records)
                {
                    if (record.Kind == RelationEventKind.Conquered && record.ReceiverId == civId && (latest == null || record.Year >= latest.Year))
                    {
                        latest = record;
                    }
                }
            }

            return latest?.CausalId;
        }
    }
}
