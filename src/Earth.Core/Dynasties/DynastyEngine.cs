using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Rng;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;
using static Earth.Core.Dynasties.PersonFactory;

namespace Earth.Core.Dynasties
{
    /// <summary>Houses, people and leaders of the civs (plan 4f-3c). Rules only touch civs with a political form.</summary>
    public static partial class DynastyEngine
    {
        /// <summary>Bench-only profiling: when true, ticks spent per stage pile up in <see cref="ProfileTicks"/> (see ProfileNames).</summary>
        public static bool Profile;
        public static readonly string[] ProfileNames = { "Tick", "EnsureHouses", "Life", "Violence", "LeaderUpkeep", "Marriages", "Births", "ActiveSet", "DiplomaticMarriages", "Strip", "NameUnnamed", "Lines", "ActiveSet.Priority" };
        public static readonly long[] ProfileTicks = new long[13];

        private static long Lap(int slot, long since)
        {
            var t = System.Diagnostics.Stopwatch.GetTimestamp();
            ProfileTicks[slot] += t - since;
            return t;
        }

        /// <summary>Runs after the world tick. The years pile up and are played in batches of <see cref="DynastyConfig.StepYears"/>.</summary>
        public static void Tick(SimWorld world, SimOptions options, double years)
        {
            if (years <= 0)
            {
                return;
            }


            var t0 = Profile ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            var cfg = options.DynastyRules;
            var now = world.Year - years - world.DynastyCursorYears;
            world.DynastyCursorYears += years;
            while (world.DynastyCursorYears >= cfg.StepYears)
            {
                world.DynastyCursorYears -= cfg.StepYears;
                now += cfg.StepYears;
                Step(world, options, Math.Min(now, world.Year), cfg.StepYears);
            }

            if (Profile) { Lap(0, t0); }
        }

        internal static void Step(SimWorld world, SimOptions options, double now, double years)
        {
            var cfg = options.DynastyRules;
            var owners = new OwnerIndex(world);
            var t = Profile ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            var ruled = new HashSet<string>(StringComparer.Ordinal);
            var nobles = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var h in world.Houses.Values)
            {
                if (h.EndedYear == null && h.Kind == HouseKind.Ruling)
                {
                    ruled.Add(h.CivId);
                }
                else if (h.EndedYear == null && h.Kind == HouseKind.Noble)
                {
                    nobles[h.CivId] = nobles.TryGetValue(h.CivId, out var n) ? n + 1 : 1;
                }
            }

            foreach (var civ in world.Civs.Values)
            {
                if (TraitEngine.Has(civ))
                {
                    EnsureHouses(world, options, civ, owners.RegionsOf(civ.Id), now, ruled.Contains(civ.Id), nobles.TryGetValue(civ.Id, out var n) ? n : 0);
                }
            }

            if (Profile) { t = Lap(1, t); }

            var yearly = Math.Floor(now) != Math.Floor(now - years);
            var lines = yearly ? LivingLines.For(world, now) : null;
            if (Profile) { t = Lap(11, t); }
            var groups = GroupLiving(world);
            foreach (var civ in world.Civs.Values)
            {
                if (!TraitEngine.Has(civ) || !groups.TryGetValue(civ.Id, out var people))
                {
                    continue;
                }

                var rng = world.Rng.Get("life:" + civ.Id);
                if (Profile) { t = System.Diagnostics.Stopwatch.GetTimestamp(); }
                var deaths = Life(world, options, civ, people, now, years, rng);
                if (Profile) { t = Lap(2, t); }
                if (owners.RegionsOf(civ.Id).Count == 0)
                {
                    foreach (var p in people)
                    {
                        p.Active = false;
                    }

                    world.Leaders.Remove(civ.Id);
                    continue;
                }

                Violence(world, options, civ, owners.RegionsOf(civ.Id), people, deaths, now, years, rng);
                if (Profile) { t = Lap(3, t); }
                var counter = world.PersonCounter;
                LeaderUpkeep(world, options, civ, deaths, now, years, rng);
                if (Profile) { t = Lap(4, t); }
                if (world.PersonCounter != counter)
                {
                    people = Roster(world, civ.Id);
                }

                Marriages(world, options, civ, people, now, years, rng);
                if (Profile) { t = Lap(5, t); }
                Births(world, options, civ, people, now, years, rng);
                if (Profile) { t = Lap(6, t); }
                if (yearly)
                {
                    if (options.Offices)
                    {
                        Offices.OfficeEngine.Yearly(world, options, civ, people, now, world.Rng.Get("office:" + civ.Id));
                    }

                    var t7 = Profile ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                    var priority = Succession.Priority(world, options, civ, people, now, lines!.Refresh(world));
                    if (Profile) { Lap(12, t7); }
                    ActiveSet(world, civ, priority, people, cfg);
                    if (options.Bonds)
                    {
                        Bonds.Specials.AssignAll(world, options.BondRules, people);
                        Bonds.BondEngine.Meetings(world, options, civ, people, now, world.Rng.Get("bonds:" + civ.Id));
                    }

                    if (Profile) { t = Lap(7, t); }
                }
            }

            if (yearly && options.Bonds)
            {
                Bonds.BondEngine.Prune(world, options.BondRules);
            }

            if (Profile) { t = System.Diagnostics.Stopwatch.GetTimestamp(); }
            DiplomaticMarriages(world, options, now, years, lines);
            if (Profile) { t = Lap(8, t); }
            Strip(world, options, now, years);
            if (Profile) { t = Lap(9, t); }
            NameUnnamed(world, options);
            if (Profile) { Lap(10, t); }
        }

