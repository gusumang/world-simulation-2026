using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Rng;
using Earth.Core.Sim;
using Earth.Core.World;
using static Earth.Core.Dynasties.PersonFactory;

namespace Earth.Core.Dynasties
{
    public static partial class DynastyEngine
    {
        /// <summary>Living people grouped by civ, each group in id order.</summary>
        private static Dictionary<string, List<Person>> GroupLiving(SimWorld w)
        {
            var groups = new Dictionary<string, List<Person>>(StringComparer.Ordinal);
            foreach (var p in w.Living.Values)
            {
                if (p.CivId == null)
                {
                    continue;
                }

                if (!groups.TryGetValue(p.CivId, out var list))
                {
                    list = new List<Person>();
                    groups[p.CivId] = list;
                }

                list.Add(p);
            }

            return groups;
        }

        /// <summary>Health, fame and death for everyone of a civ (active or not).</summary>
        private static Dictionary<string, string> Life(SimWorld w, SimOptions o, CivState civ, List<Person> people, double now, double years, RngStream rng)
        {
            var deaths = new Dictionary<string, string>(StringComparer.Ordinal);
            var cfg = o.DynastyRules;
            var medical = cfg.Medical(civ.Stage);
            w.Leaders.TryGetValue(civ.Id, out var leaderRecord);
            var fameDecay = Math.Exp(-cfg.FameDecay * years);
            foreach (var p in people)
            {
                if (!Alive(p))
                {
                    continue;
                }

                var age = Age(p, now);
                p.Health = age < cfg.OldAge
                    ? Math.Min(1, p.Health + cfg.HealthRecovery * years)
                    : Math.Max(0, p.Health - cfg.OldHealthLoss * years);
                if (leaderRecord != null && leaderRecord.PersonId == p.Id)
                {
                    p.Fame = Math.Min(1, p.Fame + cfg.FameReign * years);
                }

                p.Fame *= fameDecay;

                var rate = (cfg.DeathBase + cfg.DeathGompertz * Math.Exp(cfg.DeathAgeRate * age)) * medical * (1 + cfg.HealthDeath * (1 - p.Health))
                    + (age < cfg.ChildAge ? cfg.ChildDeath : 0);
                if (p.Health <= 0 || rng.NextDouble() < 1 - Math.Exp(-rate * years))
                {
                    deaths[p.Id] = Kill(w, p, now, "natural", Array.Empty<string>()).Id;
                }
            }

            return deaths;
        }

        /// <summary>Replaces a dead leader, ends an elected term, lets an old sick ruler step down, or names the first leader.</summary>
        private static void LeaderUpkeep(SimWorld w, SimOptions o, CivState civ, Dictionary<string, string> deaths, double now, double years, RngStream rng)
        {
            var cfg = o.DynastyRules;
            if (!w.Leaders.TryGetValue(civ.Id, out var rec) || !w.People.TryGetValue(rec.PersonId, out var leader))
            {
                Succession.Choose(w, o, civ, null, "founding", Array.Empty<string>(), now);
                return;
            }

            if (!Alive(leader))
            {
                var causes = deaths.TryGetValue(leader.Id, out var death) ? new[] { death } : Array.Empty<string>();
                Succession.Choose(w, o, civ, leader, "death", causes, now);
                return;
            }

            if (rec.TermEnds != null && now >= rec.TermEnds)
            {
                Succession.Choose(w, o, civ, leader, "term", Array.Empty<string>(), now);
                return;
            }

            var rule = DynastyForms.RuleOf(civ, cfg);
            if (rule.IsHereditary() && Age(leader, now) >= cfg.AbdicationAge && leader.Health < cfg.AbdicationHealth
                && RulingHouse(w, civ.Id) is { } house
                && Succession.Heirs(w, civ, leader, house, true, now, cfg).Any()
                && rng.NextDouble() < 1 - Math.Exp(-cfg.AbdicationRate * years))
            {
                Succession.Choose(w, o, civ, leader, "abdication", Array.Empty<string>(), now);
            }
        }

        /// <summary>Marks a person dead and records it. The family tree keeps them.</summary>
        internal static CausalEvent Kill(SimWorld w, Person p, double now, string cause, IEnumerable<string> causeIds, Person? killer = null)
        {
            w.MarkDead(p, now);
            p.Active = false;
            var ev = new CausalEvent { Kind = "person.died", Time = now, RegionId = p.RegionId, SummaryKey = "person.died" };
            ev.PersonIds.Add(p.Id);
            ev.TopInputs.Add(new CausalInput { Name = "cause:" + cause, Contribution = 1 });
            if (killer != null)
            {
                ev.PersonIds.Add(killer.Id);
                ev.TopInputs.Add(new CausalInput { Name = "by:" + killer.Id, Contribution = 1 });
            }

            ev.CauseIds.AddRange(causeIds);
            w.Causality.AppendNew("person", ev);
            return ev;
        }

