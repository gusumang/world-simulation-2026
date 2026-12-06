using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Diplomacy;
using Earth.Core.Exploration;
using Earth.Core.Trade;
using Earth.Core.Wars;

namespace Earth.Core.World
{
    /// <summary>The whole simulation state as plain data (JSON-friendly). Saving and checkpoints store this.</summary>
    public sealed class WorldState
    {
        public double Year { get; set; }

        public long Seed { get; set; }

        public List<RegionState> Regions { get; set; } = new List<RegionState>();

        public List<CivState> Civs { get; set; } = new List<CivState>();

        public List<Person> People { get; set; } = new List<Person>();

        public List<Earth.Core.Dynasties.House> Houses { get; set; } = new List<Earth.Core.Dynasties.House>();

        public List<Earth.Core.Bonds.PersonalBond> Bonds { get; set; } = new List<Earth.Core.Bonds.PersonalBond>();

        public List<Earth.Core.Dynasties.LeaderRecord> Leaders { get; set; } = new List<Earth.Core.Dynasties.LeaderRecord>();

        public SortedDictionary<string, SortedDictionary<string, List<string>>> Offices { get; set; } = new SortedDictionary<string, SortedDictionary<string, List<string>>>(System.StringComparer.Ordinal);

        public bool ShouldSerializeOffices() => Offices.Count > 0;

        public List<Earth.Core.Ideology.IdeaSeed> IdeaSeeds { get; set; } = new List<Earth.Core.Ideology.IdeaSeed>();

        public bool ShouldSerializeIdeaSeeds() => IdeaSeeds.Count > 0;

        public Earth.Core.Policies.PolicyMemory PolicyMemory { get; set; } = new Earth.Core.Policies.PolicyMemory();

        public bool ShouldSerializePolicyMemory() => !PolicyMemory.IsEmpty;

        public Earth.Core.Factions.FactionState Factions { get; set; } = new Earth.Core.Factions.FactionState();

        public bool ShouldSerializeFactions() => !Factions.IsEmpty;

        public double ReligionClock { get; set; }

        public bool ShouldSerializeReligionClock() => ReligionClock != 0;

        public List<Earth.Core.Uprisings.Uprising> Uprisings { get; set; } = new List<Earth.Core.Uprisings.Uprising>();

        public bool ShouldSerializeUprisings() => Uprisings.Count > 0;

        public List<Earth.Core.Uprisings.RevolutionWave> RevolutionWaves { get; set; } = new List<Earth.Core.Uprisings.RevolutionWave>();

        public bool ShouldSerializeRevolutionWaves() => RevolutionWaves.Count > 0;

        public List<Earth.Core.Endings.CivEnding> Endings { get; set; } = new List<Earth.Core.Endings.CivEnding>();

        public bool ShouldSerializeEndings() => Endings.Count > 0;

        public List<Earth.Contracts.World.CivState> EndedCivs { get; set; } = new List<Earth.Contracts.World.CivState>();

        public bool ShouldSerializeEndedCivs() => EndedCivs.Count > 0;

        public SortedDictionary<string, Earth.Core.Doctrine.CivDoctrine> Doctrines { get; set; } = new SortedDictionary<string, Earth.Core.Doctrine.CivDoctrine>(System.StringComparer.Ordinal);

        public bool ShouldSerializeDoctrines() => Doctrines.Count > 0;

        public double DoctrineClock { get; set; }

        public bool ShouldSerializeDoctrineClock() => DoctrineClock != 0;

        public SortedDictionary<string, List<string>> OpenIdeologies { get; set; } = new SortedDictionary<string, List<string>>();

        public bool ShouldSerializeOpenIdeologies() => OpenIdeologies.Count > 0;

        public long PersonCounter { get; set; }

        public long HouseCounter { get; set; }

        public double DynastyCursorYears { get; set; }

        public List<PairRelation> Relations { get; set; } = new List<PairRelation>();

        public List<War> Wars { get; set; } = new List<War>();

        public List<OwnerOverride> OwnerOverrides { get; set; } = new List<OwnerOverride>();

        public List<Contact> Contacts { get; set; } = new List<Contact>();

        public List<TradeRoute> TradeRoutes { get; set; } = new List<TradeRoute>();

        public SortedDictionary<string, double> TradeBans { get; set; } = new SortedDictionary<string, double>();

        public SortedDictionary<string, double> FoundingBans { get; set; } = new SortedDictionary<string, double>();

        public SortedDictionary<string, double> EmergentEnds { get; set; } = new SortedDictionary<string, double>();

        public bool ShouldSerializeEmergentEnds() => EmergentEnds.Count > 0;

        public SortedDictionary<string, double> RailFreedom { get; set; } = new SortedDictionary<string, double>();

        public bool ShouldSerializeRailFreedom() => RailFreedom.Count > 0;

        /// <summary>Lasting intervention effects (design 2026-12-01 §6-2). Empty is not saved.</summary>
        public List<Earth.Core.Interventions.ActiveEffect> ActiveEffects { get; set; } = new List<Earth.Core.Interventions.ActiveEffect>();

        public bool ShouldSerializeActiveEffects() => ActiveEffects.Count > 0;

        public long EffectCounter { get; set; }

        public bool ShouldSerializeEffectCounter() => EffectCounter != 0;

        public List<Earth.Core.Social.Resident> Residents { get; set; } = new List<Earth.Core.Social.Resident>();

        public List<Earth.Core.Social.RegionHold> Holds { get; set; } = new List<Earth.Core.Social.RegionHold>();

        public long ResidentCounter { get; set; }

        /// <summary>Years already played inside the current world tick (only non-zero while a region is held).</summary>
        public double TickCursorYears { get; set; }

        public SortedDictionary<string, ulong> RngStates { get; set; } = new SortedDictionary<string, ulong>();

        public List<CausalEvent> CausalEvents { get; set; } = new List<CausalEvent>();

        public long CausalCounter { get; set; }

        public RailProgress Rail { get; set; } = new RailProgress();
    }
}
