using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Bonds;
using Earth.Core.Civilization;
using Earth.Core.Dynasties;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Factions
{
    public static partial class FactionEngine
    {
        /// <summary>
        /// Splits the civ's adult key people into the plotter's side and the leader's: by faction where factions show and the two are in different ones,
        /// otherwise by whose leanings are closer (ties to the leader). Returns what to add to the coup's odds; 0 and empty sides without faction state.
        /// </summary>
        public static double CoupSides(SimWorld w, SimOptions o, CivState civ, Person leader, Person plotter, IReadOnlyList<Person> people, double now,
            out List<Person> plotterSide, out List<Person> leaderSide)
        {
            plotterSide = new List<Person>();
            leaderSide = new List<Person>();
            var cf = On(o) ? Of(w, civ.Id) : null;
            if (cf == null)
            {
                return 0;
            }

            var plotterFaction = FactionOf(cf, plotter.Id);
            var leaderFaction = FactionOf(cf, leader.Id);
            var byFaction = !cf.Hidden && plotterFaction != null && leaderFaction != null && plotterFaction != leaderFaction;
            foreach (var p in people)
            {
                if (p.CivId != civ.Id || !p.Active || !PersonFactory.Alive(p) || PersonFactory.Age(p, now) < o.DynastyRules.MinorAge && p != leader && p != plotter)
                {
                    continue;
                }

                bool withPlotter;
                if (p == plotter || p == leader)
                {
                    withPlotter = p == plotter;
                }
                else if (byFaction && plotterFaction!.Members.Contains(p.Id))
                {
                    withPlotter = true;
                }
                else if (byFaction && leaderFaction!.Members.Contains(p.Id))
                {
                    withPlotter = false;
                }
                else
                {
                    withPlotter = Distance(Lean(p), Lean(plotter)) < Distance(Lean(p), Lean(leader));
                }

                (withPlotter ? plotterSide : leaderSide).Add(p);
            }

            var plot = plotterSide.Sum(Ability);
            var total = plot + leaderSide.Sum(Ability);
            return total > 0 ? o.FactionRules.CoupSideWeight * (plot / total - 0.5) : 0;
        }

        private static double Ability(Person p) => (p.Abilities.Administration + p.Abilities.Military + p.Abilities.Diplomacy + p.Abilities.Learning) / 4;

        /// <summary>Records who stood where, gives the losers a grudge against the winner (with bonds) and groups the civ again (a hidden civ merges back into one).</summary>
        public static void AfterCoup(SimWorld w, SimOptions o, CivState civ, CausalEvent coup, bool success, Person leader, Person plotter,
            List<Person> plotterSide, List<Person> leaderSide)
        {
            if (!On(o) || Of(w, civ.Id) == null)
            {
                return;
            }

            var own = WarEngine.RegionsOf(w, civ.Id);
            var ev = TraitEngine.CivEvent(w, "civ.faction_split", civ, own);
            ev.CauseIds.Add(coup.Id);
            ev.PersonIds.AddRange(plotterSide.Select(p => p.Id).OrderBy(id => id, StringComparer.Ordinal));
            ev.TopInputs.Add(new CausalInput { Name = "plotter_side", Contribution = plotterSide.Count });
            ev.TopInputs.Add(new CausalInput { Name = "leader_side", Contribution = leaderSide.Count });
            w.Causality.AppendNew("civ", ev);

            if (o.Bonds)
            {
                var winner = success ? plotter : leader;
                foreach (var loser in success ? leaderSide : plotterSide)
                {
                    if (loser != winner && PersonFactory.Alive(loser))
                    {
                        BondEngine.Record(w, winner.Id, loser.Id, BondKind.Quarrel, o.FactionRules.CoupGrudge, coup.Id);
                    }
                }
            }

            Regroup(w, o, civ);
        }
    }
}
