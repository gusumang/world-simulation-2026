using Earth.Contracts.Interventions;
using Earth.Contracts.Time;
using Earth.Core.Diplomacy;
using Earth.Core.Engine;
using Earth.Core.Exploration;
using Earth.Core.Migration;
using Earth.Core.Trade;
using Earth.Core.Wars;

namespace Earth.Core.Sim
{
    public sealed class SimOptions
    {
        public long Seed { get; set; }

        public TimeConfig Time { get; set; } = TimeConfig.Default();

        /// <summary>Length of the Future era in years. Undecided by the user: 200 is a placeholder.</summary>
        public double FutureYears { get; set; } = 200;

        /// <summary>Scales how strongly history pulls (0 = free emergence, 1 = rail pull as recorded). Default tuning undecided.</summary>
        public double HistoryFidelity { get; set; } = 1.0;

        public LayerConfig Layers { get; set; } = LayerConfig.Default();

        /// <summary>When true: natural droughts happen and food price / unrest follow food and stability (plan 4f-4).</summary>
        public bool Economy { get; set; }

        public EconomyConfig EconomyRules { get; set; } = new EconomyConfig();

        /// <summary>When true: climate (with its era curve), terrain and disease shape food, growth, coast trade/exploration and mountain defense (plan 4f-3a).</summary>
        public bool Climate { get; set; }

        public ClimateConfig ClimateRules { get; set; } = new ClimateConfig();

        /// <summary>When true: civilizations get traits (politics, society, economy, military, outlook, memory) that drift, change regime and shape the world (plan 4f-3b).</summary>
        public bool Traits { get; set; }

        public Earth.Core.Civilization.TraitConfig TraitRules { get; set; } = new Earth.Core.Civilization.TraitConfig();

        /// <summary>When true: civs with a political form get leaders, houses, marriages and succession (plan 4f-3c).</summary>
        public bool Dynasties { get; set; }

        public Earth.Core.Dynasties.DynastyConfig DynastyRules { get; set; } = new Earth.Core.Dynasties.DynastyConfig();

        /// <summary>When true (and Dynasties is on): key people get personal bonds and special personalities that shape coups, assassinations and appointments (plan 4f-3d).</summary>
        public bool Bonds { get; set; }

        public Earth.Core.Bonds.BondConfig BondRules { get; set; } = new Earth.Core.Bonds.BondConfig();

        /// <summary>When true (needs Dynasties): civs fill offices (general, chancellor, treasurer, scholar, priest) by era, with small effects.</summary>
        public bool Offices { get; set; }

        public Earth.Core.Offices.OfficeConfig OfficeRules { get; set; } = new Earth.Core.Offices.OfficeConfig();

        /// <summary>When true (needs Traits): civs get official ideologies, regions hold leanings, and a gap between them raises unrest (plan 4e-1).</summary>
        public bool Ideology { get; set; }

        public Earth.Core.Ideology.IdeologyConfig IdeologyRules { get; set; } = new Earth.Core.Ideology.IdeologyConfig();

        /// <summary>When true (needs Traits): civs turn policies on and off by conditions and who decides (plan 4e-2).</summary>
        public bool Policies { get; set; }

        public Earth.Core.Policies.PolicyConfig PolicyRules { get; set; } = new Earth.Core.Policies.PolicyConfig();

        /// <summary>When true (needs Traits, Dynasties and Ideology): key people form factions, people back them, elections and policies follow them (plan 4e-3a). Censorship also needs Policies.</summary>
        public bool Factions { get; set; }

        public Earth.Core.Factions.FactionConfig FactionRules { get; set; } = new Earth.Core.Factions.FactionConfig();

        /// <summary>When true (needs Factions): literacy and spread of leanings between civs (plan 4e-3b).</summary>
        public bool Diffusion { get; set; }

        public Earth.Core.Diffusion.DiffusionConfig DiffusionRules { get; set; } = new Earth.Core.Diffusion.DiffusionConfig();

        /// <summary>When true: real-world religions emerge and spread; display only, no effects (plan 4e-3b).</summary>
        public bool Religions { get; set; }

