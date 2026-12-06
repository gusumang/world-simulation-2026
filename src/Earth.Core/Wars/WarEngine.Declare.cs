using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Core.Causality;
using Earth.Core.Diplomacy;
using Earth.Core.World;

namespace Earth.Core.Wars
{
    public static partial class WarEngine
    {
        private const string Path = "WarEngine";

        /// <summary>Starts a war. Everything is checked before anything is changed.</summary>
        public static War Declare(
            SimWorld world,
            string attackerId,
            string defenderId,
            WarCause cause,
            IEnumerable<string> causeIds,
            IEnumerable<CausalInput> inputs)
        {
            ValidateDeclare(world, attackerId, defenderId);

            var ev = new CausalEvent { Kind = "war.declared", Time = world.Year, SummaryKey = "war.declared" };
            ev.CauseIds.AddRange(causeIds);
            ev.TopInputs.AddRange(inputs);
            CivTags.Append(ev, attackerId, defenderId);
            world.Causality.AppendNew("war", ev);

            var war = new War
            {
                Id = ev.Id,
                AttackerId = attackerId,
                DefenderId = defenderId,
                StartYear = world.Year,
                Cause = cause,
                AttackerStartStrength = Strength(world, attackerId),
                DefenderStartStrength = Strength(world, defenderId),
            };
            war.AttackerSide.Add(attackerId);
            war.DefenderSide.Add(defenderId);
            world.Wars[war.Id] = war;
            DiplomacyEngine.Record(world, attackerId, defenderId, RelationEventKind.WarDeclared, 1, new[] { war.Id });
            return war;
        }

        /// <summary>Checks a declaration without changing anything (also used before an intervention changes the world).</summary>
        public static void ValidateDeclare(SimWorld world, string attackerId, string defenderId)
        {
            if (attackerId == defenderId)
            {
                throw new ContractException(Path, "a civilization cannot fight itself ('" + attackerId + "')");
            }

            foreach (var id in new[] { attackerId, defenderId })
            {
                if (id.Contains("|"))
                {
                    throw new ContractException(Path, "civilization id '" + id + "' must not contain '|'");
                }

                if (world.Civ(id) == null)
                {
                    throw new ContractException(Path, "unknown civilization '" + id + "'");
                }
            }

            if (AtWar(world, attackerId, defenderId))
            {
                throw new ContractException(Path, "'" + attackerId + "' and '" + defenderId + "' are already at war");
            }

            if (DiplomacyEngine.AreAllied(world, attackerId, defenderId))
            {
                throw new ContractException(Path, "'" + attackerId + "' and '" + defenderId + "' are allied: break the alliance first");
            }
        }

        /// <summary>True when the two civilizations are on opposite sides of some war.</summary>
        public static bool AtWar(SimWorld world, string a, string b)
        {
            foreach (var war in world.Wars.Values)
            {
                if ((war.AttackerSide.Contains(a) && war.DefenderSide.Contains(b))
                    || (war.AttackerSide.Contains(b) && war.DefenderSide.Contains(a)))
                {
                    return true;
                }
            }

            return false;
        }

        public static IReadOnlyList<War> WarsOf(SimWorld world, string civId)
        {
            var result = new List<War>();
            foreach (var war in world.Wars.Values)
            {
                if (war.AttackerSide.Contains(civId) || war.DefenderSide.Contains(civId))
                {
                    result.Add(war);
                }
            }

            return result;
        }

        /// <summary>
        /// Neighbouring civilization pairs (in pair-key order) may declare war on each other. Each pair has its own
        /// random stream and always draws two numbers, so other pairs never change its outcome.
        /// </summary>
        public static List<War> DeclareAutonomous(SimWorld world, WarConfig cfg, DiplomacyConfig dip, WorldAdjacency? adjacency, double years)
        {
            var started = new List<War>();
            if (adjacency == null || years <= 0)
            {
                return started;
            }

            var owners = new OwnerIndex(world);
            foreach (var key in NeighbourPairs(world, adjacency))
            {
                var bar = key.IndexOf('|');
                var a = key.Substring(0, bar);
                var b = key.Substring(bar + 1);
                if (AtWar(world, a, b) || DiplomacyEngine.AreAllied(world, a, b) || InCooldown(world, cfg, dip, key))
                {
                    continue;
                }

                var scoreA = ScoreFor(world, owners, cfg, dip, a, b);
                var scoreB = ScoreFor(world, owners, cfg, dip, b, a);
                if (scoreA.Total < cfg.MinScore && scoreB.Total < cfg.MinScore)
                {
                    continue;
                }

                var sum = scoreA.Total + scoreB.Total;
                var rng = world.Rng.Get("war:" + key);
                var u1 = rng.NextDouble();
                var u2 = rng.NextDouble();
                if (u1 >= 1 - Math.Exp(-cfg.RatePerYear * sum * years))
                {
                    continue;
                }

                var aAttacks = u2 * sum < scoreA.Total;
                var score = aAttacks ? scoreA : scoreB;
                started.Add(Declare(world, aAttacks ? a : b, aAttacks ? b : a, score.Main, RecentHostileCauses(world, dip, key), score.Inputs));
            }

            return started;
        }

        internal static SortedSet<string> NeighbourPairs(SimWorld world, WorldAdjacency adjacency)
        {
            var pairs = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var region in world.Regions.Values)
            {
                if (region.OwnerCivId == null)
                {
                    continue;
                }

                foreach (var neighbour in adjacency.NeighborsOf(region.Id))
                {
                    var other = world.Region(neighbour)?.OwnerCivId;
                    if (other != null && other != region.OwnerCivId && !other.Contains("|") && !region.OwnerCivId.Contains("|"))
                    {
                        pairs.Add(PairKey.Of(region.OwnerCivId, other));
                    }
                }
            }

            return pairs;
        }

        internal static bool InCooldown(SimWorld world, WarConfig cfg, DiplomacyConfig dip, string key)
        {
            if (!world.Relations.TryGetValue(key, out var pair))
            {
                return false;
            }

            foreach (var r in pair.Records)
            {
                if ((r.Kind == RelationEventKind.PeaceTreaty || r.Kind == RelationEventKind.Conquered) && world.Year - r.Year < cfg.CooldownYears)
                {
                    return true;
                }
            }

            return false;
        }

        internal static List<string> RecentHostileCauses(SimWorld world, DiplomacyConfig dip, string key)
        {
            var result = new List<string>();
            if (!world.Relations.TryGetValue(key, out var pair))
            {
                return result;
            }

            for (var i = pair.Records.Count - 1; i >= 0 && result.Count < 3; i--)
            {
                var r = pair.Records[i];
                if (r.CausalId.Length > 0 && dip.Effects[r.Kind].Hostile)
                {
                    result.Add(r.CausalId);
                }
            }

            return result;
        }
    }
}
