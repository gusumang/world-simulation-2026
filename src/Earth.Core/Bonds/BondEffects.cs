using System;
using System.Collections.Generic;
using Earth.Contracts.People;
using Earth.Core.Dynasties;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Bonds
{
    /// <summary>
    /// What personal bonds and special personalities do to coups, assassinations, purges and appointments (plan 4f-3d).
    /// Everything is neutral (factor 1, odds 0, no person) when <see cref="SimOptions.Bonds"/> is off.
    /// </summary>
    public static class BondEffects
    {
        /// <summary>Scales a person's coup score: grudge against the leader raises it, trust lowers it. A loyal man who likes the leader never plots.</summary>
        public static double PlotterFactor(SimWorld w, SimOptions o, Person plotter, Person leader)
        {
            if (!o.Bonds)
            {
                return 1;
            }

            var cfg = o.BondRules;
            if (Specials.Is(plotter, Specials.Loyal) && BondEngine.Opinion(w, cfg, plotter.Id, leader.Id) >= 0)
            {
                return 0;
            }

            var axes = BondEngine.Axes(w, cfg, plotter.Id, leader.Id);
            var psychopath = Specials.Is(plotter, Specials.Psychopath);
            var trust = psychopath ? 0 : Math.Max(0, axes.Trust);
            return (1 + cfg.CoupGrudgeWeight * axes.Grudge) * (1 - cfg.CoupTrustWeight * trust) * (psychopath ? cfg.PsychopathCoupFactor : 1);
        }

        /// <summary>Added to the chance a coup succeeds: what the other active adults think of the plotter against the leader, and a charismatic plotter.</summary>
        public static double CoupOdds(SimWorld w, SimOptions o, IReadOnlyList<Person> people, Person plotter, Person leader, double now)
        {
            if (!o.Bonds)
            {
                return 0;
            }

            var cfg = o.BondRules;
            double sum = 0;
            var count = 0;
            foreach (var p in Adults(o, people, leader, now))
            {
                if (p.Id != plotter.Id)
                {
                    sum += BondEngine.Opinion(w, cfg, p.Id, plotter.Id) - BondEngine.Opinion(w, cfg, p.Id, leader.Id);
                    count++;
                }
            }

            var support = count == 0 ? 0 : Math.Max(-1, Math.Min(1, sum / count));
            return cfg.CoupSupportWeight * support + (Specials.Is(plotter, Specials.Charismatic) ? cfg.CharismaticCoupSuccess : 0);
        }

        /// <summary>A paranoid leader sees it coming: coups against him are rarer.</summary>
        public static double CoupRateFactor(SimOptions o, Person leader)
        {
            return o.Bonds && Specials.Is(leader, Specials.Paranoid) ? o.BondRules.ParanoidCoupFactor : 1;
        }

        /// <summary>The more somebody hates the leader, the likelier he is murdered.</summary>
        public static double AssassinationFactor(SimWorld w, SimOptions o, IReadOnlyList<Person> people, Person leader, double now)
        {
            if (!o.Bonds)
            {
                return 1;
            }

            var most = 0.0;
            foreach (var p in Adults(o, people, leader, now))
            {
                most = Math.Max(most, BondEngine.Axes(w, o.BondRules, p.Id, leader.Id).Grudge);
            }

            return 1 + o.BondRules.AssassinGrudgeFactor * most;
        }

        /// <summary>
        /// Whether the leader is murdered: <paramref name="roll"/> against the chance for <paramref name="rate"/> (yearly rate times the years played),
        /// raised by the grudge against him.
        /// </summary>
        public static bool Assassinated(SimWorld w, SimOptions o, IReadOnlyList<Person> people, Person leader, double now, double rate, double roll)
        {
            if (!o.Bonds)
            {
                return roll < 1 - Math.Exp(-rate);
            }

            // The grudge factor is costly to compute and almost every roll is far above the chance, so check the most it could be first.
            return roll < 1 - Math.Exp(-rate * (1 + o.BondRules.AssassinGrudgeFactor))
                && roll < 1 - Math.Exp(-rate * AssassinationFactor(w, o, people, leader, now));
        }

        /// <summary>Who kills the leader: the active adult with the biggest grudge and the least sense of fairness. Null (an unknown murderer) if nobody hates him enough.</summary>
        public static Person? Assassin(SimWorld w, SimOptions o, IReadOnlyList<Person> people, Person leader, double now)
        {
            if (!o.Bonds)
            {
                return null;
            }

            var cfg = o.BondRules;
            Person? best = null;
            var bestScore = 0.0;
            foreach (var p in Adults(o, people, leader, now))
            {
                if (Specials.Is(p, Specials.Loyal) && BondEngine.Opinion(w, cfg, p.Id, leader.Id) >= 0)
                {
                    continue;
                }

                var score = BondEngine.Axes(w, cfg, p.Id, leader.Id).Grudge * (1 - DynastyEffects.Trait(p, DynastyEffects.Fairness))
                    * (Specials.Is(p, Specials.Vengeful) ? cfg.VengefulAssassinFactor : 1);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }

            return bestScore >= cfg.AssassinMinScore ? best : null;
        }

        /// <summary>Yearly chance a leader has a suspect killed: paranoid leaders fully, psychopaths half as much.</summary>
        public static double PurgeRate(SimOptions o, Person leader)
        {
            if (!o.Bonds)
            {
                return 0;
            }

            return Specials.Is(leader, Specials.Paranoid) ? o.BondRules.PurgeRatePerYear : Specials.Is(leader, Specials.Psychopath) ? o.BondRules.PurgeRatePerYear * o.BondRules.PsychopathPurgeFactor : 0;
        }

        /// <summary>The active adult who thinks worst of the leader (below the limit), never the leader's own spouse or children.</summary>
        public static Person? PurgeVictim(SimWorld w, SimOptions o, IReadOnlyList<Person> people, Person leader, double now)
        {
            if (!o.Bonds)
            {
                return null;
            }

            var cfg = o.BondRules;
            Person? victim = null;
            var lowest = cfg.PurgeOpinionMax;
            foreach (var p in Adults(o, people, leader, now))
            {
                if (leader.SpouseIds.Contains(p.Id) || leader.ChildIds.Contains(p.Id))
                {
                    continue;
                }

                var opinion = BondEngine.Opinion(w, cfg, p.Id, leader.Id);
                if (opinion < lowest)
                {
                    lowest = opinion;
                    victim = p;
                }
            }

            return victim;
        }

        /// <summary>A man the old ruler thought well of (even a dead ruler: his records still count) is likelier to be named his successor.</summary>
        public static double AppointedWeight(SimWorld w, SimOptions o, Person? previous, Person p)
        {
            if (!o.Bonds || previous == null)
            {
                return 1;
            }

            return 1 + o.BondRules.FavoredWeight * Math.Max(0, BondEngine.Regard(w, o.BondRules, previous.Id, p.Id));
        }

        /// <summary>Active, living adults other than the leader, in id order.</summary>
        private static IEnumerable<Person> Adults(SimOptions o, IReadOnlyList<Person> people, Person leader, double now)
        {
            foreach (var p in people)
            {
                if (p.Active && PersonFactory.Alive(p) && p.Id != leader.Id && PersonFactory.Age(p, now) >= o.DynastyRules.MinorAge)
                {
                    yield return p;
                }
            }
        }
    }
}
