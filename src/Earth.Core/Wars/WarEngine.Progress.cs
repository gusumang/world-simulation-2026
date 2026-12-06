using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.Rail;
using Earth.Contracts.World;
using Earth.Core.Causality;
using Earth.Core.Diplomacy;
using Earth.Core.Engine;
using Earth.Core.Rail;
using Earth.Core.World;

namespace Earth.Core.Wars
{
    public static partial class WarEngine
    {
        /// <summary>Tags every other member of both sides after the two leads (attacker side first, ordinal within a side) so a joiner's chronicle sees the end.</summary>
        internal static void AppendMembers(CausalEvent ev, War war)
        {
            CivTags.Append(ev, war.AttackerSide.OrderBy(id => id, StringComparer.Ordinal).ToArray());
            CivTags.Append(ev, war.DefenderSide.OrderBy(id => id, StringComparer.Ordinal).ToArray());
        }

        /// <summary>One tick of every war: the front moves, fronts bleed, regions change hands, wars end.</summary>
        public static void Progress(SimWorld world, WarConfig cfg, DiplomacyConfig dip, RailData rail, WorldAdjacency? adjacency, double years, ClimateConfig? geography = null, Civilization.TraitConfig? traits = null, Sim.SimOptions? dynasties = null, bool policies = false)
        {
            if (years <= 0)
            {
                return;
            }

            foreach (var war in new List<War>(world.Wars.Values))
            {
                // Land only changes in Conquer, and strengths are read before Bleed, so one index serves this war up to there.
                var owners = new OwnerIndex(world);
                var sa = SideStrength(owners, war.AttackerSide);
                var sd = SideStrength(owners, war.DefenderSide);
                if (geography != null)
                {
                    sd *= ClimateEngine.DefenseFactor(world, owners.RegionsOf(war.DefenderId), geography);
                }

                var u = world.Rng.Get("warfront:" + war.Id).NextDouble();
                var drift = sa + sd > 0 ? cfg.DriftPerYear * years * (sa - sd) / (sa + sd) : 0;
                war.Momentum = Math.Clamp(war.Momentum + drift + (u * 2 - 1) * cfg.NoisePerYear * Math.Min(years, cfg.NoiseMaxYears), -1, 1);

                if (sa + sd > 0)
                {
                    Bleed(world, owners, cfg, adjacency, war.AttackerId, war.DefenderId, years * sd / (sa + sd));
                    Bleed(world, owners, cfg, adjacency, war.DefenderId, war.AttackerId, years * sa / (sa + sd));
                }

                if (Math.Abs(war.Momentum) >= cfg.ConquestThreshold)
                {
                    var attackerWins = war.Momentum > 0;
                    if (!Conquer(world, cfg, dip, rail, adjacency, war, attackerWins ? war.AttackerId : war.DefenderId, attackerWins ? war.DefenderId : war.AttackerId, traits))
                    {
                        war.Momentum = Math.Sign(war.Momentum) * cfg.ConquestThreshold;
                    }
                }

                CheckEnd(world, cfg, war, traits, dynasties, policies, years);
            }
        }

        private static double SideStrength(OwnerIndex owners, List<string> side)
        {
            double total = 0;
            foreach (var civ in side)
            {
                total += owners.Strength(civ);
            }

            return total;
        }

        /// <summary>Losses on the civilization's front regions (all its regions if there is no front): at most MaxLossPerTick.</summary>
        private static void Bleed(SimWorld world, OwnerIndex owners, WarConfig cfg, WorldAdjacency? adjacency, string civ, string enemy, double enemyYears)
        {
            var loss = Math.Min(cfg.MaxLossPerTick, cfg.CasualtyRatePerYear * enemyYears);
            if (loss <= 0)
            {
                return;
            }

            var regions = FrontRegions(world, owners, adjacency, civ, enemy);
            foreach (var id in regions)
            {
                var r = world.Regions[id];
                r.Population = Math.Max(1, r.Population * (1 - loss));
                r.Variables[CoreVariable.Military] = Math.Max(0, (r.Variables.TryGetValue(CoreVariable.Military, out var m) ? m : 0.5) * (1 - loss * cfg.MilitaryLossFactor));
            }
        }

