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
using Earth.Core.Wars;
using Earth.Core.World;
using static Earth.Core.Dynasties.DynastyEffects;
using static Earth.Core.Dynasties.PersonFactory;

namespace Earth.Core.Dynasties
{
    public static partial class DynastyEngine
    {
        /// <summary>Settings for rules that run where no <see cref="SimOptions"/> is at hand (war results).</summary>
        public static readonly DynastyConfig Fixed = new DynastyConfig();

        /// <summary>Ways a leader can be killed or toppled by force: battle (before the modern stage), assassination and coups.</summary>
        private static void Violence(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, List<Person> people, Dictionary<string, string> deaths,
            double now, double years, RngStream rng)
        {
            var cfg = o.DynastyRules;
            if (!w.Leaders.TryGetValue(civ.Id, out var rec) || !w.People.TryGetValue(rec.PersonId, out var leader) || !Alive(leader))
            {
                return;
            }

            var military = PersonFactory.EffectiveAbility(leader, leader.Abilities.Military, now, cfg);
            if (civ.Stage < CivStage.Modern)
            {
                foreach (var war in WarEngine.WarsOf(w, civ.Id))
                {
                    var attacking = war.AttackerSide.Contains(civ.Id);
                    var losing = attacking ? war.Momentum < 0 : war.Momentum > 0;
                    var rate = cfg.BattleDeath * (1 - military) * (losing ? cfg.BattleLoserFactor : 1);
                    // The roll is always drawn; a war that began after this batch's time cannot be the cause of a death at `now`.
                    if (rng.NextDouble() < 1 - Math.Exp(-rate * years) && war.StartYear <= now)
                    {
                        deaths[leader.Id] = Kill(w, leader, now, "battle", new[] { war.Id }).Id;
                        return;
                    }
                }
            }

            var unrest = WarEngine.Average(w, own, CoreVariable.Unrest);
            var murderRate = cfg.AssassinationBase * (1 + cfg.AssassinationUnrest * unrest) * years;
            if (Bonds.BondEffects.Assassinated(w, o, people, leader, now, murderRate, rng.NextDouble()))
            {
                var assassin = Bonds.BondEffects.Assassin(w, o, people, leader, now);
                var killing = Kill(w, leader, now, "assassination", Array.Empty<string>(), assassin);
                deaths[leader.Id] = killing.Id;
                Bonds.BondEngine.OnKilled(w, o, assassin, leader, killing.Id);
                return;
            }

            var purgeRate = Bonds.BondEffects.PurgeRate(o, leader);
            if (purgeRate > 0 && w.Rng.Get("bonds:" + civ.Id).NextDouble() < 1 - Math.Exp(-purgeRate * years))
            {
                Purge(w, o, civ, own, leader, people, deaths, now);
            }

            Coup(w, o, civ, leader, people, unrest, deaths, now, years, rng);
        }

        /// <summary>A suspicious leader has the man who hates him most killed; his family will not forget.</summary>
        private static void Purge(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, Person leader, List<Person> people, Dictionary<string, string> deaths, double now)
        {
            var victim = Bonds.BondEffects.PurgeVictim(w, o, people, leader, now);
            if (victim == null)
            {
                return;
            }

            var death = Kill(w, victim, now, "purge", Array.Empty<string>(), leader);
            deaths[victim.Id] = death.Id;
            Bonds.BondEngine.OnKilled(w, o, leader, victim, death.Id);
            civ.PoliticalSystem.Legitimacy = Clamp01(civ.PoliticalSystem.Legitimacy - o.BondRules.PurgeLegitimacy);
            var pressures = own.Select(id => new Pressure { Variable = CoreVariable.Unrest, RegionId = id, Delta = o.BondRules.PurgeUnrest }).ToList();
            Engine.PressureApplier.Apply(w, pressures, o.Layers);
        }