        public Earth.Core.Religions.ReligionConfig ReligionRules { get; set; } = new Earth.Core.Religions.ReligionConfig();

        /// <summary>When true (needs Traits): regime change happens through multi-year uprisings, and revolutions spread to neighbours (plan 4e-4a).</summary>
        public bool Uprisings { get; set; }

        public Earth.Core.Uprisings.UprisingConfig UprisingRules { get; set; } = new Earth.Core.Uprisings.UprisingConfig();

        /// <summary>When true (needs EmergentCivs and Traits): rail civs end near their rail end year, and civs can secede or be cleaned up when landless.</summary>
        public bool Endings { get; set; }

        public Earth.Core.Endings.EndingConfig EndingRules { get; set; } = new Earth.Core.Endings.EndingConfig();

        /// <summary>When true (needs Traits and Ideology): official ideologies mix, decline, radicalize, and split leanings raise unrest (plan 4e-4b).</summary>
        public bool Doctrine { get; set; }

        public Earth.Core.Doctrine.DoctrineConfig DoctrineRules { get; set; } = new Earth.Core.Doctrine.DoctrineConfig();

        /// <summary>Optional, from the host: culture of a place. With Namer, key people get culture-fit names (never changes results).</summary>
        public Earth.Core.Dynasties.ICultureMap? Cultures { get; set; }

        public Earth.Core.Dynasties.IPersonNamer? Namer { get; set; }

        public ClampPolicy Clamp { get; set; } = new ClampPolicy();

        public DiplomacyConfig Diplomacy { get; set; } = DiplomacyConfig.Default();

        public WarConfig War { get; set; } = new WarConfig();

        /// <summary>Region adjacency. Null means no region touches another, so no war starts by itself (interventions still can).</summary>
        public WorldAdjacency? Adjacency { get; set; }

        public MigrationConfig Migration { get; set; } = new MigrationConfig();

        public TradeConfig Trade { get; set; } = new TradeConfig();

        public ExplorationConfig Exploration { get; set; } = new ExplorationConfig();

        public Earth.Core.Civilization.FoundingConfig Founding { get; set; } = new Earth.Core.Civilization.FoundingConfig();

        public Earth.Core.Civilization.StageConfig Stages { get; set; } = new Earth.Core.Civilization.StageConfig();

        /// <summary>
        /// When true, civilizations are founded under conditions (the rail only pulls), and civilization stages follow
        /// technology. When false, the rail decides both (the behaviour up to plan 3c).
        /// </summary>
        public bool EmergentCivs { get; set; }

        /// <summary>
        /// When true, wars, trade and migration only use adjacency that is also a contact (found by exploration, started
        /// with, or inside one civilization). When false, every adjacent pair counts as known.
        /// </summary>
        public bool RequireContact { get; set; }

        /// <summary>Region pairs that know each other when the world starts.</summary>
        public System.Collections.Generic.List<(string, string)> InitialContacts { get; set; } = new System.Collections.Generic.List<(string, string)>();

        /// <summary>The adjacency that wars, trade and migration may use now.</summary>
        public WorldAdjacency? EffectiveAdjacency(Earth.Core.World.SimWorld world)
        {
            return RequireContact ? Adjacency?.Contacted(world) : Adjacency;
        }

        /// <summary>When true, held regions keep residents that live in soticks, and old per-person causal detail is compressed.</summary>
        public bool SocialRules { get; set; }

        /// <summary>When true (needs SocialRules), held residents choose and carry on actions with ResidentProvider.</summary>
        public bool ResidentAI { get; set; }

        public Earth.Contracts.People.ActionCatalog? ResidentCatalog { get; set; }

        public Earth.Contracts.Providers.IDecisionProvider? ResidentProvider { get; set; }

        /// <summary>Optional: every resident choice is recorded here as training data.</summary>
        public Earth.Core.Decisions.DecisionLog? ResidentLog { get; set; }

        public Earth.Core.Social.SocialConfig Social { get; set; } = new Earth.Core.Social.SocialConfig();

