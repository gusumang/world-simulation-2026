using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Bonds;
using Earth.Core.Civilization;
using Earth.Core.Dynasties;
using Earth.Core.Leaders;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Factions
{
    public static partial class FactionEngine
    {
        /// <summary>
        /// One year of crime between rival factions of a civ whose factions show: before the modern stage a member of the rival faction is killed, later it is graft.
        /// A free press exposes it; the exposed faction loses support for a while, and legitimacy if it rules.
        /// </summary>
        public static void Crimes(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, CivFactions cf)
        {
            if (cf.Hidden || cf.List.Count < 2)
            {
                return;
            }

            var cfg = o.FactionRules;
            var early = civ.Stage < CivStage.Modern;
            var rng = w.Rng.Get("factions:" + civ.Id);
            for (var i = 0; i < cf.List.Count; i++)
            {
                for (var j = i + 1; j < cf.List.Count; j++)
                {
                    var a = cf.List[i];
                    var b = cf.List[j];
                    var rate = cfg.CrimeRate * Distance(Anchor(w, a), Anchor(w, b)) / 0.5 * (early ? cfg.CrimeEarlyFactor : cfg.CrimeModernFactor);
                    if (rng.NextDouble() >= 1 - Math.Exp(-rate))
                    {
                        continue;
                    }

                    var side = rng.NextDouble();
                    var pick = rng.NextDouble();
                    var pick2 = rng.NextDouble();
                    var expose = rng.NextDouble();
                    var culprit = side < 0.5 ? a : b;
                    var target = culprit == a ? b : a;
                    Commit(w, o, civ, own, cf, culprit, target, early, pick, pick2, expose < civ.Society.PressFreedom);
                }
            }
        }

        private static double[] Anchor(SimWorld w, Faction f) => w.People.TryGetValue(f.AnchorId, out var p) ? Lean(p) : f.Leanings;

        private static void Commit(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, CivFactions cf, Faction culprit, Faction target, bool early,
            double pick, double pick2, bool exposed)
        {
            var now = w.Year;
            Person? victim = null;
            Person? killer = null;
            if (early)
            {
                var victims = Living(w, target).Where(p => p.Id != cf.LeaderId && p.Id != target.AnchorId).ToList();
                if (victims.Count == 0 && target.AnchorId != cf.LeaderId && w.Living.TryGetValue(target.AnchorId, out var anchor))
                {
                    victims.Add(anchor);
                }

                var killers = Living(w, culprit).Where(p => p.Id != cf.LeaderId).ToList();
                if (victims.Count == 0 || killers.Count == 0)
                {
                    return;
                }

                victim = victims[Math.Min((int)(pick * victims.Count), victims.Count - 1)];
                var v = victim;
                killer = o.Bonds
                    ? killers.OrderBy(p => BondEngine.Opinion(w, o.BondRules, p.Id, v.Id)).ThenBy(p => p.Id, StringComparer.Ordinal).First()
                    : killers[Math.Min((int)(pick2 * killers.Count), killers.Count - 1)];
            }

            var ev = TraitEngine.CivEvent(w, "civ.faction_crime", civ, own);
            ev.TopInputs.Add(new CausalInput { Name = "faction:" + culprit.Id, Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = early ? "kind:killing" : "kind:graft", Contribution = 1 });
            ev.TopInputs.Add(new CausalInput { Name = exposed ? "exposed:true" : "exposed:false", Contribution = 1 });
            w.Causality.AppendNew("civ", ev);

            if (victim != null)
            {
                var death = DynastyEngine.Kill(w, victim, now, "faction_strife", new[] { ev.Id }, killer);
                BondEngine.OnKilled(w, o, killer, victim, death.Id);
            }

            if (exposed)
            {
                culprit.ScandalUntil = now + o.FactionRules.ScandalYears;
                culprit.ExposedYear = now;
                if (culprit == Ruling(cf))
                {
                    civ.PoliticalSystem.Legitimacy = LeaderEngine.Clamp01(civ.PoliticalSystem.Legitimacy - o.FactionRules.ScandalLegitimacy);
                }
            }
        }

        /// <summary>Living members of the faction, in id order.</summary>
        private static List<Person> Living(SimWorld w, Faction f)
        {
            var list = new List<Person>();
            foreach (var id in f.Members)
            {
                if (w.Living.TryGetValue(id, out var p))
                {
                    list.Add(p);
                }
            }

            return list;
        }
    }
}