        private static void Coup(SimWorld w, SimOptions o, CivState civ, Person leader, List<Person> people, double unrest, Dictionary<string, string> deaths,
            double now, double years, RngStream rng)
        {
            var cfg = o.DynastyRules;
            var pol = civ.PoliticalSystem;
            var pressure = 0.5 * Clamp01(2 * (unrest - 0.5)) + 0.5 * Clamp01(2 * (0.5 - pol.Legitimacy));
            var rate = cfg.CoupRate * pressure * (0.5 + Trait(leader, Fairness)) * (cfg.CoupParticipation - pol.Participation)
                * Bonds.BondEffects.CoupRateFactor(o, leader);
            if (rate <= 0 || rng.NextDouble() >= 1 - Math.Exp(-rate * years))
            {
                return;
            }

            var ruling = RulingHouse(w, civ.Id);
            var linked = new Dictionary<string, bool>(StringComparer.Ordinal);
            Person? plotter = null;
            var best = 0.0;
            foreach (var p in people)
            {
                if (p.Id == leader.Id || !p.Active || !Alive(p) || Age(p, now) < cfg.MinorAge)
                {
                    continue;
                }

                var score = p.Ambition * (1 - Trait(p, Fairness)) * (p.Fame + 0.1) * (0.5 + PersonFactory.EffectiveAbility(p, p.Abilities.Military, now, cfg));
                if (ruling != null && p.HouseId != null && w.Houses.TryGetValue(p.HouseId, out var house) && house.Kind == HouseKind.Noble)
                {
                    if (!linked.TryGetValue(house.Id, out var isLinked))
                    {
                        isLinked = Succession.Marriages(w, house, ruling) > 0;
                        linked[house.Id] = isLinked;
                    }

                    score *= isLinked ? cfg.CoupMarriedFactor : 1;
                }

                score *= Bonds.BondEffects.PlotterFactor(w, o, p, leader);
                var leanings = o.Ideology ? Ideology.IdeologyEngine.LeaningsOf(p) : null;
                if (leanings != null)
                {
                    score *= 1 + o.IdeologyRules.PlotterDistance * Ideology.IdeologyEngine.Mismatch(w, o, civ, leanings);
                }

                if (score > best)
                {
                    best = score;
                    plotter = p;
                }
            }

            if (plotter == null || best < cfg.CoupThreshold)
            {
                return;
            }

            ResolveCoup(w, o, civ, leader, plotter, people, pressure, best, 0, Array.Empty<string>(), deaths, now, rng);
        }

        /// <summary>
        /// The plotter strikes: the coup succeeds or fails, the loser may die, a success makes the plotter leader. <paramref name="extraSuccess"/> is added
        /// to the chance of success, <paramref name="causeIds"/> are the causes of the coup event. Returns the coup event.
        /// </summary>
        internal static CausalEvent ResolveCoup(SimWorld w, SimOptions o, CivState civ, Person leader, Person plotter, IReadOnlyList<Person> people, double pressure,
            double score, double extraSuccess, IReadOnlyList<string> causeIds, Dictionary<string, string> deaths, double now, RngStream rng)
        {
            var cfg = o.DynastyRules;
            var pol = civ.PoliticalSystem;
            var plotterSide = new List<Person>();
            var leaderSide = new List<Person>();
            if (Factions.FactionEngine.On(o))
            {
                extraSuccess += Factions.FactionEngine.CoupSides(w, o, civ, leader, plotter, people, now, out plotterSide, out leaderSide);
            }

            var odds = Clamp01(cfg.CoupBaseSuccess + cfg.CoupMilitary
                * (PersonFactory.EffectiveAbility(plotter, plotter.Abilities.Military, now, cfg) - PersonFactory.EffectiveAbility(leader, leader.Abilities.Military, now, cfg))
                + extraSuccess + Bonds.BondEffects.CoupOdds(w, o, people, plotter, leader, now));
            var success = rng.NextDouble() < odds;
            var ev = new CausalEvent { Kind = "civ.coup", Time = now, RegionId = plotter.RegionId, SummaryKey = "civ.coup" };
            ev.PersonIds.Add(plotter.Id);
            ev.PersonIds.Add(leader.Id);
            ev.TopInputs.Add(new CausalInput { Name = success ? "success" : "failed", Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = "pressure", Contribution = pressure });
            ev.TopInputs.Add(new CausalInput { Name = "plotter_score", Contribution = score });
            ev.TopInputs.Add(new CausalInput { Name = TraitEngine.CivTag(civ.Id), Contribution = 1 });
            ev.CauseIds.AddRange(causeIds);
            w.Causality.AppendNew("civ", ev);

            if (!success)
            {
                var execution = Kill(w, plotter, now, "execution", new[] { ev.Id });
                deaths[plotter.Id] = execution.Id;
                Bonds.BondEngine.OnKilled(w, o, leader, plotter, execution.Id);
                pol.Legitimacy = Clamp01(pol.Legitimacy + cfg.CoupFailLegitimacy);
                Factions.FactionEngine.AfterCoup(w, o, civ, ev, false, leader, plotter, plotterSide, leaderSide);
                return ev;
            }

            var trusted = o.Bonds && Bonds.BondEngine.Opinion(w, o.BondRules, leader.Id, plotter.Id) > 0;
            if (rng.NextDouble() < cfg.CoupLeaderDeath)
            {
                var death = Kill(w, leader, now, "coup", new[] { ev.Id });
                deaths[leader.Id] = death.Id;
                Bonds.BondEngine.OnKilled(w, o, plotter, leader, death.Id);
            }

            var rule = DynastyForms.RuleOf(civ, cfg);
            if (rule.IsHereditary())
            {
                MakeRuling(w, civ, plotter, now);
            }

            Succession.Install(w, cfg, civ, plotter, leader, "coup", false, false, "coup", new[] { ev.Id }, now, rng);
            pol.Legitimacy = Clamp01(pol.Legitimacy - cfg.CoupLegitimacy);
            Policies.PolicyEngine.Unlock(w, civ, "coup");
            if (o.Ideology)
            {
                var own = new OwnerIndex(w).RegionsOf(civ.Id);
                Ideology.IdeologyEngine.Reclassify(w, o.IdeologyRules, civ, own, Ideology.IdeologyEngine.LeaningsOf(plotter) ?? Ideology.IdeologyEngine.RegionAverage(w, own), ev.Id);
            }

            if (o.Bonds && Alive(leader))
            {
                Bonds.BondEngine.Record(w, plotter.Id, leader.Id, Bonds.BondKind.Usurped, 1, ev.Id);
                if (trusted)
                {
                    Bonds.BondEngine.Record(w, plotter.Id, leader.Id, Bonds.BondKind.Betrayal, 1, ev.Id);
                }
            }

            Factions.FactionEngine.AfterCoup(w, o, civ, ev, true, leader, plotter, plotterSide, leaderSide);
            return ev;
        }

