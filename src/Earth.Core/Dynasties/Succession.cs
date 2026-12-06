using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.Interventions;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Rng;
using Earth.Core.Sim;
using Earth.Core.World;
using static Earth.Core.Dynasties.DynastyEffects;
using static Earth.Core.Dynasties.PersonFactory;

namespace Earth.Core.Dynasties
{
    /// <summary>Who leads next: heirs by blood, a random election, or an appointment, by the civ's political form.</summary>
    public static class Succession
    {
        public static long DbgTR, DbgTN, DbgTS, DbgCR, DbgCN, DbgKids, DbgVisit, DbgGen, DbgStop, DbgEnd, DbgYield, DbgStartDead;
        public static string Dbg() { var f=(double)System.Diagnostics.Stopwatch.Frequency; return $"dbg ruling={DbgTR/f:F1}s/{DbgCR} noble={DbgTN/f:F1}s/{DbgCN} scan={DbgTS/f:F1} kids={DbgKids} visit={DbgVisit} gen={DbgGen} stop={DbgStop} rootEnd={DbgEnd} yield={DbgYield} startNotLiving={DbgStartDead}"; }
        /// <summary>
        /// Living heirs of a house in order (same civ only). Sons before daughters, the elder first; each child's own line
        /// is taken before the next child; then the brothers and sisters (and their lines), then those of the parents' and grandparents' generations.
        /// </summary>
        public static IReadOnlyList<Person> Order(SimWorld w, CivState civ, Person? leader, House house, bool adultsOnly, double now, DynastyConfig cfg)
        {
            return Heirs(w, civ, leader, house, adultsOnly, now, cfg).ToList();
        }

        /// <summary>
        /// The same order as <see cref="Order"/>, produced one heir at a time (so "the first ten" does not walk the whole family).
        /// With <paramref name="lines"/>, branches with nobody alive are skipped (they yield no heir, so the order is the same).
        /// </summary>
        internal static IEnumerable<Person> Heirs(SimWorld w, CivState civ, Person? leader, House house, bool adultsOnly, double now, DynastyConfig cfg,
            LivingLines? lines = null)
        {
            var start = leader ?? (w.People.TryGetValue(house.FounderId, out var founder) ? founder : null);
            if (start == null)
            {
                yield break;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal) { start.Id };

            // Depth first: each child, then that child's own line. A stack instead of nested iterators, so a deep line costs no more per heir;
            // with lines, a run of dead people each with one living line below is jumped (LivingLines.Through).
            IEnumerable<Person> Visit(Person p)
            {
                var kids = new List<List<Person>> { Kids(w, p, lines) };
                var next = new List<int> { 0 };
                while (kids.Count > 0)
                {
                    var top = kids.Count - 1;
                    if (next[top] == kids[top].Count)
                    {
                        kids.RemoveAt(top);
                        next.RemoveAt(top);
                        continue;
                    }

                    var c = kids[top][next[top]++];
                    if (lines != null)
                    {
                        c = lines.Through(c, KidComparison);
                    }
                    DbgVisit++;

                    if (!seen.Add(c.Id))
                    {
                        continue;
                    }

                    if (Alive(c) && c.CivId == civ.Id && (!adultsOnly || Age(c, now) >= cfg.MinorAge))
                    {
                        DbgYield++; yield return c;
                    }

                    kids.Add(Kids(w, c, lines));
                    next.Add(0);
                }
            }

            foreach (var p in Visit(start))
            {
                yield return p;
            }

            // When the start is alive (or has a living line), the climb can stop once the generation below yields nothing again and every
            // remaining ancestor is dead with that one living line below it (LivingLines.Quiet): the rest of the walk would find nobody new.
            var startLives = lines != null && lines.TryGet(start.Id, out _);
            if (lines != null && !startLives) DbgStartDead++;
            var below = new List<Person> { start };
            var generation = Parents(w, below, lines);
            while (generation.Count > 0)
            {
                if (startLives && below.All(p => !Alive(p) || seen.Contains(p.Id)) && generation.All(a => lines!.Quiet(w, a)))
                {
                    DbgStop++; yield break;
                }

                below = generation; DbgGen++;
                foreach (var ancestor in generation)
                {
                    foreach (var p in Visit(ancestor))
                    {
                        yield return p;
                    }
                }

                generation = Parents(w, generation, lines);
            }
            DbgEnd++;
        }

