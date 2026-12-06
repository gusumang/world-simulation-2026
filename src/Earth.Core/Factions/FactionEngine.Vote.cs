using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Policies;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Factions
{
    public static partial class FactionEngine
    {
        /// <summary>
        /// Decides a policy by factions: each faction votes as the majority of its voting members (a tie follows its anchor); majority rule adds up support,
        /// consensus weighs each faction by its voting members' average ability. Null when factions cannot decide (off, no state, hidden, one faction, leader rule).
        /// </summary>
        public static bool? Vote(SimWorld w, SimOptions o, CivState civ, DecisionMode mode, IReadOnlyList<Person> voters, Func<Person, bool> yes)
        {
            var cf = On(o) && mode != DecisionMode.Leader ? Of(w, civ.Id) : null;
            if (cf == null || cf.Hidden || cf.List.Count < 2)
            {
                return null;
            }

            var cfg = o.PolicyRules;
            var byId = voters.ToDictionary(p => p.Id, StringComparer.Ordinal);
            var ruling = Ruling(cf);
            double weightYes = 0;
            double weightAll = 0;
            bool? rulingVote = null;
            foreach (var f in cf.List)
            {
                var members = f.Members.Where(byId.ContainsKey).Select(id => byId[id]).ToList();
                if (members.Count == 0)
                {
                    continue;
                }

                var ayes = members.Count(yes);
                var anchor = byId.TryGetValue(f.AnchorId, out var a) ? a : members[0];
                var says = 2 * ayes == members.Count ? yes(anchor) : 2 * ayes > members.Count;
                var weight = mode == DecisionMode.Majority ? f.Support : members.Average(Ability);
                weightAll += weight;
                weightYes += says ? weight : 0;
                if (f == ruling)
                {
                    rulingVote = says;
                }
            }

            if (weightAll <= 0)
            {
                return null;
            }

            if (mode == DecisionMode.Majority)
            {
                return Math.Abs(weightYes - cfg.MajorityShare * weightAll) < Epsilon && rulingVote.HasValue ? rulingVote.Value : weightYes > cfg.MajorityShare * weightAll;
            }

            return weightYes / weightAll >= cfg.ConsensusShare - Epsilon;
        }
    }
}