        /// <summary>
        /// When true, civilization leaders choose war, alliances, migration pushes and region orders with the leader
        /// providers; the old automatic war declaration and alliance changes are switched off. Needs LeaderStanceProvider.
        /// </summary>
        public bool LeaderAI { get; set; }

        public Earth.Contracts.Providers.IDecisionProvider? LeaderStanceProvider { get; set; }

        /// <summary>Optional: without it leaders never push migration.</summary>
        public Earth.Contracts.Providers.IDecisionProvider? LeaderMigrationProvider { get; set; }

        /// <summary>Optional: without it leaders never give region orders.</summary>
        public Earth.Contracts.Providers.IDecisionProvider? LeaderOrderProvider { get; set; }

        /// <summary>Optional: every leader choice is recorded here as training data.</summary>
        public Earth.Core.Decisions.DecisionLog? LeaderLog { get; set; }

        public Earth.Core.Leaders.LeaderConfig Leader { get; set; } = new Earth.Core.Leaders.LeaderConfig();

        /// <summary>Kinds of pause that stop the world (design: docs/superpowers/specs/2026-11-27-event-window-intervention-design.md §5-1). A decision point that is off is answered Keep at the end of its Step; other kinds that are off make no pause (their causal record stays).</summary>
        public System.Collections.Generic.HashSet<PauseKind> PauseKinds { get; set; } = new System.Collections.Generic.HashSet<PauseKind> { PauseKind.DecisionPoint, PauseKind.BigEvent };

        /// <summary>Cells with a volcano (data/earth/volcano-cells.csv); the volcano intervention needs one. Empty = no volcano anywhere.</summary>
        public System.Collections.Generic.HashSet<string> VolcanoRegions { get; set; } = new System.Collections.Generic.HashSet<string>();

        /// <summary>Old name for <see cref="PauseKind.WarDeclared"/> in <see cref="PauseKinds"/>.</summary>
        public bool PauseOnWarDeclaration
        {
            get => PauseKinds.Contains(PauseKind.WarDeclared);
            set
            {
                if (value)
                {
                    PauseKinds.Add(PauseKind.WarDeclared);
                }
                else
                {
                    PauseKinds.Remove(PauseKind.WarDeclared);
                }
            }
        }

        public double BigEventDropFraction { get; set; } = 0.3;

        /// <summary>
        /// World tick length by year band, with the banner name of each band. Null keeps the old schedule that
        /// derives ticks from the minutes per era.
        /// </summary>
        public System.Collections.Generic.IReadOnlyList<TickBand>? TickBands { get; set; }

        /// <summary>Design values (docs/superpowers/specs/2026-11-25-tick-bands-design.md §4); the tick lengths after prehistory are a starting point refined by measurement.</summary>
        public static System.Collections.Generic.IReadOnlyList<TickBand> DefaultTickBands()
        {
            return new[]
            {
                new TickBand(-3100, 10, "선사 시대"),
                new TickBand(700, 1, "고대 시대"),
                new TickBand(1500, 1.0 / 12, "중세 시대"),
                new TickBand(1900, 7.0 / 365, "전근대 시대"),
                new TickBand(1950, 1.0 / 365, "근현대 시대"),
                new TickBand(2026, 1.0 / 365, "현대 시대"),
                new TickBand(double.PositiveInfinity, 1.0 / 365, "미래"),
            };
        }

        /// <summary>Optional earlier end year (the last tick lands exactly on it).</summary>
        public double? EndYear { get; set; }

        /// <summary>
        /// A copy for a shadow world: the layers, pause kinds and initial contacts are its own, and training logs are left out
        /// (a shadow must not record decisions). Rule configs and decision providers are shared; the core never changes them.
        /// </summary>
        public SimOptions Copy()
        {
            var c = (SimOptions)MemberwiseClone();
            c.Layers = Layers.Copy();
            c.PauseKinds = new System.Collections.Generic.HashSet<PauseKind>(PauseKinds);
            c.VolcanoRegions = new System.Collections.Generic.HashSet<string>(VolcanoRegions);
            c.InitialContacts = new System.Collections.Generic.List<(string, string)>(InitialContacts);
            c.ResidentLog = null;
            c.LeaderLog = null;
            return c;
        }
    }
}
