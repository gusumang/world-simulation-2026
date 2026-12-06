using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.Rail;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Diplomacy;
using Earth.Core.Rail;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Endings
{
    public static partial class EndingEngine
    {
        /// <summary>
        /// Pushes the cause variables of every rail civ, and every emergent civ near the end of its lifespan, that is inside
        /// its pressure window (design 5-4). The push grows from 0 at E - window to full at E and keeps growing after it. Past E
        /// the civ also weakens whatever its causes: legitimacy and the stability and military of its cells fall (user
        /// decision 2026-11-24, docs/endings.md). Rail civs are left alone when history fidelity is 0.
        /// </summary>
        public static void Pressure(SimWorld world, SimOptions options, RailData rail, double years)
        {
            var cfg = options.EndingRules;
            foreach (var (civId, end, entry, fidelity) in Targets(world, options, rail))
            {
                var civ = world.Civ(civId);
                if (civ == null || fidelity <= 0 || world.Year < end - cfg.WindowYears)
                {
                    continue;
                }

                // A civ that averted its end (a regime change) still weakens past its time, but its causes are no longer pushed.
                world.Endings.TryGetValue(civId, out var ending);
                var averted = ending?.Phase == EndingPhase.Averted;
                if (ending?.Phase == EndingPhase.Ended || (averted && world.Year <= end))
                {
                    continue;
                }

                var own = Own(world, civId);
                if (ending == null)
                {
                    ending = new CivEnding { CivId = civId, Phase = EndingPhase.Pressure, StartYear = world.Year };
                    world.Endings[civId] = ending;
                    ending.CausalId = Decline(world, civ, entry, own);
                }

                var strength = fidelity * Math.Max(0, (world.Year - (end - cfg.WindowYears)) / cfg.WindowYears);
                if (world.Year > end)
                {
                    var d = cfg.OverdueDeclinePerYear * strength * years;
                    civ.PoliticalSystem.Legitimacy = Leaders.LeaderEngine.Clamp01(civ.PoliticalSystem.Legitimacy - d);
                    Shift(world, own, CoreVariable.Stability, -d);
                    Shift(world, own, CoreVariable.Military, -d);
                }

                if (entry == null || averted)
                {
                    continue;
                }

                for (var i = 0; i < entry.Causes.Count; i++)
                {
                    var s = strength * (i == 0 ? cfg.PrimaryWeight : cfg.SecondaryWeight);
                    Push(world, options, civ, own, entry.Causes[i], s, years, ending.CausalId);
                }
            }
        }

        private static string Decline(SimWorld world, CivState civ, CivEndingEntry? entry, List<string> own)
        {
            var ev = TraitEngine.CivEvent(world, "civ.decline", civ, own);
            if (entry != null)
            {
                foreach (var cause in entry.Causes)
                {
                    ev.TopInputs.Add(new CausalInput { Name = "cause:" + cause, Contribution = 1 });
                }

                ev.TopInputs.Add(new CausalInput { Name = "basis:" + entry.Basis, Contribution = 1 });
            }

            world.Causality.AppendNew("civ", ev);
            return ev.Id;
        }

        private static void Push(SimWorld world, SimOptions options, CivState civ, List<string> own, EndCause cause, double s, double years, string declineId)
        {
            var cfg = options.EndingRules;
            switch (cause)
            {
                case EndCause.Military:
                    civ.Military.Professionalism = Leaders.LeaderEngine.Clamp01(civ.Military.Professionalism - cfg.ProfessionalismPerYear * s * years);
                    Grudges(world, options, civ, own, Math.Min(1, cfg.MilitaryGrudgePerYear * s * years), declineId);
                    break;
                case EndCause.Succession:
                    civ.PoliticalSystem.Legitimacy = Leaders.LeaderEngine.Clamp01(civ.PoliticalSystem.Legitimacy - cfg.LegitimacyPerYear * s * years);
                    break;
                case EndCause.Revolt:
                    Shift(world, own, CoreVariable.Unrest, cfg.UnrestPerYear * s * years);
                    civ.PoliticalSystem.Legitimacy = Leaders.LeaderEngine.Clamp01(civ.PoliticalSystem.Legitimacy - cfg.UnrestPerYear * s * years);
                    break;
                case EndCause.Overextension:
                    civ.PoliticalSystem.Centralization = Leaders.LeaderEngine.Clamp01(civ.PoliticalSystem.Centralization - cfg.CentralizationPerYear * s * years);
                    break;
                case EndCause.Economy:
                    Shift(world, own, CoreVariable.Trade, -cfg.TradePerYear * s * years);
                    civ.Memory.Prosperity = Leaders.LeaderEngine.Clamp01(civ.Memory.Prosperity - cfg.ProsperityPerYear * s * years);
                    break;
                case EndCause.Climate:
                    Shift(world, own, CoreVariable.Food, -cfg.FoodPerYear * s * years);
                    break;
                case EndCause.Migration:
                    Shift(world, own.Where(id => Neighbours(world, options, new[] { id }).Count > 0), CoreVariable.Stability, -cfg.StabilityPerYear * s * years);
                    break;
            }
        }

        private static void Grudges(SimWorld world, SimOptions options, CivState civ, List<string> own, double magnitude, string declineId)
        {
            if (magnitude <= 0)
            {
                return;
            }

            foreach (var other in Neighbours(world, options, own))
            {
                // One grudge record a year per neighbour: finer ticks add to it instead of leaving one record a tick.
                var last = LastGrudge(world, civ.Id, other, declineId);
                if (last != null)
                {
                    last.Magnitude = Math.Min(1, last.Magnitude + magnitude);
                }
                else
                {
                    DiplomacyEngine.Record(world, civ.Id, other, RelationEventKind.Insult, magnitude, new[] { declineId });
                }
            }
        }

        /// <summary>This decline's grudge record from <paramref name="civId"/> to <paramref name="other"/> made less than a year ago.</summary>
        private static RelationRecord? LastGrudge(SimWorld world, string civId, string other, string declineId)
        {
            if (!world.Relations.TryGetValue(PairKey.Of(civId, other), out var pair))
            {
                return null;
            }

            for (var i = pair.Records.Count - 1; i >= 0 && world.Year - pair.Records[i].Year < 1 - 1e-9; i--)
            {
                var r = pair.Records[i];
                if (r.Kind == RelationEventKind.Insult && r.ActorId == civId && r.ReceiverId == other
                    && world.Causality.Get(r.CausalId)?.CauseIds.Contains(declineId) == true)
                {
                    return r;
                }
            }

            return null;
        }

        /// <summary>Living civs other than the owner that own a cell touching one of the given cells, in ordinal order.</summary>
        private static List<string> Neighbours(SimWorld world, SimOptions options, IEnumerable<string> cells)
        {
            var found = new SortedSet<string>(StringComparer.Ordinal);
            if (options.Adjacency == null)
            {
                return found.ToList();
            }

            foreach (var id in cells)
            {
                var owner = world.Regions[id].OwnerCivId;
                foreach (var n in options.Adjacency.NeighborsOf(id))
                {
                    var other = world.Regions.TryGetValue(n, out var region) ? region.OwnerCivId : null;
                    if (other != null && other != owner && world.Civ(other) != null)
                    {
                        found.Add(other);
                    }
                }
            }

            return found.ToList();
        }

        private static void Shift(SimWorld world, IEnumerable<string> cells, CoreVariable variable, double delta)
        {
            foreach (var id in cells)
            {
                var vars = world.Regions[id].Variables;
                var current = vars.TryGetValue(variable, out var v) ? v : (variable == CoreVariable.Unrest ? 0 : 0.5);
                vars[variable] = Leaders.LeaderEngine.Clamp01(current + delta);
            }
        }
    }
}
