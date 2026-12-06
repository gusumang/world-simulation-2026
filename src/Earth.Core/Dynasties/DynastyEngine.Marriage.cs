using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Diplomacy;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;
using static Earth.Core.Dynasties.PersonFactory;

namespace Earth.Core.Dynasties
{
    public static partial class DynastyEngine
    {
        /// <summary>The leader and the living heirs of a civ's ruling house in order, produced one at a time (a match search rarely needs the whole family).</summary>
        private static IEnumerable<Person> Royals(SimWorld w, DynastyConfig cfg, CivState civ, double now, LivingLines? lines = null)
        {
            var house = RulingHouse(w, civ.Id);
            if (house == null)
            {
                yield break;
            }

            var leader = w.Leaders.TryGetValue(civ.Id, out var rec) && w.People.TryGetValue(rec.PersonId, out var lp) && Alive(lp) ? lp : null;
            if (leader != null)
            {
                yield return leader;
            }

            foreach (var heir in Succession.Heirs(w, civ, leader, house, false, now, cfg, lines))
            {
                yield return heir;
            }
        }

        /// <summary>Living members of a civ's noble houses, by house id then age.</summary>
        private static List<Person> Nobles(SimWorld w, CivState civ)
        {
            return w.Living.Values
                .Where(p => p.CivId == civ.Id && p.HouseId != null && w.Houses.TryGetValue(p.HouseId, out var h) && h.Kind == HouseKind.Noble && h.EndedYear == null)
                .OrderBy(p => p.HouseId, StringComparer.Ordinal).ThenBy(p => p.BirthYear).ThenBy(p => p.Id, StringComparer.Ordinal).ToList();
        }

        /// <summary>The first pair (in order of <paramref name="xs"/>, then <paramref name="ys"/>) who may wed. Each list is walked only as far as needed.</summary>
        private static (Person, Person)? FindMatch(SimWorld w, DynastyConfig cfg, IEnumerable<Person> xs, IEnumerable<Person> ys, double now)
        {
            var seenYs = new List<Person>();
            using var moreYs = ys.Where(p => p.Active).GetEnumerator();
            foreach (var x in xs.Where(p => p.Active))
            {
                for (var i = 0; ; i++)
                {
                    if (i == seenYs.Count)
                    {
                        if (!moreYs.MoveNext())
                        {
                            break;
                        }

                        seenYs.Add(moreYs.Current);
                    }

                    if (CanMarry(w, x, seenYs[i], now, cfg))
                    {
                        return (x, seenYs[i]);
                    }
                }
            }

            return null;
        }

        private static double DiplomacyOf(SimWorld w, DynastyConfig cfg, string civId, double now)
        {
            return w.Leaders.TryGetValue(civId, out var rec) && w.People.TryGetValue(rec.PersonId, out var p) && Alive(p)
                ? PersonFactory.EffectiveAbility(p, p.Abilities.Diplomacy, now, cfg)
                : 0.5;
        }

        /// <summary>Friendly neighbours marry their royal (else noble) children now and then; the bond builds trust.</summary>
        private static void DiplomaticMarriages(SimWorld w, SimOptions o, double now, double years, LivingLines? lines)
        {
            if (Math.Floor(now) == Math.Floor(now - years))
            {
                return;
            }

            var cfg = o.DynastyRules;
            var pairs = new SortedSet<string>(StringComparer.Ordinal);
            // With contact required, every neighbour pair is in contact, so the contacts below already hold it (no need to build the contacted map).
            var adjacency = o.RequireContact ? null : o.Adjacency;
            if (adjacency != null)
            {
                pairs.UnionWith(WarEngine.NeighbourPairs(w, adjacency));
            }

            foreach (var c in w.Contacts.Values)
            {
                var a = w.Region(c.RegionA)?.OwnerCivId;
                var b = w.Region(c.RegionB)?.OwnerCivId;
                if (a != null && b != null && a != b)
                {
                    pairs.Add(PairKey.Of(a, b));
                }
            }

            foreach (var key in pairs)
            {
                var bar = key.IndexOf('|');
                var idA = key.Substring(0, bar);
                var idB = key.Substring(bar + 1);
                var civA = w.Civ(idA);
                var civB = w.Civ(idB);
                if (!TraitEngine.Has(civA) || !TraitEngine.Has(civB) || WarEngine.AtWar(w, idA, idB)
                    || DiplomacyEngine.Opinion(w, o.Diplomacy, idA, idB) < cfg.DiploOpinionMin
                    || DiplomacyEngine.Opinion(w, o.Diplomacy, idB, idA) < cfg.DiploOpinionMin)
                {
                    continue;
                }

                var skill = (DiplomacyOf(w, cfg, idA, now) + DiplomacyOf(w, cfg, idB, now)) / 2;
                var rate = cfg.DiploMarriageRate * (1 + cfg.DiplomacyRate * (skill - 0.5));
                if (w.Rng.Get("marriage:" + key).NextDouble() >= 1 - Math.Exp(-rate))
                {
                    continue;
                }

                var scale = 1.0;
                var match = FindMatch(w, cfg, Royals(w, cfg, civA!, now, lines?.Refresh(w)), Royals(w, cfg, civB!, now, lines), now);
                if (match == null)
                {
                    scale = cfg.NobleMarriageScale;
                    match = FindMatch(w, cfg, Nobles(w, civA!), Nobles(w, civB!), now);
                }

                if (match != null)
                {
                    Wed(w, o, civA!, civB!, match.Value.Item1, match.Value.Item2, "diplomatic", scale, now, Array.Empty<string>());
                }
            }
        }