        /// <summary>A person's children, sons first, the elder first. With <paramref name="lines"/>, only those in it.</summary>
        private static List<Person> Kids(SimWorld w, Person p, LivingLines? lines = null)
        {
            DbgKids++;
            if (lines != null)
            {
                return lines.Kids(p, KidComparison);
            }

            var kids = new List<Person>(p.ChildIds.Count);
            foreach (var id in p.ChildIds)
            {
                if (w.People.TryGetValue(id, out var c))
                {
                    kids.Add(c);
                }
            }

            if (kids.Count > 1)
            {
                kids.Sort(KidOrder);
            }

            return kids;
        }

        private static readonly Comparison<Person> KidComparison = KidOrder;

        private static int KidOrder(Person a, Person b)
        {
            var bySex = (a.IsFemale ? 1 : 0).CompareTo(b.IsFemale ? 1 : 0);
            if (bySex != 0)
            {
                return bySex;
            }

            var byBirth = a.BirthYear.CompareTo(b.BirthYear);
            return byBirth != 0 ? byBirth : string.CompareOrdinal(a.Id, b.Id);
        }

        private static List<Person> Parents(SimWorld w, List<Person> people, LivingLines? lines = null)
        {
            var parents = new List<Person>();
            foreach (var p in people)
            {
                foreach (var id in new[] { p.FatherId, p.MotherId })
                {
                    Person? parent = null;
                    if (id != null && (lines != null && lines.TryGet(id, out parent) || w.People.TryGetValue(id, out parent)) && parents.All(x => x.Id != id))
                    {
                        parents.Add(parent);
                    }
                }
            }

            return parents;
        }

        /// <summary>Picks and installs the next leader of a civ. Returns null (and removes the leader record) when nobody can lead.</summary>
        public static Person? Choose(SimWorld w, SimOptions o, CivState civ, Person? previous, string cause, string[] causeIds, double now)
        {
            var cfg = o.DynastyRules;
            var rng = w.Rng.Get("succession:" + civ.Id);
            var rule = DynastyForms.RuleOf(civ, cfg);
            var crisis = false;
            Person? pick;
            switch (rule)
            {
                case SuccessionRule.Hereditary:
                case SuccessionRule.HereditaryAdult:
                    pick = PickHereditary(w, o, civ, previous, rule == SuccessionRule.HereditaryAdult, now, rng, out crisis);
                    break;
                case SuccessionRule.Elective:
                case SuccessionRule.ElitesOnlyElective:
                    pick = PickElected(w, o, civ, rule == SuccessionRule.ElitesOnlyElective, now, rng);
                    break;
                default:
                    pick = PickAppointed(w, o, civ, previous, now, rng);
                    break;
            }

            if (pick == null)
            {
                w.Leaders.Remove(civ.Id);
                return null;
            }

            Install(w, cfg, civ, pick, previous, rule.ToString(), rule.IsElective(), rule.IsHereditary() && !crisis, cause, causeIds, now, rng);
            return pick;
        }

        private static Person? PickHereditary(SimWorld w, SimOptions o, CivState civ, Person? previous, bool adultsOnly, double now, RngStream rng, out bool crisis)
        {
            crisis = false;
            var cfg = o.DynastyRules;
            var house = DynastyEngine.RulingHouse(w, civ.Id);
            if (house == null)
            {
                return null;
            }

            var heir = Heirs(w, civ, previous, house, adultsOnly, now, cfg).FirstOrDefault();
            if (heir != null)
            {
                return heir;
            }

            crisis = true;
            return Extinct(w, o, civ, house, now, rng);
        }

        /// <summary>The dynasty has no heir: the noble house most married into it takes over (random if none), or a new house is founded.</summary>
        private static Person? Extinct(SimWorld w, SimOptions o, CivState civ, House old, double now, RngStream rng)
        {
            var cfg = o.DynastyRules;
            old.EndedYear = now;
            var ev = new CausalEvent { Kind = "house.extinct", Time = now, RegionId = DynastyEngine.CapitalOf(w, civ.Id), SummaryKey = "house.extinct" };
            ev.PersonIds.Add(old.FounderId);
            ev.TopInputs.Add(new CausalInput { Name = TraitEngine.CivTag(civ.Id), Contribution = 1 });
            w.Causality.AppendNew("house", ev);

            var candidates = w.Houses.Values.Where(h => h.CivId == civ.Id && h.Kind == HouseKind.Noble && h.EndedYear == null && Head(w, h, now, cfg) != null)
                .Select(h => (house: h, marriages: Marriages(w, h, old))).ToList();
            Person? head;
            if (candidates.Count > 0)
            {
                var best = candidates.Max(c => c.marriages);
                var top = candidates.Where(c => c.marriages == best).Select(c => c.house).ToList();
                var chosen = best > 0 ? top[0] : top[rng.NextInt(top.Count)];
                chosen.Kind = HouseKind.Ruling;
                head = Head(w, chosen, now, cfg);
            }
            else
            {
                var capital = DynastyEngine.CapitalOf(w, civ.Id);
                head = capital == null ? null : DynastyEngine.CreateHouse(w, o, civ, HouseKind.Ruling, capital, now, rng);
            }

            civ.PoliticalSystem.Legitimacy = PersonFactory.Clamp01(civ.PoliticalSystem.Legitimacy - cfg.ExtinctLegitimacy);
            var pressures = w.Regions.Values.Where(r => r.OwnerCivId == civ.Id)
                .Select(r => new Pressure { Variable = CoreVariable.Unrest, RegionId = r.Id, Delta = cfg.ExtinctUnrest }).ToList();
            Engine.PressureApplier.Apply(w, pressures, o.Layers);
            return head;
        }

