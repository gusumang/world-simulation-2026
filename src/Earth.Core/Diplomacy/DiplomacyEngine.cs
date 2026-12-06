using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Core.Causality;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Diplomacy
{
    /// <summary>Relations between civilizations: records of what happened, alliances, and what both sides think of each other.</summary>
    public static class DiplomacyEngine
    {
        private const string Path = "Diplomacy";

        /// <summary>Records something one civilization did to another and writes the causal event for it.</summary>
        public static RelationRecord Record(
            SimWorld world,
            string actorId,
            string receiverId,
            RelationEventKind kind,
            double magnitude,
            IEnumerable<string>? causeIds = null)
        {
            if (kind == RelationEventKind.AllianceFormed || kind == RelationEventKind.AllianceBroken)
            {
                throw new ContractException(Path, "'" + kind + "' changes the alliance state: use SetAlliance");
            }

            return Add(world, actorId, receiverId, kind, magnitude, causeIds);
        }

        /// <summary>
        /// Forms or breaks an alliance (actor is the one who acted) and returns the new record, or null if the state
        /// was already as asked. <paramref name="inputs"/> become the TopInputs of the causal event.
        /// </summary>
        public static RelationRecord? SetAlliance(
            SimWorld world,
            string actorId,
            string receiverId,
            bool allied,
            double magnitude,
            IEnumerable<string>? causeIds = null,
            IEnumerable<CausalInput>? inputs = null)
        {
            Validate(world, actorId, receiverId, magnitude);
            var existing = world.Relations.TryGetValue(PairKey.Of(actorId, receiverId), out var current) && current.Allied;
            if (existing == allied)
            {
                return null;
            }

            var kind = allied ? RelationEventKind.AllianceFormed : RelationEventKind.AllianceBroken;
            var record = Add(world, actorId, receiverId, kind, magnitude, causeIds, inputs);
            world.Relations[PairKey.Of(actorId, receiverId)].Allied = allied;
            return record;
        }

        /// <summary>
        /// The alliance intervention. With no partners listed it breaks every alliance of <paramref name="civId"/>;
        /// otherwise each listed partner is toggled (allied -> broken, not allied -> formed), in list order.
        /// </summary>
        public static void ToggleAlliances(SimWorld world, string civId, IReadOnlyList<string> otherCivIds, double strength, IEnumerable<string> causeIds)
        {
            var causes = new List<string>(causeIds);
            if (otherCivIds.Count == 0)
            {
                foreach (var ally in AlliesOf(world, civId))
                {
                    SetAlliance(world, civId, ally, false, strength, causes);
                }

                return;
            }

            foreach (var other in otherCivIds)
            {
                SetAlliance(world, civId, other, !AreAllied(world, civId, other), strength, causes);
            }
        }

        /// <summary>Checks the civilizations of an alliance intervention before anything is changed.</summary>
        public static void ValidateToggle(SimWorld world, string civId, IReadOnlyList<string> otherCivIds)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal) { civId };
            RequireCiv(world, civId);
            foreach (var other in otherCivIds)
            {
                RequireCiv(world, other);
                if (!seen.Add(other))
                {
                    throw new ContractException(Path, "civilization '" + other + "' is listed twice or is the target itself");
                }
            }
        }

        public static bool AreAllied(SimWorld world, string a, string b)
        {
            return world.Relations.TryGetValue(PairKey.Of(a, b), out var pair) && pair.Allied;
        }

        /// <summary>The civilizations allied with the given one, in id order.</summary>
        public static IReadOnlyList<string> AlliesOf(SimWorld world, string civId)
        {
            var result = new List<string>();
            foreach (var pair in world.Relations.Values)
            {
                if (!pair.Allied)
                {
                    continue;
                }

                if (pair.A == civId)
                {
                    result.Add(pair.B);
                }
                else if (pair.B == civId)
                {
                    result.Add(pair.A);
                }
            }

            result.Sort(StringComparer.Ordinal);
            return result;
        }

        /// <summary>Called once per world tick (years = tick length, world.Year is the end of the tick): alliances form and break.</summary>
        public static void Tick(SimWorld world, DiplomacyConfig cfg, double years, bool autonomousAlliances = true, Civilization.TraitConfig? traits = null)
        {
            Prune(world, cfg);
            if (!autonomousAlliances)
            {
                return;
            }

            // Alliance changes only touch the pair in hand, never the dictionary itself, so no copy is needed.
            foreach (var pair in world.Relations.Values)
            {
                if (world.Civ(pair.A) == null || world.Civ(pair.B) == null)
                {
                    continue;
                }

                var recovery = RecoverySpeed(world, cfg, pair);
                var a = OpinionOf(world, cfg, pair, pair.A, pair.B, recovery);
                var b = OpinionOf(world, cfg, pair, pair.B, pair.A, recovery);
                if (!pair.Allied)
                {
                    if (years > 0 && !WarEngine.AtWar(world, pair.A, pair.B))
                    {
                        var affinity = Ideology.IdeologyEngine.Affinity(world.Civ(pair.A), world.Civ(pair.B));
                        if (a + affinity >= cfg.AllyOpinion && b + affinity >= cfg.AllyOpinion
                            && world.Rng.Get("alliance:" + PairKey.Of(pair.A, pair.B)).NextDouble()
                                < 1 - Math.Exp(-cfg.AllianceRatePerYear * years
                                    * (traits == null ? 1 : Civilization.TraitEngine.OpennessFactor(world.Civ(pair.A), world.Civ(pair.B), traits.OpennessAlliance))
                                    * Dynasties.DynastyEffects.DiplomacyFactor(world, pair.A, pair.B)))
                        {
                            ChangeAlliance(world, cfg, pair, pair.A, pair.B, true);
                        }
                    }
                }
                else if (Math.Min(a, b) <= cfg.BreakOpinion)
                {
                    var actorIsB = b < a;
                    ChangeAlliance(world, cfg, pair, actorIsB ? pair.B : pair.A, actorIsB ? pair.A : pair.B, false);
                }
            }
        }

        private static void ChangeAlliance(SimWorld world, DiplomacyConfig cfg, PairRelation pair, string actor, string other, bool allied)
        {
            var top = TopCauses(world, cfg, pair, allied);
            SetAlliance(
                world,
                actor,
                other,
                allied,
                1,
                top.ConvertAll(t => t.Key),
                top.ConvertAll(t => new CausalInput { Name = t.Kind, Contribution = t.Value }));
        }

        /// <summary>Up to 3 records that push trust most in the wanted direction (up for forming, down for breaking).</summary>
        private static List<(string Key, string Kind, double Value)> TopCauses(SimWorld world, DiplomacyConfig cfg, PairRelation pair, bool positive)
        {
            var recovery = RecoverySpeed(world, cfg, pair);
            var list = new List<(string Key, string Kind, double Value)>();
            foreach (var r in pair.Records)
            {
                if (r.CausalId.Length == 0)
                {
                    continue;
                }

                var effect = cfg.Effects[r.Kind];
                var value = effect.Trust * r.Magnitude * Weight(world, effect, r, recovery);
                if (positive ? value > 0 : value < 0)
                {
                    list.Add((r.CausalId, r.Kind.ToString(), value));
                }
            }

            list.Sort((x, y) =>
            {
                var c = Math.Abs(y.Value).CompareTo(Math.Abs(x.Value));
                return c != 0 ? c : string.CompareOrdinal(x.Key, y.Key);
            });
            return list.Count > 3 ? list.GetRange(0, 3) : list;
        }

        private static double Weight(SimWorld world, RelationEffect effect, RelationRecord r, double recovery)
        {
            var age = Math.Max(0, world.Year - r.Year);
            if (effect.Hostile)
            {
                age *= recovery;
            }

            return effect.Scar + (1 - effect.Scar) * Math.Pow(0.5, age / effect.HalfLifeYears);
        }

        /// <summary>How civilization <paramref name="from"/> sees <paramref name="to"/>, computed from the records.</summary>
        public static RelationAxes Axes(SimWorld world, DiplomacyConfig cfg, string from, string to)
        {
            if (!world.Relations.TryGetValue(PairKey.Of(from, to), out var pair))
            {
                return default;
            }

            return Compute(world, cfg, pair, from, to, RecoverySpeed(world, cfg, pair));
        }

        /// <summary>Overall attitude of <paramref name="from"/> towards <paramref name="to"/> in [-1,1]. 0 when they have no relation yet.</summary>
        public static double Opinion(SimWorld world, DiplomacyConfig cfg, string from, string to)
        {
            if (!world.Relations.ContainsKey(PairKey.Of(from, to)))
            {
                return 0;
            }

            var pair = world.Relations[PairKey.Of(from, to)];
            return OpinionOf(world, cfg, pair, from, to, RecoverySpeed(world, cfg, pair));
        }

        private static double OpinionOf(SimWorld world, DiplomacyConfig cfg, PairRelation pair, string from, string to, double recovery)
        {
            var axes = Compute(world, cfg, pair, from, to, recovery);
            var opinion = axes.Trust + cfg.DependenceWeight * axes.Dependence - cfg.GrudgeWeight * axes.Grudge - cfg.FearWeight * axes.Fear;
            var a = world.Civ(from)?.Culture ?? "";
            var b = world.Civ(to)?.Culture ?? "";
            if (a.Length > 0 && b.Length > 0)
            {
                opinion += a == b ? cfg.CultureOpinion : -cfg.CultureOpinion;
            }

            opinion += Bonds.BondEngine.NationalBonus(world, from, to);
            return Math.Max(-1, Math.Min(1, opinion));
        }

        /// <summary>Removes ordinary records that have faded away for good (scarred ones stay) and pairs left empty.</summary>
        public static void Prune(SimWorld world, DiplomacyConfig cfg)
        {
            var empty = new List<string>();
            foreach (var pair in world.Relations)
            {
                pair.Value.Records.RemoveAll(r =>
                {
                    var effect = cfg.Effects[r.Kind];
                    return effect.Scar == 0 && world.Year - r.Year > cfg.PruneHalfLives * effect.HalfLifeYears;
                });
                if (pair.Value.Records.Count == 0 && !pair.Value.Allied)
                {
                    empty.Add(pair.Key);
                }
            }

            foreach (var key in empty)
            {
                world.Relations.Remove(key);
            }
        }

        /// <summary>How much faster hostile records fade for this pair: trade dependence and shared culture help, distant cultures hinder.</summary>
        private static double RecoverySpeed(SimWorld world, DiplomacyConfig cfg, PairRelation pair)
        {
            var dependence = Math.Max(
                Compute(world, cfg, pair, pair.A, pair.B, 1).Dependence,
                Compute(world, cfg, pair, pair.B, pair.A, 1).Dependence);
            var a = world.Civ(pair.A)?.Culture ?? "";
            var b = world.Civ(pair.B)?.Culture ?? "";
            var culture = a.Length == 0 || b.Length == 0 ? 1 : a == b ? cfg.SameCultureRecovery : cfg.DifferentCultureRecovery;
            return (1 + cfg.DependenceRecoveryBoost * dependence) * culture;
        }

        private static RelationAxes Compute(SimWorld world, DiplomacyConfig cfg, PairRelation pair, string from, string to, double recovery)
        {
            double trust = 0, fear = 0, dependence = 0, grudge = 0;
            foreach (var r in pair.Records)
            {
                var effect = cfg.Effects[r.Kind];
                double share;
                if (r.ReceiverId == from && r.ActorId == to)
                {
                    share = 1;
                }
                else if (r.ActorId == from && r.ReceiverId == to)
                {
                    share = effect.ReverseFactor;
                }
                else
                {
                    continue;
                }

                var k = share * r.Magnitude * Weight(world, effect, r, recovery);
                trust += effect.Trust * k;
                fear += effect.Fear * k;
                dependence += effect.Dependence * k;
                grudge += effect.Grudge * k;
            }

            return new RelationAxes(
                Math.Max(-1, Math.Min(1, trust)),
                Math.Max(0, Math.Min(1, fear)),
                Math.Max(0, Math.Min(1, dependence)),
                Math.Max(0, Math.Min(1, grudge)));
        }

        private static RelationRecord Add(
            SimWorld world,
            string actorId,
            string receiverId,
            RelationEventKind kind,
            double magnitude,
            IEnumerable<string>? causeIds,
            IEnumerable<CausalInput>? inputs = null)
        {
            Validate(world, actorId, receiverId, magnitude);

            var name = "relation." + kind.ToString().ToLowerInvariant();
            var ev = new CausalEvent { Kind = name, Time = world.Year, SummaryKey = name };
            if (causeIds != null)
            {
                ev.CauseIds.AddRange(causeIds);
            }

            if (inputs != null)
            {
                ev.TopInputs.AddRange(inputs);
            }

            if (kind != RelationEventKind.TradeDeal)
            {
                CivTags.Append(ev, actorId, receiverId);
            }

            // Appending first: a bad cause id throws before the relation state is touched.
            world.Causality.AppendNew("relation", ev);

            var key = PairKey.Of(actorId, receiverId);
            if (!world.Relations.TryGetValue(key, out var pair))
            {
                var first = string.CompareOrdinal(actorId, receiverId) <= 0;
                pair = new PairRelation { A = first ? actorId : receiverId, B = first ? receiverId : actorId };
                world.Relations[key] = pair;
            }

            var record = new RelationRecord
            {
                CausalId = ev.Id,
                ActorId = actorId,
                ReceiverId = receiverId,
                Kind = kind,
                Year = world.Year,
                Magnitude = magnitude,
            };
            pair.Records.Add(record);
            return record;
        }

        private static void Validate(SimWorld world, string actorId, string receiverId, double magnitude)
        {
            if (actorId == receiverId)
            {
                throw new ContractException(Path, "a civilization cannot have a relation with itself ('" + actorId + "')");
            }

            foreach (var id in new[] { actorId, receiverId })
            {
                if (id.Contains("|"))
                {
                    throw new ContractException(Path, "civilization id '" + id + "' must not contain '|'");
                }

                RequireCiv(world, id);
            }

            if (double.IsNaN(magnitude) || magnitude < 0 || magnitude > 1)
            {
                throw new ContractException(Path, "magnitude must be between 0 and 1, got " + magnitude);
            }
        }

        private static void RequireCiv(SimWorld world, string id)
        {
            if (world.Civ(id) == null)
            {
                throw new ContractException(Path, "unknown civilization '" + id + "'");
            }
        }
    }
}