        private static List<string> FrontRegions(SimWorld world, OwnerIndex owners, WorldAdjacency? adjacency, string civ, string enemy)
        {
            var all = new List<string>(owners.RegionsOf(civ));
            if (adjacency == null)
            {
                return all;
            }

            var front = all.FindAll(id => TouchesCiv(world, adjacency, id, enemy));
            return front.Count > 0 ? front : all;
        }

        private static bool TouchesCiv(SimWorld world, WorldAdjacency adjacency, string regionId, string civ)
        {
            foreach (var n in adjacency.NeighborsOf(regionId))
            {
                if (world.Region(n)?.OwnerCivId == civ)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The most cells a civ may get by war, absorption or settlement, or null for no cap: a civ outside the rail (an
        /// emergent civ or any fragment, docs/endings.md 6-4) has MaxEmergentCells; a rail civ with an influence score has
        /// CellsPerInfluence times it, or the most the rail gives it at once if that is more.
        /// </summary>
        public static int? CellCap(WarConfig cfg, RailData rail, string civId)
        {
            if (civId.StartsWith("emergent:", StringComparison.Ordinal) || civId.StartsWith("split:", StringComparison.Ordinal))
            {
                return cfg.MaxEmergentCells;
            }

            var influence = RailOwnership.Influence(rail, civId);
            return influence == null ? (int?)null : Math.Max(RailOwnership.MaxCells(rail, civId), (int)Math.Ceiling(cfg.CellsPerInfluence * influence.Value));
        }

        /// <summary>True when the civ already holds the most cells it may (<see cref="CellCap"/>).</summary>
        public static bool AtCellCap(SimWorld world, WarConfig cfg, RailData rail, string civId)
        {
            var cap = CellCap(cfg, rail, civId);
            if (cap == null)
            {
                return false;
            }

            var count = 0;
            foreach (var r in world.Regions.Values)
            {
                if (r.OwnerCivId == civId && ++count >= cap.Value)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The winner takes the loser's weakest region that touches the winner's land. False if there is none.</summary>
        private static bool Conquer(SimWorld world, WarConfig cfg, DiplomacyConfig dip, RailData rail, WorldAdjacency? adjacency, War war, string winner, string loser, Civilization.TraitConfig? traits)
        {
            if (adjacency == null)
            {
                return false;
            }

            // Only a rail civ may take a rail civ's land while the loser is in its rail time; a war an intervention started
            // breaks this and the cap (rail-civs-lead design §2-7).
            if (war.Cause != WarCause.Intervention && (AtCellCap(world, cfg, rail, winner)
                || (RailOwnership.InRailTime(rail, loser, world.Year) && !RailOwnership.IsRailCiv(rail, winner))))
            {
                return false;
            }

            RegionState? target = null;
            foreach (var id in RegionsOf(world, loser))
            {
                var r = world.Regions[id];
                if (TouchesCiv(world, adjacency, id, winner) && (target == null || r.Population < target.Population))
                {
                    target = r;
                }
            }

            if (target == null)
            {
                return false;
            }

            var ev = new CausalEvent { Kind = "war.conquest", Time = world.Year, RegionId = target.Id, SummaryKey = "war.conquest" };
            ev.CauseIds.Add(war.Id);
            CivTags.Append(ev, winner, loser);
            world.Causality.AppendNew("war.conquest", ev);

            target.OwnerCivId = winner;
            world.OwnerOverrides[target.Id] = new OwnerOverride
            {
                RegionId = target.Id,
                CivId = winner,
                RailOwnerId = RailOwnership.OwnerAt(rail, target.Id, world.Year) ?? "",
                ConqueredYear = world.Year,
                ConquestCausalId = ev.Id,
            };
            DiplomacyEngine.Record(world, winner, loser, RelationEventKind.Conquered, 1, new[] { ev.Id });
            if (traits != null)
            {
                Civilization.TraitEngine.OnConquered(world, traits, loser);
            }

            war.Momentum = 0;
            return true;
        }

        private static void CheckEnd(SimWorld world, WarConfig cfg, War war, Civilization.TraitConfig? traits, Sim.SimOptions? dynasties, bool policies, double years)
        {
            var defenderGone = RegionsOf(world, war.DefenderId).Count == 0;
            if (defenderGone || RegionsOf(world, war.AttackerId).Count == 0)
            {
                End(world, war, "Annexed", null, traits, policies, defenderGone ? war.AttackerId : war.DefenderId, null);
            }
            else if (war.AttackerStartStrength > 0 && Strength(world, war.AttackerId) < cfg.ExhaustionFraction * war.AttackerStartStrength)
            {
                End(world, war, "Surrender", (war.DefenderId, war.AttackerId, 1), traits, policies, war.DefenderId, war.AttackerId);
            }
            else if (war.DefenderStartStrength > 0 && Strength(world, war.DefenderId) < cfg.ExhaustionFraction * war.DefenderStartStrength)
            {
                End(world, war, "Surrender", (war.AttackerId, war.DefenderId, 1), traits, policies, war.AttackerId, war.DefenderId);
            }
            else if (world.Year - war.StartYear >= cfg.MaxWarYears)
            {
                End(world, war, "Stalemate", (war.AttackerId, war.DefenderId, 0.3), traits, policies, null, null);
            }
            else if (dynasties != null && Dynasties.DynastyEngine.TryPeaceMarriage(world, dynasties, war, years))
            {
                End(world, war, "Marriage", (war.AttackerId, war.DefenderId, 1), traits, policies, null, null);
            }
        }

        /// <summary>Ends every war the civ is in as a draw with a peace treaty (the ceasefire intervention, design 2026-12-01 §5-12).</summary>
        public static void EndByIntervention(SimWorld world, Sim.SimOptions options, string civId, string causeId)
        {
            foreach (var war in WarsOf(world, civId))
            {
                End(world, war, "Ceasefire", (war.AttackerId, war.DefenderId, 0.3), options.TraitRules, options.Policies && options.Traits, null, null, causeId);
            }
        }

        private static void End(
            SimWorld world, War war, string outcome, (string Actor, string Receiver, double Magnitude)? treaty,
            Civilization.TraitConfig? traits, bool policies, string? winner, string? loser, string? extraCause = null)
        {
            if (traits != null)
            {
                Civilization.TraitEngine.OnWarEnded(world, traits, war, outcome, winner, loser);
            }

            if (world.Leaders.Count > 0)
            {
                Dynasties.DynastyEngine.OnWarEnded(world, winner, loser);
            }

            if (policies)
            {
                Policies.PolicyEngine.OnWarEnded(world, war, loser);
            }

            var ev = new CausalEvent { Kind = "war.ended", Time = world.Year, SummaryKey = "war.ended" };
            ev.CauseIds.Add(war.Id);
            if (extraCause != null)
            {
                ev.CauseIds.Add(extraCause);
            }

            ev.TopInputs.Add(new CausalInput { Name = outcome, Contribution = 1 });
            var first = winner ?? war.AttackerId;
            CivTags.Append(ev, first, first == war.DefenderId ? war.AttackerId : war.DefenderId);
            AppendMembers(ev, war);
            world.Causality.AppendNew("war.end", ev);
            world.Wars.Remove(war.Id);
            if (treaty != null)
            {
                DiplomacyEngine.Record(world, treaty.Value.Actor, treaty.Value.Receiver, RelationEventKind.PeaceTreaty, treaty.Value.Magnitude, new[] { ev.Id });
            }
        }
    }
}
