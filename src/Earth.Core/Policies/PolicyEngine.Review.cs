using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Policies
{
    public static partial class PolicyEngine
    {
        private const string WarPosture = "war_posture";
        private const double ClockEpsilon = 1e-9;
        private static readonly string[] WarOnly = { WarPosture };

        /// <summary>Reviews the policy groups: war posture every tick, the others once per <see cref="PolicyConfig.ReviewYears"/>.</summary>
        private static void ReviewAll(SimWorld w, SimOptions o, double years)
        {
            var cfg = o.PolicyRules;
            var memory = w.PolicyMemory;
            memory.ReviewClock += years;
            var slow = memory.ReviewClock >= cfg.ReviewYears - ClockEpsilon;
            if (slow)
            {
                memory.ReviewClock = 0;
            }

            IReadOnlyList<string> groups = slow ? cfg.Catalog.Groups : WarOnly;
            var owners = new OwnerIndex(w);
            var voters = new VoterCache(w, o);
            foreach (var civ in w.Civs.Values)
            {
                var own = owners.RegionsOf(civ.Id);
                if (own.Count == 0 || !TraitEngine.Has(civ))
                {
                    continue;
                }

                foreach (var group in groups)
                {
                    ReviewGroup(w, o, civ, own, group, voters);
                }

                if (slow)
                {
                    RefreshCrimeMark(w, cfg, civ, own);
                }
            }
        }

        private static void RefreshCrimeMark(SimWorld w, PolicyConfig cfg, CivState civ, IReadOnlyList<string> own)
        {
            var marks = w.PolicyMemory.CrimeMarks;
            if (!marks.TryGetValue(civ.Id, out var mark) || w.Year - mark.Year >= cfg.CrimeRiseYears)
            {
                marks[civ.Id] = new CrimeMark { Year = w.Year, Value = CrimeOf(w, own) };
            }
        }

        private static void ReviewGroup(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, string group, VoterCache voters)
        {
            var cfg = o.PolicyRules;
            var members = cfg.Catalog.InGroup(group).Where(p => !p.Display).ToList();
            if (members.Count == 0)
            {
                return;
            }

            bool Allowed(PolicyDef p) => p.Stages.Count == 0 || p.Stages.Contains(civ.Stage);
            var current = members.FirstOrDefault(p => civ.Policies.Contains(p.Id));
            if (current != null && !Allowed(current))
            {
                TurnOff(w, civ, own, current, "rule");
                current = null;
            }

            PolicyDef? candidate = null;
            var best = double.NegativeInfinity;
            foreach (var p in members.Where(Allowed))
            {
                var d = Desire(w, cfg, civ, own, p.Id);
                if (d > best)
                {
                    best = d;
                    candidate = p;
                }
            }

            if (current == null)
            {
                if (candidate != null && Decide(w, o, civ, own, candidate.Id, cfg.OnThreshold, voters.Of(civ), out var onMode))
                {
                    TurnOn(w, civ, own, candidate, Label(onMode));
                }

                return;
            }

            var hold = group == WarPosture ? 0 : cfg.HoldYears;
            var key = civ.Id + "|" + current.Id;
            if (w.PolicyMemory.OnSince.TryGetValue(key, out var since) && (w.Year - since < hold - ClockEpsilon
                || current.Id == Censorship && w.Year - since >= cfg.CensorLockYears - ClockEpsilon))
            {
                return;
            }

            if (candidate != null && candidate != current && Decide(w, o, civ, own, candidate.Id, cfg.OnThreshold, voters.Of(civ), out var switchMode))
            {
                TurnOff(w, civ, own, current, Label(switchMode));
                TurnOn(w, civ, own, candidate, Label(switchMode));
            }
            else if (!Decide(w, o, civ, own, current.Id, cfg.OffThreshold, voters.Of(civ), out var offMode))
            {
                TurnOff(w, civ, own, current, Label(offMode));
            }
        }

        internal const string Censorship = "censorship";

        /// <summary>A coup or a regime change ends censorship (even one locked in); the next review decides again.</summary>
        public static void Unlock(SimWorld w, CivState civ, string mode)
        {
            var def = civ.Policies.Contains(Censorship) ? Fixed.Catalog.ById(Censorship) : null;
            if (def != null)
            {
                TurnOff(w, civ, WarEngine.RegionsOf(w, civ.Id), def, mode);
            }
        }

        private static string Label(DecisionMode mode) => mode.ToString().ToLowerInvariant();

        private static void TurnOn(SimWorld w, CivState civ, IReadOnlyList<string> own, PolicyDef policy, string mode)
        {
            civ.Policies.Add(policy.Id);
            civ.Policies.Sort(StringComparer.Ordinal);
            w.PolicyMemory.OnSince[civ.Id + "|" + policy.Id] = w.Year;
            Record(w, civ, own, "on:" + policy.Id, mode);
        }

        private static void TurnOff(SimWorld w, CivState civ, IReadOnlyList<string> own, PolicyDef policy, string mode)
        {
            civ.Policies.Remove(policy.Id);
            w.PolicyMemory.OnSince.Remove(civ.Id + "|" + policy.Id);
            Record(w, civ, own, "off:" + policy.Id, mode);
        }

        private static void Record(SimWorld w, CivState civ, IReadOnlyList<string> own, string change, string mode)
        {
            var ev = TraitEngine.CivEvent(w, "civ.policy", civ, own);
            ev.TopInputs.Add(new CausalInput { Name = change, Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = "mode:" + mode, Contribution = 1 });
            w.Causality.AppendNew("civ", ev);
        }
    }
}