        /// <summary>Marries the two and records the bond between their civs (x belongs to <paramref name="civA"/>, y to <paramref name="civB"/>).</summary>
        internal static CausalEvent Wed(SimWorld w, SimOptions o, CivState civA, CivState civB, Person x, Person y, string kind, double scale, double now,
            IEnumerable<string> causeIds)
        {
            var cfg = o.DynastyRules;
            PersonFactory.Marry(w, x, y);
            x.Fame = Clamp01(x.Fame + cfg.FameMarriage);
            y.Fame = Clamp01(y.Fame + cfg.FameMarriage);
            var ev = new CausalEvent { Kind = "person.married", Time = now, RegionId = x.RegionId, SummaryKey = "person.married" };
            ev.PersonIds.Add(x.Id);
            ev.PersonIds.Add(y.Id);
            ev.TopInputs.Add(new CausalInput { Name = TraitEngine.CivTag(civA.Id), Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = TraitEngine.CivTag(civB.Id), Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = kind, Contribution = scale });
            ev.CauseIds.AddRange(causeIds);
            w.Causality.AppendNew("person", ev);
            if (o.Bonds && DynastyEffects.LeaderOf(w, civA.Id) is { } leaderA && DynastyEffects.LeaderOf(w, civB.Id) is { } leaderB)
            {
                Bonds.BondEngine.Record(w, leaderA.Id, leaderB.Id, Bonds.BondKind.Friendship, o.BondRules.LeaderMarriageMagnitude, ev.Id);
            }

            DiplomacyEngine.Record(w, civA.Id, civB.Id, RelationEventKind.Marriage, scale, new[] { ev.Id });
            DiplomacyEngine.Record(w, civB.Id, civA.Id, RelationEventKind.Marriage, scale, new[] { ev.Id });
            return ev;
        }

        /// <summary>
        /// A long, worn-out, undecided war may end by marrying the two royal houses. Returns true if it did (the caller ends the war).
        /// </summary>
        public static bool TryPeaceMarriage(SimWorld w, SimOptions o, War war, double years)
        {
            var cfg = o.DynastyRules;
            if (w.Year - war.StartYear < cfg.PeaceMinYears || Math.Abs(war.Momentum) >= cfg.PeaceMomentumMax
                || WarEngine.Strength(w, war.AttackerId) >= cfg.PeaceStrengthMax * war.AttackerStartStrength
                || WarEngine.Strength(w, war.DefenderId) >= cfg.PeaceStrengthMax * war.DefenderStartStrength)
            {
                return false;
            }

            var civA = w.Civ(war.AttackerId);
            var civB = w.Civ(war.DefenderId);
            if (!TraitEngine.Has(civA) || !TraitEngine.Has(civB)
                || w.Rng.Get("peace-marriage:" + war.Id).NextDouble() >= 1 - Math.Exp(-cfg.PeaceMarriageRate * years))
            {
                return false;
            }

            var match = FindMatch(w, cfg, Royals(w, cfg, civA!, w.Year), Royals(w, cfg, civB!, w.Year), w.Year);
            if (match == null)
            {
                return false;
            }

            Wed(w, o, civA!, civB!, match.Value.Item1, match.Value.Item2, "peace", 1, w.Year, new[] { war.Id });
            return true;
        }
    }
}