        /// <summary>The person's house (a new one if they have none) becomes the ruling house; the old ruling house becomes a noble house.</summary>
        internal static void MakeRuling(SimWorld w, CivState civ, Person p, double now)
        {
            if (p.HouseId == null || !w.Houses.TryGetValue(p.HouseId, out var house))
            {
                house = NewHouse(w, civ.Id, HouseKind.Noble, now);
                house.FounderId = p.Id;
                p.HouseId = house.Id;
            }

            foreach (var old in w.Houses.Values.Where(h => h.CivId == civ.Id && h.Kind == HouseKind.Ruling && h.EndedYear == null && h.Id != house.Id))
            {
                old.Kind = HouseKind.Noble;
            }

            house.Kind = HouseKind.Ruling;
        }

        /// <summary>
        /// The political form changed by revolution: the old royal house steps down where the new form has none, and a rebel leader
        /// (a new man of ambition or the most ambitious noble head) takes over, or the new elective form holds an election.
        /// </summary>
        public static void OnRegimeChange(SimWorld w, SimOptions o, CivState civ, string oldForm, string causeId, Person? rebel = null)
        {
            var cfg = o.DynastyRules;
            var now = w.Year;
            var rng = w.Rng.Get("succession:" + civ.Id);
            var rule = DynastyForms.RuleOf(civ, cfg);
            if (!DynastyForms.HasRulingHouse(civ, cfg))
            {
                foreach (var h in w.Houses.Values.Where(x => x.CivId == civ.Id && x.Kind == HouseKind.Ruling && x.EndedYear == null))
                {
                    h.Kind = HouseKind.Noble;
                }
            }

            var previous = w.Leaders.TryGetValue(civ.Id, out var rec) && w.People.TryGetValue(rec.PersonId, out var lp) ? lp : null;
            if (rule.IsElective())
            {
                Succession.Choose(w, o, civ, previous, "regime_change", new[] { causeId }, now);
                return;
            }

            // An uprising's own leader takes power; otherwise a noble head or a new man rises.
            if (rebel == null || !Alive(rebel))
            {
                var heads = w.Houses.Values.Where(h => h.CivId == civ.Id && h.Kind == HouseKind.Noble && h.EndedYear == null)
                    .Select(h => Succession.Head(w, h, now, cfg)).Where(p => p != null && p.Id != previous?.Id).Select(p => p!).ToList();
                if (heads.Count > 0 && rng.NextDouble() >= cfg.RebelShare)
                {
                    rebel = heads.OrderByDescending(p => p.Ambition).ThenBy(p => p.Id, StringComparer.Ordinal).First();
                }
                else
                {
                    var capital = CapitalOf(w, civ.Id);
                    if (capital == null)
                    {
                        return;
                    }

                    rebel = PersonFactory.Commoner(w, cfg, civ.Id, capital, now - (25 + rng.NextDouble() * 25), rng.NextDouble() < 0.5, rng);
                    rebel.Ambition = cfg.RebelAmbitionMin + rng.NextDouble() * (1 - cfg.RebelAmbitionMin);
                }
            }

            if (previous != null && Alive(previous) && rng.NextDouble() < cfg.CoupLeaderDeath)
            {
                var killing = Kill(w, previous, now, "revolution", new[] { causeId });
                Bonds.BondEngine.OnKilled(w, o, rebel, previous, killing.Id);
            }

            if (rule.IsHereditary())
            {
                MakeRuling(w, civ, rebel, now);
            }

            Succession.Install(w, cfg, civ, rebel, previous, "revolution", false, false, "regime_change", new[] { causeId }, now, rng);
        }

        /// <summary>A war ended: the winner's leader gains fame, the loser's loses it.</summary>
        public static void OnWarEnded(SimWorld w, string? winner, string? loser)
        {
            void Move(string? civId, double delta)
            {
                if (civId != null && w.Leaders.TryGetValue(civId, out var rec) && w.People.TryGetValue(rec.PersonId, out var p) && Alive(p))
                {
                    p.Fame = Clamp01(p.Fame + delta);
                }
            }

            Move(winner, Fixed.FameVictory);
            Move(loser, -Fixed.FameDefeat);
        }
    }
}
