using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Dynasties;
using Earth.Core.Rng;
using Earth.Core.Sim;
using Earth.Core.World;
using static Earth.Core.Dynasties.PersonFactory;

namespace Earth.Core.Offices
{
    /// <summary>Who holds the offices of each civ: holders leave (death, age, a new ruler) and empty seats are filled by the best fit (§6-2).</summary>
    public static class OfficeEngine
    {
        public static readonly OfficeConfig Fixed = new OfficeConfig();

        /// <summary>Once a year: holders leave, then empty seats are filled.</summary>
        public static void Yearly(SimWorld w, SimOptions o, CivState civ, List<Person> people, double now, RngStream rng)
        {
            var rules = o.OfficeRules;
            var leaderId = w.Leaders.TryGetValue(civ.Id, out var rec) ? rec.PersonId : null;
            if (w.Offices.TryGetValue(civ.Id, out var seats))
            {
                foreach (var office in seats.Keys.ToList())
                {
                    var holders = seats[office];
                    var count = Offices.Seats(office, civ.Stage);
                    for (var i = holders.Count - 1; i >= 0; i--)
                    {
                        var p = w.People[holders[i]];
                        var cause = !Alive(p) ? "death"
                            : p.Id == leaderId ? "became_ruler"
                            : p.CivId != civ.Id || i >= count ? "replaced"
                            : Age(p, now) >= rules.RetireAge && rng.NextDouble() < rules.RetireRatePerYear ? "retire"
                            : null;
                        if (cause != null)
                        {
                            Leave(w, civ.Id, office, p, cause, now);
                        }
                    }
                }
            }

            Fill(w, o.DynastyRules, rules, civ, people, "vacancy", now, rng, o, Array.Empty<string>());
        }

        /// <summary>The office the person holds, or null.</summary>
        public static string? OfficeOf(SimWorld w, Person p)
        {
            foreach (var seats in w.Offices.Values)
            {
                foreach (var kv in seats)
                {
                    if (kv.Value.Contains(p.Id))
                    {
                        return kv.Key;
                    }
                }
            }

            return null;
        }

        /// <summary>The holders of an office in the order they were seated.</summary>
        public static IReadOnlyList<Person> Holders(SimWorld w, string civId, string office)
        {
            return w.Offices.TryGetValue(civId, out var seats) && seats.TryGetValue(office, out var ids)
                ? ids.Select(id => w.People[id]).ToList()
                : new List<Person>();
        }

