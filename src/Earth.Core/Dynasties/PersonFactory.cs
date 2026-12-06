using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Decisions;
using Earth.Core.Rng;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Dynasties
{
    public static class PersonFactory
    {
        public static string NewId(SimWorld w)
        {
            return "person#" + (++w.PersonCounter).ToString("D6");
        }

        /// <summary>A new adult without parents (they stand for the region's lineage), with a random personality.</summary>
        public static Person Commoner(SimWorld w, DynastyConfig cfg, string civId, string regionId, double birthYear, bool female, RngStream rng, SimOptions? o = null)
        {
            var p = new Person
            {
                Id = NewId(w),
                BirthYear = birthYear,
                IsFemale = female,
                CivId = civId,
                RegionId = regionId,
                RootedInLineage = true,
                IsKey = true,
                Traits = Enumerable.Range(0, DecisionSpec.TraitCount).Select(_ => rng.NextDouble()).ToArray(),
                Ambition = rng.NextDouble(),
            };
            p.Abilities = new PersonAbilities
            {
                Administration = rng.NextDouble(),
                Military = rng.NextDouble(),
                Diplomacy = rng.NextDouble(),
                Learning = rng.NextDouble(),
            };
            p.Lineage = PickLineage(w.Regions[regionId], rng);
            NameKeyPerson(w, o, p, null);
            return w.AddPerson(p);
        }

        /// <summary>A newborn of two people: personality is the parents' mean plus noise, abilities half mean and half luck.</summary>
        public static Person Child(SimWorld w, DynastyConfig cfg, Person mother, Person father, double birthYear, RngStream rng, SimOptions? o = null)
        {
            var p = new Person
            {
                Id = NewId(w),
                BirthYear = birthYear,
                IsFemale = rng.NextDouble() < 0.5,
                FatherId = father.Id,
                MotherId = mother.Id,
                CivId = mother.CivId,
                RegionId = mother.RegionId,
                IsKey = true,
                HouseId = ChildHouse(w, mother, father),
            };
            p.Traits = Enumerable.Range(0, DecisionSpec.TraitCount)
                .Select(i => Inherit(DynastyEffects.Trait(mother, i), DynastyEffects.Trait(father, i), cfg, rng)).ToArray();
            p.Ambition = Inherit(mother.Ambition, father.Ambition, cfg, rng);
            p.Abilities = new PersonAbilities
            {
                Administration = Talent(mother.Abilities.Administration, father.Abilities.Administration, rng),
                Military = Talent(mother.Abilities.Military, father.Abilities.Military, rng),
                Diplomacy = Talent(mother.Abilities.Diplomacy, father.Abilities.Diplomacy, rng),
                Learning = Talent(mother.Abilities.Learning, father.Abilities.Learning, rng),
            };
            p.Lineage = MeanLineage(mother.Lineage, father.Lineage);
            mother.ChildIds.Add(p.Id);
            father.ChildIds.Add(p.Id);
            NameKeyPerson(w, o, p, p.HouseId != null && w.Houses.TryGetValue(p.HouseId, out var house) ? house.Surname : null);
            return w.AddPerson(p);
        }

        /// <summary>
        /// Gives the person a culture-fit name when the host supplied a namer. The hash is the first draw of the stream "name:id",
        /// computed without registering that stream, so naming never changes the saved random state.
        /// </summary>
        internal static void NameKeyPerson(SimWorld w, SimOptions? o, Person p, string? surname)
        {
            if (o?.Namer == null)
            {
                return;
            }

            var culture = o.Cultures?.CultureOf(p.CivId, p.RegionId ?? "", p.BirthYear);
            if (surname == null && o.Namer.WifeKeepsOwnSurname(culture, p.BirthYear))
            {
                // Where people keep their birth surname (so a wife marrying in keeps hers), someone outside a house has her own.
                surname = o.Namer.Surname(culture, p.BirthYear, NameHash(w, "surname:" + p.Id));
            }

            p.Name = o.Namer.Name(culture, p.BirthYear, p.IsFemale, surname, NameHash(w, "name:" + p.Id));
        }

        internal static ulong NameHash(SimWorld w, string key)
        {
            return RngStream.FromState(RngStream.Mix64(unchecked((ulong)w.Seed) ^ StableHash.Fnv1a64(key))).NextUInt64();
        }

        /// <summary>Weds two people. The one of lower standing moves to the other's civ and region (equal: the wife follows the husband).</summary>
        public static void Marry(SimWorld w, Person a, Person b)
        {
            a.SpouseIds.Add(b.Id);
            b.SpouseIds.Add(a.Id);
            var wife = a.IsFemale ? a : b;
            var husband = ReferenceEquals(wife, a) ? b : a;
            var mover = Rank(w, wife) > Rank(w, husband) ? husband : wife;
            var anchor = ReferenceEquals(mover, wife) ? husband : wife;
            mover.CivId = anchor.CivId;
            mover.RegionId = anchor.RegionId;
        }

        /// <summary>Standing: leader 4, ruling house 2, noble house 1, others 0. (Heirs of the ruling house, 3, are added with succession.)</summary>
        public static int Rank(SimWorld w, Person p)
        {
            if (p.CivId != null && w.Leaders.TryGetValue(p.CivId, out var l) && l.PersonId == p.Id)
            {
                return 4;
            }

            if (p.HouseId != null && w.Houses.TryGetValue(p.HouseId, out var h))
            {
                return h.Kind == HouseKind.Ruling ? 2 : 1;
            }

            return 0;
        }

        /// <summary>An ability counts in full only from adulthood.</summary>
        public static double EffectiveAbility(Person p, double raw, double year, DynastyConfig cfg)
        {
            return raw * Math.Min(1, Math.Max(0, Age(p, year)) / cfg.AbilityAdultAge);
        }

        /// <summary>Standard normal by Box-Muller.</summary>
        public static double Gaussian(RngStream rng)
        {
            var u1 = 1 - rng.NextDouble();
            var u2 = rng.NextDouble();
            return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
        }

        public static bool Alive(Person p)
        {
            return p.DeathYear == null;
        }

        public static double Age(Person p, double year)
        {
            return year - p.BirthYear;
        }

        public static double Clamp01(double v)
        {
            return v < 0 ? 0 : v > 1 ? 1 : v;
        }

        private static string? ChildHouse(SimWorld w, Person mother, Person father)
        {
            var motherRuling = mother.HouseId != null && w.Houses.TryGetValue(mother.HouseId, out var mh) && mh.Kind == HouseKind.Ruling;
            var fatherRuling = father.HouseId != null && w.Houses.TryGetValue(father.HouseId, out var fh) && fh.Kind == HouseKind.Ruling;
            return motherRuling && !fatherRuling ? mother.HouseId : father.HouseId;
        }

        private static double Inherit(double a, double b, DynastyConfig cfg, RngStream rng)
        {
            return Clamp01((a + b) / 2 + Gaussian(rng) * cfg.TraitNoise);
        }

        private static double Talent(double a, double b, RngStream rng)
        {
            return (a + b) / 2 * 0.5 + rng.NextDouble() * 0.5;
        }

        private static LineageComposition PickLineage(RegionState region, RngStream rng)
        {
            var u = rng.NextDouble();
            var chosen = "";
            var cumulative = 0.0;
            foreach (var kv in region.Lineage.Shares.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                chosen = kv.Key;
                cumulative += kv.Value;
                if (u < cumulative)
                {
                    break;
                }
            }

            var l = new LineageComposition();
            l.Shares[chosen] = 1.0;
            return l;
        }

        private static LineageComposition MeanLineage(LineageComposition a, LineageComposition b)
        {
            var sum = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var kv in a.Shares.Concat(b.Shares))
            {
                sum[kv.Key] = (sum.TryGetValue(kv.Key, out var v) ? v : 0) + kv.Value / 2;
            }

            return LineageComposition.Normalize(sum);
        }
    }
}
