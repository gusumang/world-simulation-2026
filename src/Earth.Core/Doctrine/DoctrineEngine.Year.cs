using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Decisions;
using Earth.Core.Dynasties;
using Earth.Core.Ideology;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Doctrine
{
    public static partial class DoctrineEngine
    {
        private const double Epsilon = 1e-9;

        private static readonly int VariableCount = Enum.GetValues(typeof(CoreVariable)).Length;

        private static readonly int Courage = Array.IndexOf(DecisionSpec.TraitNames, "trait_courage");

        private static readonly int Impulse = Array.IndexOf(DecisionSpec.TraitNames, "trait_impulse");

        /// <summary>Doctrines need traits (civ fields) and ideology (official ideologies, leanings).</summary>
        public static bool On(SimOptions o) => o.Doctrine && o.Traits && o.Ideology;

        public static void Tick(SimWorld w, SimOptions o, double years)
        {
            if (!On(o))
            {
                return;
            }

            w.DoctrineClock += years;
            while (w.DoctrineClock >= 1 - Epsilon)
            {
                w.DoctrineClock -= 1;
                Year(w, o);
            }
        }

        private static bool HasOfficial(CivState civ) => civ.Ideologies.Any(id => id != IdeologyEngine.None);

        private static void Year(SimWorld w, SimOptions o)
        {
            var cfg = o.DoctrineRules;
            var owners = new OwnerIndex(w);
            var live = new HashSet<string>(StringComparer.Ordinal);
            foreach (var civ in w.Civs.Values)
            {
                var own = owners.RegionsOf(civ.Id);
                if (!TraitEngine.Has(civ) || own.Count == 0 || !HasOfficial(civ))
                {
                    continue;
                }

                live.Add(civ.Id);

                if (!w.Doctrines.TryGetValue(civ.Id, out var doc))
                {
                    doc = new CivDoctrine();
                    w.Doctrines[civ.Id] = doc;
                }

                foreach (var id in doc.Ideologies.Keys.Where(k => !civ.Ideologies.Contains(k)).ToList())
                {
                    doc.Ideologies.Remove(id);
                }

                foreach (var id in civ.Ideologies.Where(id => id != IdeologyEngine.None && !doc.Ideologies.ContainsKey(id)))
                {
                    doc.Ideologies[id] = new IdeologyDoctrine();
                }

                var basis = IdeologyEngine.RegionAverage(w, own);
                doc.Split = Split(w, own, basis);
                Radicalize(w, o, civ, own, doc);
                foreach (var kv in doc.Ideologies)
                {
                    var def = o.IdeologyRules.Catalog.ById(kv.Key);
                    if (def == null)
                    {
                        continue;
                    }

                    var shape = Shape(w, o, civ, def);
                    var distance = IdeologyCatalog.Distance(shape, basis);
                    if (distance == null)
                    {
                        continue;
                    }

                    var d = kv.Value;
                    for (var i = 0; i < IdeologyAxes.Names.Length; i++)
                    {
                        if (shape.TryGetValue(IdeologyAxes.Names[i], out var v))
                        {
                            d.Offsets[i] = Math.Max(-cfg.MixMax, Math.Min(cfg.MixMax, d.Offsets[i] + cfg.MixRate * (1 - doc.Radical) * (basis[i] - v)));
                        }
                    }

                    var before = d.Grip;
                    d.Grip = PersonFactory.Clamp01(distance.Value > cfg.DeclineFree
                        ? d.Grip - cfg.DeclineRate * Math.Min(1, (distance.Value - cfg.DeclineFree) / cfg.DeclineFree)
                        : d.Grip + cfg.RecoverRate);
                    if ((before >= 0.5) != (d.Grip >= 0.5))
                    {
                        var ev = TraitEngine.CivEvent(w, d.Grip < 0.5 ? "civ.ideology_decline" : "civ.ideology_revival", civ, own);
                        ev.TopInputs.Add(new CausalInput { Name = "ideology:" + kv.Key, Contribution = 1 });
                        ev.TopInputs.Add(new CausalInput { Name = "distance", Contribution = distance.Value });
                        w.Causality.AppendNew("civ", ev);
                    }
                }
            }

            foreach (var id in w.Doctrines.Keys.Where(id => !live.Contains(id)).ToList())
            {
                w.Doctrines.Remove(id);
            }
        }

        /// <summary>Population-weighted mean over regions with leanings of their mean absolute gap to the basis.</summary>
        private static double Split(SimWorld w, IReadOnlyList<string> own, double[] basis)
        {
            double sum = 0;
            double pop = 0;
            foreach (var id in own)
            {
                var r = w.Regions[id];
                if (r.Leanings.Length == 0)
                {
                    continue;
                }

                sum += r.Population * r.Leanings.Select((l, i) => Math.Abs(l - basis[i])).Average();
                pop += r.Population;
            }

            return pop > 0 ? sum / pop : 0;
        }

        /// <summary>Adds the yearly unrest push of split leanings to every region of civs with a doctrine.</summary>
        public static void AddPushes(SimWorld w, DoctrineConfig cfg, Dictionary<string, double[]> pushes)
        {
            foreach (var region in w.Regions.Values)
            {
                if (region.OwnerCivId == null || !w.Doctrines.TryGetValue(region.OwnerCivId, out var doc))
                {
                    continue;
                }

                if (!pushes.TryGetValue(region.Id, out var push))
                {
                    push = new double[VariableCount];
                    pushes[region.Id] = push;
                }

                push[(int)CoreVariable.Unrest] += cfg.SplitUnrest * Math.Max(0, doc.Split - cfg.SplitFree);
            }
        }

        private static double Above(double x) => PersonFactory.Clamp01(2 * (x - 0.5));

        private static void Radicalize(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, CivDoctrine doc)
        {
            var cfg = o.DoctrineRules;
            var leader = o.Dynasties ? DynastyEffects.LeaderOf(w, civ.Id) : null;
            var a = leader == null ? 0 : ((DynastyEffects.Trait(leader, Courage) + DynastyEffects.Trait(leader, Impulse)) / 2 + leader.Ambition) / 2;
            var c = Math.Max(Above(WarEngine.Average(w, own, CoreVariable.Unrest)), Math.Max(civ.Memory.Humiliation, Above(WarEngine.Average(w, own, CoreVariable.FoodPrice))));
            var before = doc.Radical;
            doc.Radical = PersonFactory.Clamp01(a > 0.5 && c > 0 ? doc.Radical + cfg.RadicalRate * 2 * (a - 0.5) * c : doc.Radical - cfg.RadicalDecay);
            if ((before >= 0.5) != (doc.Radical >= 0.5))
            {
                var ev = TraitEngine.CivEvent(w, doc.Radical >= 0.5 ? "civ.radicalized" : "civ.deradicalized", civ, own);
                ev.TopInputs.Add(new CausalInput { Name = "aggression", Contribution = a });
                ev.TopInputs.Add(new CausalInput { Name = "crisis", Contribution = c });
                if (leader != null)
                {
                    ev.PersonIds.Add(leader.Id);
                }

                w.Causality.AppendNew("civ", ev);
            }
        }
    }
}
