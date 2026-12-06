using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Contracts.Interventions;
using Earth.Contracts.Providers;
using Earth.Contracts.Rail;
using Earth.Core.Engine;
using Earth.Core.Interventions;
using Earth.Core.Rail;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Sim
{
    /// <summary>
    /// Runs the world tick by tick: variables evolve, the rail plays, big events are detected, and the
    /// world stops (pauses) whenever the user has to decide. It never advances while a pause is open.
    /// </summary>
    public sealed class Simulation
    {
        private const string Path = "Simulation";

        private static Interventions.EffectTable Effects => Interventions.EffectTable.Default();

        private readonly RailData _baseRail;
        private readonly SimOptions _options;
        private readonly TickSchedule _schedule;
        private readonly RailRunner _runner;
        private readonly BigEventDetector _detector;
        private readonly List<PauseRequest> _pending = new List<PauseRequest>();

        // The rail with the land of cancelled decision points held back; rebuilt only when Cancelled changes.
        private RailData _rail;

        public Simulation(SimWorld world, RailData rail, SimOptions options)
        {
            World = world;
            _baseRail = rail;

            // Freedom and overrides of a restored world already include the cancellations.
            _rail = EffectiveRail.Build(rail, world.Rail.Cancelled);
            _options = options;
            SoTickYears = options.Social.SoTickYears;
            _schedule = new TickSchedule(options.Time, options.FutureYears, options.EndYear, options.TickBands);
            if (options.Economy)
            {
                options.Layers.AddEconomyEdges();
            }

            _runner = new RailRunner(rail, options.HistoryFidelity, options.Clamp, options.Layers);
            _detector = new BigEventDetector(options.BigEventDropFraction);

            Exploration.ExplorationEngine.SeedInitial(world, options.InitialContacts);
            if (!Earth.Core.Doctrine.DoctrineEngine.On(options))
            {
                // Doctrines from a save made with the option on must not act while it is off.
                world.Doctrines.Clear();
                world.DoctrineClock = 0;
            }

            TicksDone = TickOfYear(world.Year);
            RestorePendingDecisions();
        }

        public SimWorld World { get; }

        public long TicksDone { get; private set; }

        public long TotalTicks => _schedule.TotalTicks;

        public IReadOnlyList<PauseRequest> PendingPauses => _pending;

        /// <summary>Every intervention and pause answer given so far (memory only), for replays and shadow worlds.</summary>
        public InputLog Inputs { get; } = new InputLog();

        public bool IsPaused => _pending.Count > 0;

        public bool IsFinished => TicksDone >= _schedule.TotalTicks;

        /// <summary>Name of the tick band the world is in (the last band once finished); null without bands.</summary>
        public string? CurrentBandName => _schedule.BandOfTick(Math.Min(TicksDone, _schedule.TotalTicks - 1))?.Name;

        /// <summary>Wanted sotick length in years (fast-forward). Step raises it to the base sotick and caps it at the world tick and MaxSoTickYears; a change applies from the next Step.</summary>
        public double SoTickYears { get; set; }

        private bool HasActiveHold()
        {
            foreach (var hold in World.Holds.Values)
            {
                if (hold.Active)
                {
                    return true;
                }
            }

            return false;
        }

        public StepResult Step()
        {
            if (IsFinished)
            {
                throw new ContractException(Path, "the simulation has finished (" + TicksDone + " ticks)");
            }

            if (IsPaused)
            {
                throw new ContractException(Path, "the simulation is paused: resolve '" + _pending[0].Id + "' before stepping");
            }

            var from = _schedule.YearAtTick(TicksDone);
            var to = _schedule.YearAtTick(TicksDone + 1);
            var years = to - from;

            if (_options.SocialRules && HasActiveHold())
            {
                var cursor = World.TickCursorYears;
                var soTick = Math.Min(Math.Max(SoTickYears, _options.Social.SoTickYears), Math.Min(years, _options.Social.MaxSoTickYears));
                var piece = Math.Min(years - cursor, _options.Social.MaxSoTicksPerStep * soTick);
                var end = cursor + piece;
                if (years - end < 1e-12)
                {
                    end = years;
                }

                var pieceFrom = from + cursor;
                var pieceTo = end >= years ? to : from + end;
                Social.SoTickEngine.TickActive(World, _options, pieceFrom, pieceTo, soTick);
                if (end < years)
                {
                    World.TickCursorYears = end;
                    return new StepResult { FromYear = pieceFrom, ToYear = pieceTo, TickIndex = TicksDone, IsPartial = true };
                }
            }

            World.TickCursorYears = 0;
            World.LastTickFromYear = from;
            World.LastMigrationFlows.Clear();
            var landedBefore = _options.EmergentCivs ? Civilization.StageEngine.Landed(World) : null;

            var populationBefore = new Dictionary<string, double>(World.Regions.Count);
            foreach (var region in World.Regions.Values)
            {
                populationBefore[region.Id] = region.Population;
            }

            var causalBefore = World.Causality.All.Count;
            if (_options.Economy)
            {
                DroughtEngine.Tick(World, _options.EconomyRules, _options.ClimateRules, _options.Climate ? from : (double?)null, _options.Layers, years, _options.TraitRules);
            }

            var traitPushes = Civilization.TraitEngine.Pushes(World, _options.TraitRules);
            if (_options.Dynasties)
            {
                Dynasties.DynastyEffects.AddPushes(World, _options.DynastyRules, traitPushes, _options.Offices ? _options.OfficeRules : null);
            }

            if (_options.Ideology)
            {
                Ideology.IdeologyEngine.AddPushes(World, _options, traitPushes);
            }

            if (_options.Policies)
            {
                Policies.PolicyEngine.AddPushes(World, _options.PolicyRules, traitPushes);
            }

            if (Diffusion.DiffusionEngine.On(_options))
            {
                Diffusion.DiffusionEngine.AddPushes(World, _options.DiffusionRules, traitPushes);
            }

            if (_options.Uprisings)
            {
                Uprisings.UprisingEngine.AddPushes(World, _options.UprisingRules, traitPushes);
            }

            if (Earth.Core.Doctrine.DoctrineEngine.On(_options))
            {
                Earth.Core.Doctrine.DoctrineEngine.AddPushes(World, _options.DoctrineRules, traitPushes);
            }

            Dictionary<string, double>? populationRates = null;
            if (World.ActiveEffects.Count > 0)
            {
                populationRates = new Dictionary<string, double>();
                Interventions.ActiveEffectEngine.AddPushes(World, from, years, traitPushes, populationRates);
            }

            var techCeiling = _options.Layers.TechnologyCeiling(from + years);
            var techNeutral = _options.Layers.TechnologyNeutral(from + years);
            foreach (var region in World.Regions.Values)
            {
                var (food, growth) = _options.Climate ? ClimateEngine.Drive(region, _options.ClimateRules, from) : (0.0, 0.0);
                traitPushes.TryGetValue(region.Id, out var push);
                var rate = 0.0;
                populationRates?.TryGetValue(region.Id, out rate);
                VariableEngine.Step(region, years, _options.Layers, food, growth + rate, push, techCeiling, techNeutral);
            }

            World.Year = to;
            RailOwnership.Apply(World, _rail, _options.EmergentCivs, Endings.EndingEngine.On(_options));

            var isLastTick = TicksDone + 1 >= _schedule.TotalTicks;
            var railResult = _runner.Advance(World, from, to, inclusiveEnd: isLastTick);
            Civilization.FoundingEngine.Tick(World, _options, _rail, years);
            Diplomacy.DiplomacyEngine.Tick(World, _options.Diplomacy, years, !_options.LeaderAI, _options.TraitRules);
            Exploration.ExplorationEngine.Tick(World, _options, years);
            var newWars = WarEngine.Tick(World, _options, _rail, years);
            Trade.TradeEngine.Tick(World, _options, years);
            Migration.MigrationEngine.Tick(World, _options, years, _rail);
            if (_options.EmergentCivs)
            {
                Civilization.CatchUpEngine.Tick(World, _options, years);
            }

            Civilization.StageEngine.Tick(World, _options, _rail, years);
            Civilization.TraitEngine.Tick(World, _options, years);
            if (_options.Dynasties)
            {
                Dynasties.DynastyEngine.Tick(World, _options, years);
            }

            Ideology.IdeologyEngine.Tick(World, _options, years);
            Earth.Core.Doctrine.DoctrineEngine.Tick(World, _options, years);
            Factions.FactionEngine.Tick(World, _options, years);
            Religions.ReligionEngine.Tick(World, _options, years);
            Policies.PolicyEngine.Tick(World, _options, years);
            Interventions.ActiveEffectEngine.Finish(World, _options, _rail, to);
            Endings.EndingEngine.Tick(World, _options, _rail, years);
            if (landedBefore != null)
            {
                // After every engine that can hand land over (rail, founding, wars, migration, endings).
                Civilization.StageEngine.Reland(World, _options.Stages, _rail, landedBefore);
            }

            var bigPauses = _detector.Detect(World, populationBefore);

            var result = new StepResult { FromYear = from, ToYear = to, TickIndex = TicksDone };
            result.FiredRailEventIds.AddRange(railResult.FiredEventIds);
            var kinds = _options.PauseKinds;
            List<string>? keepNow = null;
            foreach (var pause in railResult.Pauses)
            {
                if (kinds.Contains(PauseKind.DecisionPoint))
                {
                    result.NewPauses.Add(pause);
                }
                else
                {
                    (keepNow ??= new List<string>()).Add(pause.RailEventId!);
                }
            }

            if (kinds.Contains(PauseKind.BigEvent))
            {
                result.NewPauses.AddRange(bigPauses);
            }

            if (kinds.Contains(PauseKind.WarDeclared))
            {
                foreach (var war in newWars)
                {
                    result.NewPauses.Add(new PauseRequest
                    {
                        Id = "war:" + war.Id,
                        Kind = PauseKind.WarDeclared,
                        Year = World.Year,
                        Reason = "전쟁 선포: " + war.AttackerId + " -> " + war.DefenderId,
                        CausalEventId = war.Id,
                    });
                }
            }

            if (kinds.Contains(PauseKind.CivEnded) || kinds.Contains(PauseKind.RegimeChanged))
            {
                // Nothing is removed from the causal log during a tick (the pruner runs after), so the tick's events are its tail.
                var all = World.Causality.All;
                for (var k = causalBefore; k < all.Count; k++)
                {
                    var e = all[k];
                    PauseKind kind;
                    string prefix, label;
                    switch (e.Kind)
                    {
                        case "civ.ended":
                            (kind, prefix, label) = (PauseKind.CivEnded, "ended:", "나라의 끝: ");
                            break;
                        case "civ.regime_change":
                            (kind, prefix, label) = (PauseKind.RegimeChanged, "regime:", "체제 변화: ");
                            break;
                        default:
                            continue;
                    }

                    if (!kinds.Contains(kind))
                    {
                        continue;
                    }

                    var civ = e.TopInputs.FirstOrDefault(x => x.Name.StartsWith("civ:", StringComparison.Ordinal))?.Name.Substring(4);
                    result.NewPauses.Add(new PauseRequest
                    {
                        Id = prefix + e.Id,
                        Kind = kind,
                        RegionId = e.RegionId,
                        Year = World.Year,
                        Reason = label + civ,
                        CausalEventId = e.Id,
                    });
                }
            }

            _pending.AddRange(result.NewPauses);

            TicksDone++;
            if (_options.SocialRules && TicksDone % _options.Social.CompactEveryTicks == 0)
            {
                Social.CausalCompactor.Compact(World, _options.Social);
            }

            if (TicksDone % Causality.CausalPruner.EveryTicks == 0)
            {
                Causality.CausalPruner.Prune(World, _options);
            }

            if (keepNow != null)
            {
                // Exactly where Run answers a pause (after the Step), so the world equals one where every decision was answered Keep.
                foreach (var id in keepNow)
                {
                    _runner.Resolve(World, id, false);
                }
            }

            result.Finished = IsFinished;
            return result;
        }

        /// <summary>
        /// Answers a pause. For a decision point, flip=false lets history happen and flip=true reverses it;
        /// for a big event the answer is only an acknowledgement.
        /// </summary>
        public void ResolvePause(string pauseId, bool flip)
        {
            ResolvePause(pauseId, flip && OpenPause(pauseId).Kind == PauseKind.DecisionPoint ? PauseAnswer.Reverse : PauseAnswer.Keep);
        }

        /// <summary>Answers a pause (design §7-2). A pause that is not a decision point takes only Keep.</summary>
        public void ResolvePause(string pauseId, PauseAnswer answer)
        {
            var pause = OpenPause(pauseId);
            var decision = pause.Kind == PauseKind.DecisionPoint && pause.RailEventId != null;
            if (!decision && answer.Kind != PauseAnswerKind.Keep)
            {
                throw new ContractException(Path, "pause '" + pauseId + "' (" + pause.Kind + ") takes only Keep, got " + answer.Kind);
            }

            if (decision)
            {
                _runner.Resolve(World, pause.RailEventId!, answer);
                if (answer.Kind == PauseAnswerKind.Cancel || answer.Kind == PauseAnswerKind.Reverse)
                {
                    RebuildRail();
                    if (answer.Kind == PauseAnswerKind.Reverse)
                    {
                        DeclareReversalWar(pause.RailEventId!);
                    }
                }
            }

            _pending.Remove(pause);
            Inputs.Add(new InputEntry { Tick = TicksDone, Cursor = World.TickCursorYears, PauseId = pauseId, Answer = answer });
        }

        /// <summary>
        /// After a Cancel or Reverse (event-outcome design 6-3, 6-4): overrides whose rail owner changes now follow the new
        /// rail owner, and each living civilization that gains land is freed by FreedomPerStrength.
        /// </summary>
        private void RebuildRail()
        {
            var built = EffectiveRail.Build(_baseRail, World.Rail.Cancelled);
            if (ReferenceEquals(built, _rail))
            {
                return;
            }

            foreach (var over in World.OwnerOverrides.Values)
            {
                var owner = RailOwnership.OwnerAt(built, over.RegionId, World.Year);
                if (RailOwnership.OwnerAt(_rail, over.RegionId, World.Year) != owner)
                {
                    over.RailOwnerId = owner ?? "";
                }
            }

            foreach (var civ in EffectiveRail.GainedCivs(_rail, built))
            {
                if (World.Civ(civ) != null)
                {
                    World.RailFreedom[civ] = Math.Min(1, Endings.EndingEngine.Freedom(World, civ) + _options.EndingRules.FreedomPerStrength);
                }
            }

            _rail = built;
        }

        /// <summary>
        /// After a Reverse (event-outcome design 6-6): the first living historical loser declares war on the first living
        /// winner, unless they are not neighbours, already at war or allied. Without losers there is no war.
        /// </summary>
        private void DeclareReversalWar(string eventId)
        {
            var ev = _baseRail.Events.First(e => e.Id == eventId);
            var attacker = ev.LoserCivIds.FirstOrDefault(c => World.Civ(c) != null);
            var defender = ev.CivIds.Except(ev.LoserCivIds).FirstOrDefault(c => World.Civ(c) != null);
            if (attacker == null || defender == null
                || WarEngine.AtWar(World, attacker, defender) || Diplomacy.DiplomacyEngine.AreAllied(World, attacker, defender)
                || _options.Adjacency == null || !WarEngine.NeighbourPairs(World, _options.Adjacency).Contains(Diplomacy.PairKey.Of(attacker, defender)))
            {
                return;
            }

            WarEngine.Declare(World, attacker, defender, WarCause.Intervention, new[] { "rail:" + eventId }, new CausalInput[0]);
        }

        private PauseRequest OpenPause(string pauseId)
        {
            return _pending.FirstOrDefault(p => p.Id == pauseId) ?? throw new ContractException(Path, "no open pause '" + pauseId + "'");
        }

        /// <param name="causeId">The causal event this intervention answers (the event window passes "rail:&lt;id&gt;" after answering, even for a cancelled event); null uses the last fired rail event when <see cref="Intervention.DuringHistoricalEvent"/>.</param>
        public InterventionResult Intervene(Intervention i, InterventionDef def, IInterventionInterpreter interpreter, string? causeId = null)
        {
            var available = Interventions.InterventionAvailability.Check(World, _options, Effects, i);
            if (!available.Ok)
            {
                throw new ContractException(Path, def.Id + ": " + available.ReasonKey);
            }

            var activeCause = causeId ?? (i.DuringHistoricalEvent ? World.Rail.LastFiredCausalId : null);
            var togglesAlliance = def.Id == "alliance_treaty_toggle" && i.Target == TargetKind.Civ && i.TargetId != null;
            if (togglesAlliance)
            {
                Diplomacy.DiplomacyEngine.ValidateToggle(World, i.TargetId!, i.ExtraTargetIds);
            }

            var togglesTrade = def.Id == "trade_route_toggle" && i.Target == TargetKind.Civ && i.TargetId != null;
            if (togglesTrade)
            {
                Trade.TradeEngine.ValidateToggle(World, _options, i.TargetId!, i.ExtraTargetIds);
            }

            var blocksFounding = def.Id == "nation_formation_block";
            if (blocksFounding)
            {
                Civilization.FoundingEngine.BlockedRegions(World, _rail, i);
            }

            var declaresWar = def.Id == "war_outbreak" && i.Target == TargetKind.Civ && i.TargetId != null && i.ExtraTargetIds.Count > 0;
            if (declaresWar)
            {
                if (i.ExtraTargetIds.Count != 1)
                {
                    throw new ContractException(Path, "war_outbreak takes exactly one extra target (the civilization attacked), got " + i.ExtraTargetIds.Count);
                }

                WarEngine.ValidateDeclare(World, i.TargetId!, i.ExtraTargetIds[0]);
            }

            var changesPerson = i.Target == TargetKind.Person && Dynasties.PersonInterventions.Handles(def.Id);
            if (changesPerson)
            {
                Dynasties.PersonInterventions.Validate(World, _options, i, def.Id);
            }

            var seedsIdeology = def.Id == "revolutionary_ideology" && i.Target == TargetKind.Civ;
            if (seedsIdeology)
            {
                Ideology.IdeologyInterventions.Validate(World, _options, i, def.Id);
            }

            var incites = _options.Uprisings && def.Id == "rebellion_coup" && i.Target == TargetKind.Civ;
            if (incites)
            {
                Uprisings.UprisingEngine.Validate(World, i);
            }

            var populationBefore = new Dictionary<string, double>(World.Regions.Count);
            foreach (var region in World.Regions.Values)
            {
                populationBefore[region.Id] = region.Population;
            }

            var result = InterventionEngine.Apply(World, i, def, interpreter, _options.Clamp, _options.Layers, activeCause);
            Interventions.InterventionExtras.Apply(World, _options, Effects, i, def, result.CausalEventId);
            Endings.EndingEngine.Free(World, _options, i);
            if (changesPerson)
            {
                Dynasties.PersonInterventions.Apply(World, _options, i, def.Id, result.CausalEventId);
            }

            if (togglesAlliance)
            {
                Diplomacy.DiplomacyEngine.ToggleAlliances(World, i.TargetId!, i.ExtraTargetIds, i.Strength, new[] { result.CausalEventId });
            }

            if (togglesTrade)
            {
                Trade.TradeEngine.Toggle(World, _options, i.TargetId!, i.ExtraTargetIds, new[] { result.CausalEventId });
            }

            if (seedsIdeology)
            {
                Ideology.IdeologyInterventions.Apply(World, _options, i, def.Id, result.CausalEventId);
            }

            if (incites)
            {
                Uprisings.UprisingEngine.Incite(World, _options, i, result.CausalEventId);
            }

            if (blocksFounding)
            {
                Civilization.FoundingEngine.Block(World, _rail, _options.Founding, i);
            }

            if (def.Id == "mass_migration")
            {
                var regions = MigrantRegions(i);
                if (regions.Count > 0)
                {
                    Migration.MigrationEngine.PushNow(World, _options, regions, i.Strength, new[] { result.CausalEventId });
                }
            }

            if (declaresWar)
            {
                WarEngine.Declare(World, i.TargetId!, i.ExtraTargetIds[0], WarCause.Intervention, new[] { result.CausalEventId }, new CausalInput[0]);
            }

            // A catastrophe the user caused is a big event too: the world stops and shows what happened.
            var crashes = _detector.Detect(World, populationBefore);
            if (_options.PauseKinds.Contains(PauseKind.BigEvent))
            {
                _pending.AddRange(crashes);
            }

            Inputs.Add(new InputEntry { Tick = TicksDone, Cursor = World.TickCursorYears, Intervention = i, Def = def, Interpreter = interpreter, CauseId = causeId });
            return result;
        }

        private List<string> MigrantRegions(Intervention i)
        {
            var ids = new List<string>();
            if (i.TargetId == null)
            {
                return ids;
            }

            if (i.Target == TargetKind.Region)
            {
                ids.Add(i.TargetId);
            }
            else if (i.Target == TargetKind.Civ)
            {
                foreach (var r in World.Regions.Values)
                {
                    if (r.OwnerCivId == i.TargetId)
                    {
                        ids.Add(r.Id);
                    }
                }
            }

            return ids;
        }

        /// <summary>Runs to the end; each open pause is answered with the chooser's flip decision. Returns the ticks done.</summary>
        public long Run(Func<PauseRequest, bool> flipChooser)
        {
            while (!IsFinished || IsPaused)
            {
                if (IsPaused)
                {
                    foreach (var pause in _pending.ToList())
                    {
                        ResolvePause(pause.Id, flipChooser(pause));
                    }
                }
                else
                {
                    Step();
                }
            }

            return TicksDone;
        }

        /// <summary>The tick whose start year equals the given year (used to continue from a restored world).</summary>
        private long TickOfYear(double year)
        {
            long lo = 0;
            long hi = _schedule.TotalTicks;
            while (lo <= hi)
            {
                var mid = lo + (hi - lo) / 2;
                var at = _schedule.YearAtTick(mid);
                if (at == year)
                {
                    return mid;
                }

                if (at < year)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            throw new ContractException(Path, "world year " + year + " does not fall on a tick boundary of this schedule");
        }

        /// <summary>Decision points that were open when a checkpoint was taken are still open after a restore.</summary>
        private void RestorePendingDecisions()
        {
            foreach (var id in World.Rail.Pending)
            {
                var ev = _rail.Events.FirstOrDefault(e => e.Id == id);
                if (ev == null)
                {
                    throw new ContractException(Path, "the world has a pending decision '" + id + "' that is not in this rail");
                }

                _pending.Add(new PauseRequest
                {
                    Id = "decision:" + id,
                    Kind = PauseKind.DecisionPoint,
                    RailEventId = id,
                    RegionId = ev.RegionIds.Count > 0 ? ev.RegionIds[0] : null,
                    Year = World.Year,
                    Reason = ev.NameKo,
                    CausalEventId = "rail:" + id,
                });
            }
        }
    }
}
