using System;
using System.Collections.Generic;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Dynasties;
using Earth.Core.Rng;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Ideology
{
    public static partial class IdeologyEngine
    {
        public static double[]? LeaningsOf(Person? p)
        {
            return p == null || p.Leanings.Length == 0 ? null : p.Leanings;
        }

        /// <summary>
        /// A key person's leanings: the parents' mean (else the region's), pulled toward the region, plus noise. Pure function of the seed and the person's id
        /// (a throwaway random stream, so nothing is saved). A parent with a living idea seed halves the pull.
        /// </summary>
        public static double[] Roll(long seed, IdeologyConfig cfg, Person p, Person? father, Person? mother, double[] region, bool seeded)
        {
            var rng = RngStream.FromState(RngStream.Mix64(unchecked((ulong)seed) ^ StableHash.Fnv1a64("leaning:" + p.Id)));
            var parents = new List<double[]>(2);
            foreach (var parent in new[] { father, mother })
            {
                var l = LeaningsOf(parent);
                if (l != null)
                {
                    parents.Add(l);
                }
            }

            var pull = seeded ? cfg.PersonRegionPull / 2 : cfg.PersonRegionPull;
            var result = new double[IdeologyAxes.Names.Length];
            for (var i = 0; i < result.Length; i++)
            {
                var baseValue = region[i];
                if (parents.Count > 0)
                {
                    double sum = 0;
                    foreach (var l in parents)
                    {
                        sum += l[i];
                    }

                    baseValue = sum / parents.Count;
                }

                result[i] = PersonFactory.Clamp01(baseValue + pull * (region[i] - baseValue) + PersonFactory.Gaussian(rng) * cfg.PersonNoise);
            }

            return result;
        }

        private static void People(SimWorld w, SimOptions o, double years)
        {
            var cfg = o.IdeologyRules;
            var yearly = Math.Floor(w.Year) != Math.Floor(w.Year - years);
            foreach (var p in w.Living.Values)
            {
                if (p.Leanings.Length > 0)
                {
                    if (PersonFactory.Age(p, w.Year) < o.DynastyRules.MinorAge && RegionLeanings(w, p) is { } region)
                    {
                        var k = Math.Min(1, cfg.YouthDriftPerYear * years);
                        for (var i = 0; i < p.Leanings.Length; i++)
                        {
                            p.Leanings[i] += k * (region[i] - p.Leanings[i]);
                        }
                    }
                }
                else if (yearly && p.Active)
                {
                    EnsureLeanings(w, cfg, p);
                }
            }

            PullSeeds(w, cfg, years);
        }

        /// <summary>Gives a person without leanings their rolled ones: parents, their region's leanings (0.5s when it has none), and a living idea seed in a parent.</summary>
        internal static void EnsureLeanings(SimWorld w, IdeologyConfig cfg, Person p)
        {
            if (p.Leanings.Length > 0)
            {
                return;
            }

            var region = RegionLeanings(w, p);
            w.People.TryGetValue(p.FatherId ?? "", out var father);
            w.People.TryGetValue(p.MotherId ?? "", out var mother);
            if (region == null)
            {
                region = new double[IdeologyAxes.Names.Length];
                Array.Fill(region, 0.5);
            }

            p.Leanings = Roll(w.Seed, cfg, p, father, mother, region, HasSeed(w, father, w.Year) || HasSeed(w, mother, w.Year));
        }

        /// <summary>Each idea seed pulls its person's current region toward the person's value on the seed's axis; ended seeds, and those of the dead, are dropped.</summary>
        private static void PullSeeds(SimWorld w, IdeologyConfig cfg, double years)
        {
            if (w.IdeaSeeds.Count == 0)
            {
                return;
            }

            var k = Math.Min(1, cfg.SeedPullPerYear * years);
            foreach (var s in w.IdeaSeeds)
            {
                var axis = Array.IndexOf(IdeologyAxes.Names, s.Axis);
                if (axis >= 0 && w.Living.TryGetValue(s.PersonId, out var p) && p.Leanings.Length > 0 && RegionLeanings(w, p) is { } region)
                {
                    region[axis] += k * (p.Leanings[axis] - region[axis]);
                }
            }

            w.IdeaSeeds.RemoveAll(s => s.UntilYear <= w.Year || !w.Living.ContainsKey(s.PersonId));
        }

        /// <summary>The leanings of the region the person lives in; null when they have none yet.</summary>
        private static double[]? RegionLeanings(SimWorld w, Person p)
        {
            return p.RegionId != null && w.Regions.TryGetValue(p.RegionId, out var r) && r.Leanings.Length > 0 ? r.Leanings : null;
        }

        private static bool HasSeed(SimWorld w, Person? parent, double year)
        {
            if (w.IdeaSeeds.Count == 0)
            {
                return false;
            }

            return parent != null && w.IdeaSeeds.Exists(s => s.PersonId == parent.Id && s.UntilYear > year);
        }

        /// <summary>What a civ field drifts toward when no official ideology sets it (stage targets, political form, stage state control, else 0.5).</summary>
        public static double Fallback(SimOptions o, CivState civ, string field)
        {
            var stage = o.TraitRules.StageTargets[(int)civ.Stage];
            switch (field)
            {
                case "tolerance": return stage.Tolerance;
                case "hierarchy": return stage.Hierarchy;
                case "ruleOfLaw": return stage.RuleOfLaw;
                case "agrarian": return stage.Agrarian;
                case "commerce": return stage.Commerce;
                case "industry": return stage.Industry;
                case "centralization": return o.TraitRules.Forms.PoliticalById(civ.PoliticalSystem.Form)!.Centralization;
                case "participation": return o.TraitRules.Forms.PoliticalById(civ.PoliticalSystem.Form)!.Participation;
                case "stateControl": return o.IdeologyRules.StateControlStage[(int)civ.Stage];
                default: return 0.5;
            }
        }

        /// <summary>The leader's own leanings pull the six axis targets: target + tilt * (leaning - target). Axes the ideologies leave open start from the form's or stage's own target.</summary>
        private static void TiltToLeader(SimWorld w, SimOptions o, CivState civ, IdeologyTargets t)
        {
            if (!w.Leaders.TryGetValue(civ.Id, out var record) || !w.People.TryGetValue(record.PersonId, out var person))
            {
                return;
            }

            var l = LeaningsOf(person);
            if (l == null)
            {
                return;
            }

            for (var i = 0; i < IdeologyAxes.Names.Length; i++)
            {
                var name = IdeologyAxes.Names[i];
                if (!t.Fields.TryGetValue(name, out var target))
                {
                    target = Fallback(o, civ, name);
                }

                t.Fields[name] = target + o.IdeologyRules.LeaderTilt * (l[i] - target);
            }
        }
    }
}