        internal static int Marriages(SimWorld w, House noble, House old)
        {
            var count = 0;
            foreach (var p in w.People.Values)
            {
                if (p.HouseId == noble.Id && p.SpouseIds.Any(id => w.People.TryGetValue(id, out var s) && s.HouseId == old.Id))
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>The living adult of a house to lead it: a man before a woman, the older first.</summary>
        internal static Person? Head(SimWorld w, House h, double now, DynastyConfig cfg)
        {
            return Lead(w.Living.Values.Where(p => p.HouseId == h.Id), now, cfg);
        }

        private static Person? Lead(IEnumerable<Person> members, double now, DynastyConfig cfg)
        {
            return members.Where(p => Age(p, now) >= cfg.MinorAge)
                .OrderBy(p => p.IsFemale ? 1 : 0).ThenBy(p => p.BirthYear).ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();
        }

        private static Person? PickElected(SimWorld w, SimOptions o, CivState civ, bool elitesOnly, double now, RngStream rng)
        {
            var cfg = o.DynastyRules;
            var fameMin = civ.Stage >= CivStage.Modern ? cfg.ElectionFameModern : cfg.ElectionFameEarly;
            bool InHouse(Person p) => p.HouseId != null && w.Houses.TryGetValue(p.HouseId, out var h) && h.EndedYear == null;
            var adults = w.Living.Values.Where(p => p.CivId == civ.Id && Age(p, now) >= cfg.ElectionAge && (!elitesOnly || InHouse(p))).ToList();
            var pool = adults.Where(p => p.Ambition >= cfg.ElectionAmbition && (p.Fame >= fameMin || (o.Bonds && Bonds.Specials.Is(p, Bonds.Specials.Charismatic)))).ToList();
            var own = Factions.FactionEngine.On(o) ? Wars.WarEngine.RegionsOf(w, civ.Id) : Array.Empty<string>();
            var winner = Factions.FactionEngine.On(o) ? Factions.FactionEngine.ElectionWinner(w, o, civ, own) : null;
            if (winner != null)
            {
                var inWinner = new HashSet<string>(winner.Members, StringComparer.Ordinal);
                var members = adults.Where(p => inWinner.Contains(p.Id)).ToList();
                if (members.Count > 0)
                {
                    var candidates = pool.Where(p => inWinner.Contains(p.Id)).ToList();
                    adults = members;
                    pool = candidates.Count > 0 ? candidates : members;
                }
                else
                {
                    winner = null;
                }
            }

            var elected = PickFrom(w, cfg, civ, elitesOnly, pool, adults, fameMin, now, rng);
            if (winner != null && elected != null)
            {
                if (!winner.Members.Contains(elected.Id))
                {
                    winner.Members.Add(elected.Id);
                    winner.Members.Sort(StringComparer.Ordinal);
                }

                Factions.FactionEngine.RecordElection(w, civ, own, winner);
            }

            return elected;
        }

        private static Person? PickFrom(SimWorld w, DynastyConfig cfg, CivState civ, bool elitesOnly, List<Person> pool, List<Person> adults, double fameMin, double now, RngStream rng)
        {
            if (elitesOnly)
            {
                var list = pool.Count > 0 ? pool : adults;
                return list.Count == 0 ? null : list[rng.NextInt(list.Count)];
            }

            var pick = rng.NextInt(pool.Count + cfg.ElectionVirtualSlots);
            if (pick < pool.Count)
            {
                return pool[pick];
            }

            var capital = DynastyEngine.CapitalOf(w, civ.Id);
            if (capital == null)
            {
                return null;
            }

            var elite = PersonFactory.Commoner(w, cfg, civ.Id, capital, now - (cfg.ElectionAge + rng.NextDouble() * 25), rng.NextDouble() < 0.5, rng);
            elite.Ambition = cfg.ElectionAmbition + rng.NextDouble() * (1 - cfg.ElectionAmbition);
            elite.Fame = fameMin + rng.NextDouble() * 0.4;
            return elite;
        }

        private static Person? PickAppointed(SimWorld w, SimOptions o, CivState civ, Person? previous, double now, RngStream rng)
        {
            var cfg = o.DynastyRules;
            var form = civ.PoliticalSystem.Form;
            var children = previous == null ? new List<Person>() : Kids(w, previous);
            var sons = children.Where(c => !c.IsFemale && Alive(c) && c.CivId == civ.Id && Age(c, now) >= cfg.MinorAge).ToList();
            var dynastic = form == "dictatorship" || form == "one_party";
            if (dynastic && sons.Count > 0 && rng.NextDouble() < cfg.DictatorSonShare)
            {
                return sons[0];
            }

            var childIds = new HashSet<string>(children.Select(c => c.Id), StringComparer.Ordinal);
            var pool = w.Living.Values
                .Where(p => p.CivId == civ.Id && Age(p, now) >= cfg.MinorAge && p.Id != previous?.Id && !(dynastic && childIds.Contains(p.Id))).ToList();
            if (pool.Count == 0)
            {
                return dynastic && sons.Count > 0 ? sons[0] : null;
            }

            double Weight(Person p)
            {
                var weight = p.Ambition * (p.Fame + 0.1) * Bonds.BondEffects.AppointedWeight(w, o, previous, p);
                if (form == "theocracy")
                {
                    weight *= 0.1 + Trait(p, 2) * cfg.TheocracyFaith;
                }
                else if (form == "technocracy")
                {
                    weight *= 0.1 + PersonFactory.EffectiveAbility(p, p.Abilities.Learning, now, cfg);
                }

                return weight;
            }

            var weights = pool.Select(Weight).ToList();
            var total = weights.Sum();
            if (total <= 0)
            {
                return pool[rng.NextInt(pool.Count)];
            }

            var r = rng.NextDouble() * total;
            for (var i = 0; i < pool.Count; i++)
            {
                r -= weights[i];
                if (r < 0)
                {
                    return pool[i];
                }
            }

            return pool[pool.Count - 1];
        }

        /// <summary>Makes <paramref name="chosen"/> the leader and records it. <paramref name="penalize"/>: a hereditary heir who is a minor or not the old leader's child costs legitimacy.</summary>
        internal static void Install(SimWorld w, DynastyConfig cfg, CivState civ, Person chosen, Person? previous, string rule, bool elective, bool penalize, string cause,
            string[] causeIds, double now, RngStream rng)
        {
            if (!chosen.Active)
            {
                chosen.Active = true;
                Reactivate(w, cfg, civ, chosen, now, rng);
            }

            w.Leaders[civ.Id] = new LeaderRecord { CivId = civ.Id, PersonId = chosen.Id, Since = now, TermEnds = elective ? now + cfg.TermYears : (double?)null };
            if (penalize && previous != null)
            {
                var p = civ.PoliticalSystem;
                if (Age(chosen, now) < cfg.MinorAge)
                {
                    p.Legitimacy = PersonFactory.Clamp01(p.Legitimacy - cfg.MinorLegitimacy);
                }

                if (chosen.FatherId != previous.Id && chosen.MotherId != previous.Id)
                {
                    p.Legitimacy = PersonFactory.Clamp01(p.Legitimacy - cfg.NotChildLegitimacy);
                }
            }

            var ev = new CausalEvent { Kind = "civ.succession", Time = now, RegionId = chosen.RegionId, SummaryKey = "civ.succession" };
            if (previous != null)
            {
                ev.PersonIds.Add(previous.Id);
                ev.TopInputs.Add(new CausalInput { Name = "from:" + previous.Id, Contribution = 1 });
            }

            ev.PersonIds.Add(chosen.Id);
            ev.TopInputs.Add(new CausalInput { Name = "rule:" + rule, Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = "to:" + chosen.Id, Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = "cause:" + cause, Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = TraitEngine.CivTag(civ.Id), Contribution = 1 });
            ev.CauseIds.AddRange(causeIds);
            w.Causality.AppendNew("succession", ev);
            Offices.OfficeEngine.OnNewRuler(w, cfg, civ, chosen, previous, cause, now);
        }

        /// <summary>A person called up from the family tree gets the life they would have had: a spouse and up to three children.</summary>
        private static void Reactivate(SimWorld w, DynastyConfig cfg, CivState civ, Person p, double now, RngStream rng)
        {
            var age = Age(p, now);
            if (age < cfg.RetroMinAge || p.SpouseIds.Count > 0 || p.RegionId == null)
            {
                return;
            }

            var gap = rng.NextDouble() * 8;
            var spouseAge = p.IsFemale ? Math.Min(cfg.ManAgeMax, age + gap) : Math.Max(18, Math.Min(40, age - gap));
            var spouse = PersonFactory.Commoner(w, cfg, civ.Id, p.RegionId, now - spouseAge, !p.IsFemale, rng);
            PersonFactory.Marry(w, p, spouse);

            var mother = p.IsFemale ? p : spouse;
            var father = p.IsFemale ? spouse : p;
            var motherAge = Age(mother, now);
            if (motherAge > cfg.WomanAgeMax)
            {
                return;
            }

            var fatherAge = Age(father, now);
            var earliest = Math.Max(0, fatherAge - 70);
            var latest = Math.Min(motherAge, fatherAge) - cfg.WomanAgeMin;
            var children = rng.NextInt(cfg.RetroChildrenMax + 1);
            for (var i = 0; i < children && earliest <= latest; i++)
            {
                PersonFactory.Child(w, cfg, mother, father, now - (earliest + (latest - earliest) * rng.NextDouble()), rng);
            }
        }

        /// <summary>
        /// Who stays active: the leader and family, the heirs of the ruling house and of each noble house with their families,
        /// then everyone else by standing. The cap cuts from the back.
        /// </summary>
        internal static List<Person> Priority(SimWorld w, SimOptions o, CivState civ, List<Person> people, double now, LivingLines? lines = null)
        {
            var cfg = o.DynastyRules;
            var list = new List<Person>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            void Add(Person? p)
            {
                if (p != null && Alive(p) && p.CivId == civ.Id && seen.Add(p.Id))
                {
                    list.Add(p);
                }
            }

            void AddFamily(Person p, bool onlyMinors)
            {
                foreach (var id in p.SpouseIds)
                {
                    Add(w.People.TryGetValue(id, out var s) ? s : null);
                }

                foreach (var c in Kids(w, p))
                {
                    if (!onlyMinors || Age(c, now) < cfg.MinorAge)
                    {
                        Add(c);
                    }
                }
            }

            var byHouse = new Dictionary<string, List<Person>>(StringComparer.Ordinal);
            foreach (var p in people)
            {
                if (Alive(p) && p.HouseId != null)
                {
                    if (!byHouse.TryGetValue(p.HouseId, out var members))
                    {
                        members = new List<Person>();
                        byHouse[p.HouseId] = members;
                    }

                    members.Add(p);
                }
            }

            Person? leader = w.Leaders.TryGetValue(civ.Id, out var rec) && w.People.TryGetValue(rec.PersonId, out var lp) ? lp : null;
            Add(leader);
            if (leader != null)
            {
                AddFamily(leader, false);
            }

            var rule = DynastyForms.RuleOf(civ, cfg);
            var hereditary = rule.IsHereditary();
            var ts0 = System.Diagnostics.Stopwatch.GetTimestamp();
            var houseList = w.Houses.Values.Where(h => h.CivId == civ.Id && h.EndedYear == null).ToList();
            DbgTS += System.Diagnostics.Stopwatch.GetTimestamp() - ts0;
            foreach (var house in houseList)
            {
                var th = System.Diagnostics.Stopwatch.GetTimestamp();
                if (house.Kind == HouseKind.Ruling)
                {
                    DbgCR++;
                    foreach (var heir in Heirs(w, civ, hereditary ? leader : null, house, false, now, cfg, lines).Take(cfg.RulingHeirsActive))
                    {
                        Add(heir);
                        AddFamily(heir, true);
                    }
                    DbgTR += System.Diagnostics.Stopwatch.GetTimestamp() - th;
                }
                else
                {
                    DbgCN++;
                    var head = byHouse.TryGetValue(house.Id, out var found) ? Lead(found, now, cfg) : null;
                    Add(head);
                    if (head != null)
                    {
                        AddFamily(head, false);
                        foreach (var heir in Heirs(w, civ, head, house, false, now, cfg, lines).Take(cfg.NobleHeirsActive))
                        {
                            Add(heir);
                        }
                    }
                    DbgTN += System.Diagnostics.Stopwatch.GetTimestamp() - th;
                }
            }

            var cap = cfg.ActiveCap(civ.Stage);
            if (list.Count < cap)
            {
                foreach (var p in DynastyEngine.ByStanding(w, people))
                {
                    Add(p);
                    if (list.Count >= cap)
                    {
                        break;
                    }
                }
            }

            return list;
        }
    }
}