        /// <summary>The person leaves their office, if they hold one.</summary>
        public static void Vacate(SimWorld w, Person p, string cause, double now)
        {
            foreach (var civ in w.Offices)
            {
                foreach (var kv in civ.Value)
                {
                    if (kv.Value.Contains(p.Id))
                    {
                        Leave(w, civ.Key, kv.Key, p, cause, now);
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// A new ruler was installed: they leave their own office; after a coup every living holder outside the new ruler's house is replaced,
        /// otherwise each living holder is replaced by chance. The seats are filled again at once, never with the people just replaced.
        /// </summary>
        internal static void OnNewRuler(SimWorld w, DynastyConfig cfg, CivState civ, Person ruler, Person? previous, string cause, double now)
        {
            Vacate(w, ruler, "became_ruler", now);
            if (previous == null || !w.Offices.TryGetValue(civ.Id, out var seats))
            {
                return;
            }

            var coup = cause == "coup";
            var rng = w.Rng.Get("office:" + civ.Id);
            var replaced = new List<string>();
            foreach (var office in seats.Keys.ToList())
            {
                foreach (var id in seats[office].ToList())
                {
                    var p = w.People[id];
                    if (Alive(p) && (coup ? p.HouseId == null || p.HouseId != ruler.HouseId : rng.NextDouble() < Fixed.ReshuffleOnSuccession))
                    {
                        Leave(w, civ.Id, office, p, coup ? "coup" : "replaced", now);
                        replaced.Add(id);
                    }
                }
            }

            Fill(w, cfg, Fixed, civ, DynastyEngine.Roster(w, civ.Id), coup ? "coup" : "reshuffle", now, rng, null, replaced);
        }

        /// <summary>Dead holders leave first; then every empty seat gets the best living candidate who is not seated and not <paramref name="barred"/>.</summary>
        private static void Fill(SimWorld w, DynastyConfig cfg, OfficeConfig rules, CivState civ, List<Person> people, string cause, double now, RngStream rng, SimOptions? o,
            IEnumerable<string> barred)
        {
            if (w.Offices.TryGetValue(civ.Id, out var own))
            {
                foreach (var kv in own.ToList())
                {
                    foreach (var id in kv.Value.ToList())
                    {
                        if (!Alive(w.People[id]))
                        {
                            Leave(w, civ.Id, kv.Key, w.People[id], "death", now);
                        }
                    }
                }
            }

            var leaderId = w.Leaders.TryGetValue(civ.Id, out var rec) ? rec.PersonId : null;
            var seated = new HashSet<string>(barred, StringComparer.Ordinal);
            foreach (var seats in w.Offices.Values)
            {
                foreach (var ids in seats.Values)
                {
                    seated.UnionWith(ids);
                }
            }

            foreach (var office in Offices.Appointed)
            {
                for (var n = Holders(w, civ.Id, office).Count; n < Offices.Seats(office, civ.Stage); n++)
                {
                    Person? best = null;
                    var bestScore = double.MinValue;
                    foreach (var p in people)
                    {
                        if (!Alive(p) || p.CivId != civ.Id || p.Id == leaderId || seated.Contains(p.Id) || Age(p, now) < cfg.MinorAge || Age(p, now) >= rules.RetireAge)
                        {
                            continue;
                        }

                        var score = Score(w, cfg, office, p, now) + 0.1 * rng.NextDouble();
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = p;
                        }
                    }

                    if (best == null)
                    {
                        var capital = DynastyEngine.CapitalOf(w, civ.Id);
                        if (capital == null)
                        {
                            return;
                        }

                        best = PersonFactory.Commoner(w, cfg, civ.Id, capital, now - (25 + rng.NextDouble() * 25), rng.NextDouble() < 0.5, rng, o);
                        people.Add(best);
                    }

                    seated.Add(best.Id);
                    Appoint(w, civ.Id, office, best, cause, now);
                }
            }
        }

        /// <summary>Fit for the office (ability of the office, adult in full) plus a little fame and house standing.</summary>
        private static double Score(SimWorld w, DynastyConfig cfg, string office, Person p, double now)
        {
            var a = p.Abilities;
            var raw = office == Offices.General ? a.Military
                : office == Offices.Chancellor ? (a.Administration + a.Diplomacy) / 2
                : office == Offices.Treasurer ? a.Administration
                : office == Offices.Scholar ? a.Learning
                : DynastyEffects.Trait(p, 2);
            var house = p.HouseId != null && w.Houses.TryGetValue(p.HouseId, out var h) ? (h.Kind == HouseKind.Ruling ? 0.1 : 0.05) : 0;
            return EffectiveAbility(p, raw, now, cfg) + 0.2 * p.Fame + house;
        }

        private static void Appoint(SimWorld w, string civId, string office, Person p, string cause, double now)
        {
            if (!w.Offices.TryGetValue(civId, out var seats))
            {
                seats = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
                w.Offices[civId] = seats;
            }

            if (!seats.TryGetValue(office, out var ids))
            {
                ids = new List<string>();
                seats[office] = ids;
            }

            ids.Add(p.Id);
            Record(w, "office.appointed", civId, office, p, cause, now);
        }

        private static void Leave(SimWorld w, string civId, string office, Person p, string cause, double now)
        {
            var seats = w.Offices[civId];
            var ids = seats[office];
            ids.Remove(p.Id);
            if (ids.Count == 0)
            {
                seats.Remove(office);
                if (seats.Count == 0)
                {
                    w.Offices.Remove(civId);
                }
            }

            Record(w, "office.left", civId, office, p, cause, now);
        }

        private static void Record(SimWorld w, string kind, string civId, string office, Person p, string cause, double now)
        {
            var ev = new CausalEvent { Kind = kind, Time = now, RegionId = p.RegionId, SummaryKey = kind };
            ev.PersonIds.Add(p.Id);
            ev.TopInputs.Add(new CausalInput { Name = "office:" + office, Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = "cause:" + cause, Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = TraitEngine.CivTag(civId), Contribution = 1 });
            w.Causality.AppendNew("office", ev);
        }
    }
}