        /// <summary>True if the two may wed: alive, opposite sex, both free, of age, and no shared self, parent or grandparent.</summary>
        public static bool CanMarry(SimWorld w, Person a, Person b, double year, DynastyConfig cfg)
        {
            return CanMarry(w, a, new Kin(w, a), b, year, cfg);
        }

        private static bool CanMarry(SimWorld w, Person a, in Kin kinA, Person b, double year, DynastyConfig cfg)
        {
            if (a.Id == b.Id || a.IsFemale == b.IsFemale || !Alive(a) || !Alive(b) || !MarriageAge(a, year, cfg) || !MarriageAge(b, year, cfg)
                || !Free(w, a) || !Free(w, b))
            {
                return false;
            }

            return !kinA.Meets(new Kin(w, b));
        }

        private static bool Free(SimWorld w, Person p)
        {
            foreach (var id in p.SpouseIds)
            {
                if (w.People.TryGetValue(id, out var spouse) && Alive(spouse))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool MarriageAge(Person p, double year, DynastyConfig cfg)
        {
            var age = year - p.BirthYear;
            return p.IsFemale ? age >= cfg.WomanAgeMin && age <= cfg.WomanAgeMax : age >= cfg.ManAgeMin && age <= cfg.ManAgeMax;
        }

        /// <summary>The ids of a person, their parents and grandparents (null where unknown), without allocating.</summary>
        private readonly struct Kin
        {
            private readonly string _self;
            private readonly string? _f;
            private readonly string? _m;
            private readonly string? _ff;
            private readonly string? _fm;
            private readonly string? _mf;
            private readonly string? _mm;

            public Kin(SimWorld w, Person p)
            {
                _self = p.Id;
                _f = p.FatherId;
                _m = p.MotherId;
                _ff = _fm = _mf = _mm = null;
                if (_f != null && w.People.TryGetValue(_f, out var father))
                {
                    _ff = father.FatherId;
                    _fm = father.MotherId;
                }

                if (_m != null && w.People.TryGetValue(_m, out var mother))
                {
                    _mf = mother.FatherId;
                    _mm = mother.MotherId;
                }
            }

            public bool Meets(in Kin o)
            {
                return Has(_self, o) || Has(_f, o) || Has(_m, o) || Has(_ff, o) || Has(_fm, o) || Has(_mf, o) || Has(_mm, o);
            }

            private static bool Has(string? id, in Kin o)
            {
                return id != null && (id == o._self || id == o._f || id == o._m || id == o._ff || id == o._fm || id == o._mf || id == o._mm);
            }
        }

        private static void Marriages(SimWorld w, SimOptions o, CivState civ, List<Person> people, double now, double years, RngStream rng)
        {
            var cfg = o.DynastyRules;
            var rate = 1 - Math.Exp(-cfg.MarryRatePerYear * years);
            var existing = people.Count;
            for (var n = 0; n < existing; n++)
            {
                var p = people[n];
                if (!p.Active || !Alive(p) || !MarriageAge(p, now, cfg) || !Free(w, p) || rng.NextDouble() >= rate)
                {
                    continue;
                }

                var kin = new Kin(w, p);
                var partners = people.Where(q => q.Active && q.HouseId != null && q.HouseId != p.HouseId && CanMarry(w, p, kin, q, now, cfg)).ToList();
                Person partner;
                if (partners.Count > 0)
                {
                    partner = partners[rng.NextInt(partners.Count)];
                }
                else
                {
                    var gap = rng.NextDouble() * 8;
                    var age = p.IsFemale ? Age(p, now) + gap : Math.Min(cfg.WomanAgeMax, Math.Max(cfg.WomanAgeMin, Age(p, now) - gap));
                    partner = PersonFactory.Commoner(w, cfg, civ.Id, p.RegionId!, now - age, !p.IsFemale, rng, o);
                    people.Add(partner);
                }

                PersonFactory.Marry(w, p, partner);
                Married(w, cfg, civ, p, partner, now, Array.Empty<string>());
            }
        }

        internal static void Married(SimWorld w, DynastyConfig cfg, CivState civ, Person a, Person b, double now, IEnumerable<string> causeIds)
        {
            a.Fame = Clamp01(a.Fame + cfg.FameMarriage);
            b.Fame = Clamp01(b.Fame + cfg.FameMarriage);
            if (w.Houses.TryGetValue(a.HouseId ?? "", out var ha) && w.Houses.TryGetValue(b.HouseId ?? "", out var hb) && ha.Kind != hb.Kind)
            {
                civ.PoliticalSystem.Legitimacy = Clamp01(civ.PoliticalSystem.Legitimacy + cfg.NobleMarriageLegitimacy);
            }

            var ev = new CausalEvent { Kind = "person.married", Time = now, RegionId = a.RegionId, SummaryKey = "person.married" };
            ev.PersonIds.Add(a.Id);
            ev.PersonIds.Add(b.Id);
            ev.TopInputs.Add(new CausalInput { Name = TraitEngine.CivTag(civ.Id), Contribution = 1 });
            ev.CauseIds.AddRange(causeIds);
            w.Causality.AppendNew("person", ev);
        }

        private static void Births(SimWorld w, SimOptions o, CivState civ, List<Person> people, double now, double years, RngStream rng)
        {
            var cfg = o.DynastyRules;
            var rate = 1 - Math.Exp(-cfg.BirthRatePerYear * years);
            var existing = people.Count;
            for (var n = 0; n < existing; n++)
            {
                var mother = people[n];
                var age = Age(mother, now);
                if (!mother.IsFemale || !mother.Active || !Alive(mother) || age < cfg.WomanAgeMin || age > cfg.WomanAgeMax || mother.ChildIds.Count >= cfg.MaxChildren)
                {
                    continue;
                }

                Person? father = null;
                for (var k = mother.SpouseIds.Count - 1; k >= 0 && father == null; k--)
                {
                    var spouse = w.People[mother.SpouseIds[k]];
                    father = Alive(spouse) && spouse.Active ? spouse : null;
                }

                if (father == null || Age(father, now) > 70 || rng.NextDouble() >= rate)
                {
                    continue;
                }

                var child = PersonFactory.Child(w, cfg, mother, father, now, rng, o);
                people.Add(child);
                var ev = new CausalEvent { Kind = "person.born", Time = now, RegionId = child.RegionId, SummaryKey = "person.born" };
                ev.PersonIds.Add(child.Id);
                ev.TopInputs.Add(new CausalInput { Name = TraitEngine.CivTag(civ.Id), Contribution = 1 });
                w.Causality.AppendNew("person", ev);
            }
        }

        /// <summary>
        /// The first <c>cap</c> people of <paramref name="priority"/> are active; every other living person of the civ only lives in the family tree.
        /// Office holders and real people stay active on top of the cap.
        /// </summary>
        internal static void ActiveSet(SimWorld w, CivState civ, IReadOnlyList<Person> priority, List<Person> people, DynastyConfig cfg)
        {
            var cap = cfg.ActiveCap(civ.Stage);
            foreach (var p in people)
            {
                if (Alive(p) && p.CivId == civ.Id)
                {
                    p.Active = p.HistoricalId != null;
                }
            }

            for (var i = 0; i < priority.Count; i++)
            {
                priority[i].Active = i < cap || priority[i].HistoricalId != null;
            }

            if (w.Offices.TryGetValue(civ.Id, out var seats))
            {
                foreach (var ids in seats.Values)
                {
                    foreach (var id in ids)
                    {
                        var holder = w.People[id];
                        if (Alive(holder))
                        {
                            holder.Active = true;
                        }
                    }
                }
            }
        }

        /// <summary>Highest standing first: a person counts as high as their best living spouse; ties by id.</summary>
        internal static List<Person> ByStanding(SimWorld w, List<Person> people)
        {
            int Standing(Person p)
            {
                var best = PersonFactory.Rank(w, p);
                foreach (var id in p.SpouseIds)
                {
                    if (w.People.TryGetValue(id, out var s) && Alive(s))
                    {
                        best = Math.Max(best, PersonFactory.Rank(w, s));
                    }
                }

                return best;
            }

            return people.Where(Alive).OrderByDescending(Standing).ThenBy(p => p.Id, StringComparer.Ordinal).ToList();
        }

        /// <summary>People dead for a century keep only name, family, house and years.</summary>
        private static void Strip(SimWorld w, SimOptions o, double now, double years)
        {
            var cfg = o.DynastyRules;
            if (Math.Floor(now / cfg.StripEveryYears) == Math.Floor((now - years) / cfg.StripEveryYears))
            {
                return;
            }

            var cutoff = now - cfg.StripAfterYears;
            while (w.Dead.Count > 0 && w.Dead.Min.Year <= cutoff)
            {
                var entry = w.Dead.Min;
                w.Dead.Remove(entry);
                var p = w.People[entry.Id];
                if (p.DeathYear == entry.Year && p.Traits.Length > 0)
                {
                    p.Traits = Array.Empty<double>();
                    p.Abilities = new PersonAbilities();
                    p.Health = 1;
                    p.Fame = 0;
                    p.Ambition = 0.5;
                    p.Special = null;
                    p.Leanings = Array.Empty<double>();
                    p.Active = false;
                }
            }
        }
    }
}
