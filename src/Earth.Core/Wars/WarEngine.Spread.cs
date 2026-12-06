using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Core.Causality;
using Earth.Core.Diplomacy;
using Earth.Core.World;

namespace Earth.Core.Wars
{
    public static partial class WarEngine
    {
        /// <summary>
        /// Civilizations that are in no side of a war may be pulled in: allies answer the call, hostile neighbours of the
        /// defender attack too, friends of the defender help. One random draw per (war, civilization), always taken.
        /// </summary>
        public static void SpreadWars(SimWorld world, WarConfig cfg, DiplomacyConfig dip, WorldAdjacency? adjacency, double years)
        {
            if (years <= 0)
            {
                return;
            }

            // Joining changes sides and relations, never land, so one owner index serves the whole pass.
            var owners = new OwnerIndex(world);
            foreach (var war in new List<War>(world.Wars.Values))
            {
                foreach (var civ in new List<string>(world.Civs.Keys))
                {
                    if (war.AttackerSide.Contains(civ) || war.DefenderSide.Contains(civ) || owners.RegionsOf(civ).Count == 0)
                    {
                        continue;
                    }

                    var u = world.Rng.Get("warjoin:" + war.Id + ":" + civ).NextDouble();
                    var choice = ChooseSide(world, owners, cfg, dip, adjacency, war, civ);
                    if (choice == null)
                    {
                        continue;
                    }

                    var (attackerSide, reason, rate) = choice.Value;
                    if (u >= 1 - Math.Exp(-rate * years))
                    {
                        continue;
                    }

                    Join(world, war, civ, attackerSide, reason);
                }
            }
        }

        private static (bool AttackerSide, string Reason, double Rate)? ChooseSide(
            SimWorld world, OwnerIndex owners, WarConfig cfg, DiplomacyConfig dip, WorldAdjacency? adjacency, War war, string civ)
        {
            var allyOfAttacker = DiplomacyEngine.AreAllied(world, civ, war.AttackerId);
            var allyOfDefender = DiplomacyEngine.AreAllied(world, civ, war.DefenderId);
            if (allyOfAttacker && allyOfDefender)
            {
                return null;
            }

            if (allyOfAttacker)
            {
                return (true, "Alliance", cfg.JoinRateAllyPerYear);
            }

            if (allyOfDefender)
            {
                return (false, "Alliance", cfg.JoinRateAllyPerYear);
            }

            var toDefender = DiplomacyEngine.Opinion(world, dip, civ, war.DefenderId);
            var toAttacker = DiplomacyEngine.Opinion(world, dip, civ, war.AttackerId);
            if (toDefender <= -cfg.JoinOpinion && toAttacker >= 0 && Touches(world, owners, adjacency, civ, war.DefenderId))
            {
                return (true, "Opportunism", cfg.JoinRateOpinionPerYear);
            }

            if (toDefender >= cfg.JoinOpinion && toAttacker <= 0)
            {
                return (false, "Friendship", cfg.JoinRateOpinionPerYear);
            }

            return null;
        }

        private static bool Touches(SimWorld world, OwnerIndex owners, WorldAdjacency? adjacency, string civ, string other)
        {
            if (adjacency == null)
            {
                return false;
            }

            foreach (var region in owners.RegionsOf(civ))
            {
                foreach (var n in adjacency.NeighborsOf(region))
                {
                    if (world.Region(n)?.OwnerCivId == other)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void Join(SimWorld world, War war, string civ, bool attackerSide, string reason)
        {
            var ev = new CausalEvent { Kind = "war.joined", Time = world.Year, SummaryKey = "war.joined" };
            ev.CauseIds.Add(war.Id);
            ev.TopInputs.Add(new CausalInput { Name = reason, Contribution = 1 });
            CivTags.Append(ev, civ, attackerSide ? war.AttackerId : war.DefenderId, attackerSide ? war.DefenderId : war.AttackerId);
            world.Causality.AppendNew("war.join", ev);

            (attackerSide ? war.AttackerSide : war.DefenderSide).Add(civ);
            DiplomacyEngine.Record(world, civ, attackerSide ? war.DefenderId : war.AttackerId, RelationEventKind.Insult, 0.5, new[] { ev.Id });
        }
    }
}
