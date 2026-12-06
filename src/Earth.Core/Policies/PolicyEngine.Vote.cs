using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Dynasties;
using Earth.Core.Ideology;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Policies
{
    public enum DecisionMode
    {
        Leader,
        Consensus,
        Majority,
    }

    public static partial class PolicyEngine
    {
        private const double ShareEpsilon = 1e-9;

        // Personality positions in DecisionSpec.TraitNames.
        private const int Courage = 0;
        private const int Greed = 1;
        private const int Sociability = 4;
        private const int Fairness = 7;

        private static int Axis(string name) => Array.IndexOf(IdeologyAxes.Names, name);

        /// <summary>One tilt term: a leaning axis or a personality trait, with its sign.</summary>
        private readonly struct Term
        {
            public Term(bool leaning, int index, int sign)
            {
                Leaning = leaning;
                Index = index;
                Sign = sign;
            }

            public bool Leaning { get; }

            public int Index { get; }

            public int Sign { get; }
        }

        private static Term L(string axis, int sign) => new Term(true, Axis(axis), sign);

        private static Term T(int trait, int sign) => new Term(false, trait, sign);

        private static Term[] Terms(string policyId)
        {
            switch (policyId)
            {
                case "mobilization": return new[] { T(Courage, 1) };
                case "peace_first": return new[] { T(Sociability, 1), T(Courage, -1) };
                case "conscription": return new[] { L("hierarchy", 1), L("centralization", 1), T(Courage, 1) };
                case "protectionism": return new[] { L("openness", -1) };
                case "free_trade": return new[] { L("openness", 1), T(Greed, 1) };
                case "refugee_refusal": return new[] { L("tolerance", -1), L("openness", -1) };
                case "refugee_welcome": return new[] { L("tolerance", 1), L("openness", 1) };
                case "ration_relief": return new[] { L("stateControl", 1), T(Fairness, 1) };
                case "crackdown": return new[] { L("centralization", 1), L("hierarchy", 1), L("tolerance", -1) };
                case "censorship": return new[] { L("tolerance", -1), L("participation", -1), L("centralization", 1) };
                default: return Array.Empty<Term>();
            }
        }

        public static DecisionMode ModeOf(PolicyConfig cfg, double participation)
        {
            return participation < cfg.ParticipationLow ? DecisionMode.Leader : participation >= cfg.ParticipationHigh ? DecisionMode.Majority : DecisionMode.Consensus;
        }

        /// <summary>The living leader first, then the other active key people of the civ in id order. Empty without Dynasties or a leader.</summary>
        public static IReadOnlyList<Person> Voters(SimWorld w, SimOptions o, CivState civ)
        {
            return new VoterCache(w, o).Of(civ);
        }

        /// <summary>How far leanings and personality tilt a vote on the policy. A missing leaning or trait counts as no tilt.</summary>
        public static double Tilt(PolicyConfig cfg, string policyId, double[] leanings, double[] traits)
        {
            var terms = Terms(policyId);
            if (terms.Length == 0)
            {
                return 0;
            }

            double sum = 0;
            foreach (var t in terms)
            {
                var source = t.Leaning ? leanings : traits;
                if (t.Index >= 0 && t.Index < source.Length)
                {
                    sum += t.Sign * 2 * (source[t.Index] - 0.5);
                }
            }

            return cfg.TiltWeight * sum / terms.Length;
        }

        /// <summary>Whether the civ turns the policy on (true) at the given pressure threshold, decided the way its participation says.</summary>
        public static bool Decide(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, string policyId, double threshold, out DecisionMode mode)
        {
            return Decide(w, o, civ, own, policyId, threshold, Voters(w, o, civ), out mode);
        }

        internal static bool Decide(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, string policyId, double threshold, IReadOnlyList<Person> voters, out DecisionMode mode)
        {
            var cfg = o.PolicyRules;
            mode = DecisionMode.Leader;
            var def = cfg.Catalog.ById(policyId);
            if (def == null || def.Display)
            {
                return false;
            }

            var desire = Desire(w, cfg, civ, own, policyId);
            bool Yes(Person? p)
            {
                var leanings = p == null ? IdeologyAxes.Of(civ) : p.Leanings;
                var traits = p == null ? Array.Empty<double>() : p.Traits;
                return desire + Tilt(cfg, policyId, leanings, traits) >= threshold;
            }

            if (voters.Count <= 1)
            {
                return Yes(voters.Count == 0 ? null : voters[0]);
            }

            mode = ModeOf(cfg, civ.PoliticalSystem.Participation);
            var leader = voters[0];
            if (mode == DecisionMode.Leader)
            {
                return Yes(leader);
            }

            if (o.Factions)
            {
                var byFaction = Factions.FactionEngine.Vote(w, o, civ, mode, voters, Yes);
                if (byFaction.HasValue)
                {
                    return byFaction.Value;
                }
            }

            if (mode == DecisionMode.Majority)
            {
                var yes = voters.Count(Yes);
                var share = (double)yes / voters.Count;
                return Math.Abs(share - cfg.MajorityShare) < ShareEpsilon ? Yes(leader) : share > cfg.MajorityShare;
            }

            var others = voters.Skip(1)
                .OrderByDescending(p => (p.Abilities.Administration + p.Abilities.Military + p.Abilities.Diplomacy + p.Abilities.Learning) / 4)
                .ThenBy(p => p.Id, StringComparer.Ordinal)
                .Take(voters.Count / 2)
                .ToList();
            var committee = new List<Person> { leader };
            committee.AddRange(others);
            return (double)committee.Count(Yes) / committee.Count >= cfg.ConsensusShare - ShareEpsilon;
        }
    }
}
