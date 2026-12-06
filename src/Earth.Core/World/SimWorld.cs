using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Earth.Contracts;
using Earth.Contracts.People;
using Earth.Contracts.Providers;
using Earth.Contracts.World;
using Earth.Core.Causality;
using Earth.Core.Diplomacy;
using Earth.Core.Exploration;
using Earth.Core.Rng;
using Earth.Core.Trade;
using Earth.Core.Wars;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Earth.Core.World
{
    /// <summary>
    /// All mutable simulation state. Dictionaries are ordinal-sorted so iteration order never depends on
    /// insertion order or on the machine, which keeps runs bit-identical.
    /// </summary>
    public sealed class SimWorld : IWorldView
    {
        public SimWorld(long seed)
        {
            Seed = seed;
            Rng = new RngStreams(seed);
            Causality = new CausalLog();
            Rail = new RailProgress();
        }

        public double Year { get; set; }

        public long Seed { get; }

        public SortedDictionary<string, RegionState> Regions { get; } = new SortedDictionary<string, RegionState>(StringComparer.Ordinal);

        public SortedDictionary<string, CivState> Civs { get; } = new SortedDictionary<string, CivState>(StringComparer.Ordinal);

        public SortedDictionary<string, Person> People { get; } = new SortedDictionary<string, Person>(StringComparer.Ordinal);

        /// <summary>Personal bonds between key people, keyed by the pair of person ids (plan 4f-3d).</summary>
        public SortedDictionary<string, Earth.Core.Bonds.PersonalBond> Bonds { get; } = new SortedDictionary<string, Earth.Core.Bonds.PersonalBond>(StringComparer.Ordinal);

        /// <summary>Houses of the key figures (plan 4f-3c).</summary>
        public SortedDictionary<string, Dynasties.House> Houses { get; } = new SortedDictionary<string, Dynasties.House>(StringComparer.Ordinal);

        /// <summary>The leader of each civ, keyed by civ id.</summary>
        public SortedDictionary<string, Dynasties.LeaderRecord> Leaders { get; } = new SortedDictionary<string, Dynasties.LeaderRecord>(StringComparer.Ordinal);

        /// <summary>Office holders: civ id to office id to person ids in the order they were seated (empty unless SimOptions.Offices).</summary>
        public SortedDictionary<string, SortedDictionary<string, List<string>>> Offices { get; } = new SortedDictionary<string, SortedDictionary<string, List<string>>>(StringComparer.Ordinal);

        /// <summary>Ideas planted in people by inspiration (plan 4e-1).</summary>
        public List<Earth.Core.Ideology.IdeaSeed> IdeaSeeds { get; } = new List<Earth.Core.Ideology.IdeaSeed>();

        /// <summary>What the policy rules remember between ticks (plan 4e-2).</summary>
        public Earth.Core.Policies.PolicyMemory PolicyMemory { get; private set; } = new Earth.Core.Policies.PolicyMemory();

        /// <summary>Factions of each civ (plan 4e-3a).</summary>
        public Earth.Core.Factions.FactionState Factions { get; private set; } = new Earth.Core.Factions.FactionState();

        /// <summary>Years of religion emergence waiting to be played (plan 4e-3b).</summary>
        public double ReligionClock { get; set; }

        /// <summary>Running uprisings, by civ id (plan 4e-4a).</summary>
        public SortedDictionary<string, Earth.Core.Uprisings.Uprising> Uprisings { get; } = new SortedDictionary<string, Earth.Core.Uprisings.Uprising>(StringComparer.Ordinal);

        /// <summary>Civs on their way to a rail end, by civ id.</summary>
        public SortedDictionary<string, Earth.Core.Endings.CivEnding> Endings { get; } = new SortedDictionary<string, Earth.Core.Endings.CivEnding>(StringComparer.Ordinal);

        /// <summary>Civs that have ended, by civ id; kept for history.</summary>
        public SortedDictionary<string, CivState> EndedCivs { get; } = new SortedDictionary<string, CivState>(StringComparer.Ordinal);

        /// <summary>Revolutions still inspiring their neighbours (plan 4e-4a).</summary>
        public List<Earth.Core.Uprisings.RevolutionWave> RevolutionWaves { get; } = new List<Earth.Core.Uprisings.RevolutionWave>();

        /// <summary>Doctrines of each civ's official ideologies, by civ id (plan 4e-4b).</summary>
        public SortedDictionary<string, Earth.Core.Doctrine.CivDoctrine> Doctrines { get; } = new SortedDictionary<string, Earth.Core.Doctrine.CivDoctrine>(StringComparer.Ordinal);

        /// <summary>Years of doctrine change waiting to be played (plan 4e-4b).</summary>
        public double DoctrineClock { get; set; }

        /// <summary>Extra (non-natural) ideologies each civ may adopt, by civ id.</summary>
        public SortedDictionary<string, List<string>> OpenIdeologies { get; } = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);

        public long PersonCounter { get; set; }

        public long HouseCounter { get; set; }

        /// <summary>Years waiting to be played by the monthly life rules.</summary>
        public double DynastyCursorYears { get; set; }

        /// <summary>The people who are alive, by id. Not saved: rebuilt from People.</summary>
        public SortedDictionary<string, Person> Living { get; } = new SortedDictionary<string, Person>(StringComparer.Ordinal);

        /// <summary>The dead ordered by (death year, id), so the long dead can be found without scanning everyone. Not saved: rebuilt from People.</summary>
        internal SortedSet<(double Year, string Id)> Dead { get; } = new SortedSet<(double Year, string Id)>(new DeadOrder());

        public Person AddPerson(Person p)
        {
            People[p.Id] = p;
            if (p.DeathYear == null)
            {
                Living[p.Id] = p;
            }
            else
            {
                Dead.Add((p.DeathYear.Value, p.Id));
            }

            return p;
        }

        public void MarkDead(Person p, double year)
        {
            p.DeathYear = year;
            Living.Remove(p.Id);
            Dead.Add((year, p.Id));
        }

        private sealed class DeadOrder : IComparer<(double Year, string Id)>
        {
            public int Compare((double Year, string Id) a, (double Year, string Id) b)
            {
                var byYear = a.Year.CompareTo(b.Year);
                return byYear != 0 ? byYear : string.CompareOrdinal(a.Id, b.Id);
            }
        }

        public SortedDictionary<string, PairRelation> Relations { get; } = new SortedDictionary<string, PairRelation>(StringComparer.Ordinal);

        public SortedDictionary<string, War> Wars { get; } = new SortedDictionary<string, War>(StringComparer.Ordinal);

        public SortedDictionary<string, OwnerOverride> OwnerOverrides { get; } = new SortedDictionary<string, OwnerOverride>(StringComparer.Ordinal);

        public SortedDictionary<string, Contact> Contacts { get; } = new SortedDictionary<string, Contact>(StringComparer.Ordinal);

        public SortedDictionary<string, TradeRoute> TradeRoutes { get; } = new SortedDictionary<string, TradeRoute>(StringComparer.Ordinal);

        /// <summary>Pairs whose trade was blocked by an intervention, with the year the block ends.</summary>
        public SortedDictionary<string, double> TradeBans { get; private set; } = new SortedDictionary<string, double>(StringComparer.Ordinal);

        /// <summary>Regions where founding a civilization is blocked by an intervention, with the year the block ends.</summary>
        public SortedDictionary<string, double> FoundingBans { get; private set; } = new SortedDictionary<string, double>(StringComparer.Ordinal);

        /// <summary>Living emergent civs (and their fragments) with the year their lifespan runs out (docs/endings.md §2).</summary>
        public SortedDictionary<string, double> EmergentEnds { get; private set; } = new SortedDictionary<string, double>(StringComparer.Ordinal);

        /// <summary>Lasting intervention effects in creation order (design 2026-12-01 §6-2).</summary>
        public List<Earth.Core.Interventions.ActiveEffect> ActiveEffects { get; private set; } = new List<Earth.Core.Interventions.ActiveEffect>();

        /// <summary>Last number used for an ActiveEffect id ("effect:&lt;n&gt;").</summary>
        public long EffectCounter { get; set; }

        /// <summary>How far interventions freed each civ from the rail's pull toward its end, 0 to 1 (docs/endings.md §8).</summary>
        public SortedDictionary<string, double> RailFreedom { get; private set; } = new SortedDictionary<string, double>(StringComparer.Ordinal);

        private readonly SortedDictionary<string, SortedDictionary<string, Social.Resident>> _residents =
            new SortedDictionary<string, SortedDictionary<string, Social.Resident>>(StringComparer.Ordinal);

        public SortedDictionary<string, Social.RegionHold> Holds { get; } = new SortedDictionary<string, Social.RegionHold>(StringComparer.Ordinal);

        public long ResidentCounter { get; set; }

        /// <summary>Migration flows applied since the start of the last full world tick (interventions between ticks add to them). For the render snapshot; not saved.</summary>
        public List<(string Src, string Dst, double Amount)> LastMigrationFlows { get; } = new List<(string Src, string Dst, double Amount)>();

        /// <summary>Start year of the last full world tick (null = none since load). For the render snapshot; not saved.</summary>
        public double? LastTickFromYear { get; set; }

        /// <summary>Years already played inside the current world tick (only non-zero while a region is held).</summary>
        public double TickCursorYears { get; set; }

        public RngStreams Rng { get; }

        public CausalLog Causality { get; }

        public RailProgress Rail { get; private set; }

        /// <summary>The residents stored for a region, in id order (a copy, safe to change the world while looping).</summary>
        public IReadOnlyList<Social.Resident> ResidentsOf(string regionId)
        {
            return _residents.TryGetValue(regionId, out var d) ? new List<Social.Resident>(d.Values) : new List<Social.Resident>();
        }

        public int ResidentCount(string regionId)
        {
            return _residents.TryGetValue(regionId, out var d) ? d.Count : 0;
        }

        public void RemoveResident(Social.Resident r)
        {
            if (_residents.TryGetValue(r.RegionId, out var d))
            {
                d.Remove(r.Id);
            }
        }

        /// <summary>Moves a stored resident to another region (its id stays).</summary>
        public void MoveResident(Social.Resident r, string regionId)
        {
            RemoveResident(r);
            r.RegionId = regionId;
            PutResident(r);
        }

        private void PutResident(Social.Resident r)
        {
            if (!_residents.TryGetValue(r.RegionId, out var d))
            {
                d = new SortedDictionary<string, Social.Resident>(StringComparer.Ordinal);
                _residents[r.RegionId] = d;
            }

            d[r.Id] = r;
        }

        public Social.Resident AddResident(string regionId, double birthYear, bool female, string lineageId, string? motherId)
        {
            ResidentCounter++;
            var r = new Social.Resident
            {
                Id = regionId + "/" + ResidentCounter.ToString("D8", System.Globalization.CultureInfo.InvariantCulture),
                RegionId = regionId,
                BirthYear = birthYear,
                IsFemale = female,
                LineageId = lineageId,
                MotherId = motherId,
            };
            PutResident(r);
            return r;
        }

        public RegionState? Region(string id)
        {
            return Regions.TryGetValue(id, out var r) ? r : null;
        }

        public Person? Person(string id)
        {
            return People.TryGetValue(id, out var p) ? p : null;
        }

        public CivState? Civ(string id)
        {
            return Civs.TryGetValue(id, out var c) ? c : null;
        }

        /// <summary>
        /// Snapshot as plain data. The region/civ/person objects are the live ones (not copies): serialize the
        /// result before keeping it, or use <see cref="Clone"/> for an independent world.
        /// </summary>
        public WorldState ToState()
        {
            var state = new WorldState
            {
                Year = Year,
                Seed = Seed,
                RngStates = Rng.Snapshot(),
                CausalCounter = Causality.Counter,
                Rail = Rail.Copy(),
                ResidentCounter = ResidentCounter,
                PersonCounter = PersonCounter,
                HouseCounter = HouseCounter,
                DynastyCursorYears = DynastyCursorYears,
                TickCursorYears = TickCursorYears,
                TradeBans = new SortedDictionary<string, double>(TradeBans, StringComparer.Ordinal),
                FoundingBans = new SortedDictionary<string, double>(FoundingBans, StringComparer.Ordinal),
                EmergentEnds = new SortedDictionary<string, double>(EmergentEnds, StringComparer.Ordinal),
                RailFreedom = new SortedDictionary<string, double>(RailFreedom, StringComparer.Ordinal),
                ActiveEffects = ActiveEffects.ConvertAll(e => e.Copy()),
                EffectCounter = EffectCounter,
            };
            foreach (var d in _residents.Values)
            {
                state.Residents.AddRange(d.Values);
            }

            state.Holds.AddRange(Holds.Values);
            state.Regions.AddRange(Regions.Values);
            state.Civs.AddRange(Civs.Values);
            state.People.AddRange(People.Values);
            state.Houses.AddRange(Houses.Values);
            state.Bonds.AddRange(Bonds.Values);
            state.Leaders.AddRange(Leaders.Values);
            CopyOffices(Offices, state.Offices);
            state.IdeaSeeds.AddRange(IdeaSeeds);
            state.PolicyMemory = PolicyMemory.Copy();
            state.Factions = Factions.Copy();
            state.ReligionClock = ReligionClock;
            state.DoctrineClock = DoctrineClock;
            foreach (var kv in Doctrines)
            {
                state.Doctrines[kv.Key] = kv.Value.Copy();
            }

            foreach (var u in Uprisings.Values)
            {
                state.Uprisings.Add(u.Copy());
            }

            foreach (var x in RevolutionWaves)
            {
                state.RevolutionWaves.Add(x.Copy());
            }

            foreach (var e in Endings.Values)
            {
                state.Endings.Add(e.Copy());
            }

            state.EndedCivs.AddRange(EndedCivs.Values);
            foreach (var kv in OpenIdeologies)
            {
                state.OpenIdeologies[kv.Key] = kv.Value;
            }

            state.Relations.AddRange(Relations.Values);
            state.Wars.AddRange(Wars.Values);
            state.OwnerOverrides.AddRange(OwnerOverrides.Values);
            state.Contacts.AddRange(Contacts.Values);
            state.TradeRoutes.AddRange(TradeRoutes.Values);
            state.CausalEvents.AddRange(Causality.All);
            return state;
        }

        /// <summary>Builds a world from a state. The world takes ownership of the state's objects.</summary>
        public static SimWorld FromState(WorldState s)
        {
            var world = new SimWorld(s.Seed) { Year = s.Year };
            foreach (var r in s.Regions)
            {
                world.Regions[r.Id] = r;
            }

            foreach (var c in s.Civs)
            {
                world.Civs[c.Id] = c;
            }

            foreach (var p in s.People)
            {
                world.AddPerson(p);
            }

            foreach (var h in s.Houses)
            {
                world.Houses[h.Id] = h;
            }

            foreach (var b in s.Bonds)
            {
                world.Bonds[PairKey.Of(b.A, b.B)] = b;
            }

            foreach (var l in s.Leaders)
            {
                world.Leaders[l.CivId] = l;
            }

            CopyOffices(s.Offices, world.Offices);

            world.IdeaSeeds.AddRange(s.IdeaSeeds);
            world.PolicyMemory = s.PolicyMemory.Copy();
            world.Factions = s.Factions.Copy();
            world.ReligionClock = s.ReligionClock;
            world.DoctrineClock = s.DoctrineClock;
            foreach (var kv in s.Doctrines)
            {
                world.Doctrines[kv.Key] = kv.Value.Copy();
            }

            foreach (var u in s.Uprisings)
            {
                world.Uprisings[u.CivId] = u.Copy();
            }

            foreach (var x in s.RevolutionWaves)
            {
                world.RevolutionWaves.Add(x.Copy());
            }

            foreach (var e in s.Endings)
            {
                world.Endings[e.CivId] = e.Copy();
            }

            foreach (var c in s.EndedCivs)
            {
                world.EndedCivs[c.Id] = c;
            }
            foreach (var kv in s.OpenIdeologies)
            {
                world.OpenIdeologies[kv.Key] = kv.Value;
            }

            foreach (var rel in s.Relations)
            {
                world.Relations[PairKey.Of(rel.A, rel.B)] = rel;
            }

            foreach (var war in s.Wars)
            {
                world.Wars[war.Id] = war;
            }

            foreach (var o in s.OwnerOverrides)
            {
                world.OwnerOverrides[o.RegionId] = o;
            }

            foreach (var c in s.Contacts)
            {
                world.Contacts[ExplorationEngine.Key(c.RegionA, c.RegionB)] = c;
            }

            foreach (var t in s.TradeRoutes)
            {
                world.TradeRoutes[PairKey.Of(t.A, t.B)] = t;
            }

            foreach (var r in s.Residents)
            {
                world.PutResident(r);
            }

            foreach (var h in s.Holds)
            {
                world.Holds[h.RegionId] = h;
            }

            world.ResidentCounter = s.ResidentCounter;
            world.PersonCounter = s.PersonCounter;
            world.HouseCounter = s.HouseCounter;
            world.DynastyCursorYears = s.DynastyCursorYears;
            world.TickCursorYears = s.TickCursorYears;
            world.TradeBans = new SortedDictionary<string, double>(s.TradeBans, StringComparer.Ordinal);
            world.FoundingBans = new SortedDictionary<string, double>(s.FoundingBans, StringComparer.Ordinal);
            world.EmergentEnds = new SortedDictionary<string, double>(s.EmergentEnds, StringComparer.Ordinal);
            world.RailFreedom = new SortedDictionary<string, double>(s.RailFreedom, StringComparer.Ordinal);
            world.ActiveEffects = s.ActiveEffects.ConvertAll(e => e.Copy());
            world.EffectCounter = s.EffectCounter;
            world.Rng.Restore(s.RngStates);
            world.Causality.Load(s.CausalEvents, s.CausalCounter);
            world.Rail = s.Rail.Copy();
            return world;
        }

        private static void CopyOffices(SortedDictionary<string, SortedDictionary<string, List<string>>> from, SortedDictionary<string, SortedDictionary<string, List<string>>> to)
        {
            foreach (var civ in from)
            {
                var seats = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (var kv in civ.Value)
                {
                    seats[kv.Key] = new List<string>(kv.Value);
                }

                to[civ.Key] = seats;
            }
        }

        /// <summary>An independent copy (nothing is shared with this world).</summary>
        public SimWorld Clone()
        {
            var json = JsonContracts.Save(ToState());
            return FromState(JsonContracts.Load<WorldState>(json, "SimWorld.Clone"));
        }

        /// <summary>
        /// SHA-256 (lowercase hex) of the canonical JSON of the whole state. Object keys are sorted, so equal
        /// states give equal hashes even if their dictionaries were filled in a different order.
        /// (Bit-identity of the numbers themselves holds per runtime and platform: Math.Exp and Math.Log10 may
        /// differ between machines.)
        /// </summary>
        public string Hash()
        {
            JToken token;
            using (var reader = new JsonTextReader(new StringReader(JsonContracts.Save(ToState()))) { DateParseHandling = DateParseHandling.None })
            {
                token = JToken.ReadFrom(reader);
            }

            Canonicalize(token);
            var bytes = Encoding.UTF8.GetBytes(token.ToString(Formatting.None));
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(bytes);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (var b in hash)
                {
                    sb.Append(b.ToString("x2"));
                }

                return sb.ToString();
            }
        }

        private static void Canonicalize(JToken token)
        {
            if (token is JObject obj)
            {
                var properties = new List<JProperty>(obj.Properties());
                foreach (var property in properties)
                {
                    Canonicalize(property.Value);
                }

                properties.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
                obj.RemoveAll();
                foreach (var property in properties)
                {
                    obj.Add(property);
                }
            }
            else if (token is JArray array)
            {
                foreach (var child in array)
                {
                    Canonicalize(child);
                }
            }
        }
    }
}