        /// <summary>People made where no options were at hand (coups, retro spouses, interventions) get their names here; the name depends only on the person.</summary>
        private static void NameUnnamed(SimWorld w, SimOptions o)
        {
            if (o.Namer == null)
            {
                return;
            }

            foreach (var p in w.Living.Values)
            {
                if (p.Name.Length == 0)
                {
                    NameKeyPerson(w, o, p, p.HouseId != null && w.Houses.TryGetValue(p.HouseId, out var h) ? h.Surname : null);
                }
            }
        }

        /// <summary>The biggest region a civ owns (null if none).</summary>
        internal static string? CapitalOf(SimWorld w, string civId)
        {
            return w.Regions.Values.Where(r => r.OwnerCivId == civId)
                .OrderByDescending(r => r.Population).ThenBy(r => r.Id, StringComparer.Ordinal).Select(r => r.Id).FirstOrDefault();
        }

        /// <summary>Living people of a civ in id order.</summary>
        internal static List<Person> Roster(SimWorld w, string civId)
        {
            return w.Living.Values.Where(p => p.CivId == civId).ToList();
        }

        /// <summary>
        /// Gives a civ with land its houses: a ruling house where the form has one and noble houses up to the stage's number.
        /// <paramref name="ruled"/> and <paramref name="nobles"/>: whether the civ has an open ruling house and how many open noble houses.
        /// </summary>
        internal static void EnsureHouses(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, double now, bool ruled, int nobles)
        {
            if (own.Count == 0)
            {
                return;
            }

            var cfg = o.DynastyRules;
            var rng = w.Rng.Get("gen:" + civ.Id);
            var needRuling = DynastyForms.HasRulingHouse(civ, cfg) && !ruled;
            var missing = cfg.NobleHouses(civ.Stage) - nobles;
            if (!needRuling && missing <= 0)
            {
                return;
            }

            var capital = own.OrderByDescending(id => w.Regions[id].Population).ThenBy(id => id, StringComparer.Ordinal).First();
            if (needRuling)
            {
                var head = CreateHouse(w, o, civ, HouseKind.Ruling, capital, now, rng);
                if (!w.Leaders.ContainsKey(civ.Id) && DynastyForms.RuleOf(civ, cfg).IsHereditary())
                {
                    w.Leaders[civ.Id] = new LeaderRecord { CivId = civ.Id, PersonId = head.Id, Since = now };
                }
            }

            for (; missing > 0; missing--)
            {
                CreateHouse(w, o, civ, HouseKind.Noble, capital, now, rng);
            }
        }

        /// <summary>The civ's open ruling house, if it has one.</summary>
        internal static House? RulingHouse(SimWorld w, string civId)
        {
            return w.Houses.Values.FirstOrDefault(h => h.CivId == civId && h.Kind == HouseKind.Ruling && h.EndedYear == null);
        }

        /// <summary>Registers a new house (the founder is set by the caller).</summary>
        internal static House NewHouse(SimWorld w, string civId, HouseKind kind, double now)
        {
            var house = new House { Id = "house#" + (++w.HouseCounter).ToString("D6"), CivId = civId, Kind = kind, FoundedYear = now };
            w.Houses[house.Id] = house;
            return house;
        }

        /// <summary>A head (30-50, male), his wife and 1-4 children, all without earlier ancestors. Returns the head.</summary>
        internal static Person CreateHouse(SimWorld w, SimOptions o, CivState civ, HouseKind kind, string regionId, double now, RngStream rng)
        {
            var cfg = o.DynastyRules;
            var house = NewHouse(w, civ.Id, kind, now);
            house.Surname = o.Namer?.Surname(o.Cultures?.CultureOf(civ.Id, regionId, now), now, NameHash(w, "surname:" + house.Id));

            var headAge = cfg.HeadAgeMin + rng.NextDouble() * (cfg.HeadAgeMax - cfg.HeadAgeMin);
            var wifeAge = headAge - rng.NextDouble() * 10;
            var head = PersonFactory.Commoner(w, cfg, civ.Id, regionId, now - headAge, false, rng, o);
            var wife = PersonFactory.Commoner(w, cfg, civ.Id, regionId, now - wifeAge, true, rng, o);
            head.HouseId = house.Id;
            wife.HouseId = house.Id;
            NameKeyPerson(w, o, head, house.Surname);
            var wifeKeeps = o.Namer?.WifeKeepsOwnSurname(o.Cultures?.CultureOf(civ.Id, regionId, now), now) == true;
            NameKeyPerson(w, o, wife, wifeKeeps ? o.Namer!.Surname(o.Cultures?.CultureOf(civ.Id, regionId, now), now, NameHash(w, "surname:" + wife.Id)) : house.Surname);
            head.SpouseIds.Add(wife.Id);
            wife.SpouseIds.Add(head.Id);

            var children = cfg.ChildrenMin + rng.NextInt(cfg.ChildrenMax - cfg.ChildrenMin + 1);
            for (var i = 0; i < children; i++)
            {
                var lo = Math.Max(0, wifeAge - 40);
                var hi = wifeAge - 18;
                PersonFactory.Child(w, cfg, wife, head, now - (lo + rng.NextDouble() * (hi - lo)), rng, o);
            }

            house.FounderId = head.Id;
            var ev = new CausalEvent { Kind = "house.founded", Time = now, RegionId = regionId, SummaryKey = "house.founded" };
            ev.PersonIds.Add(head.Id);
            ev.TopInputs.Add(new CausalInput { Name = TraitEngine.CivTag(civ.Id), Contribution = 1 });
            w.Causality.AppendNew("house", ev);
            return head;
        }
    }
}
