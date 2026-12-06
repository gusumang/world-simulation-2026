using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.World;
using Earth.Core.Leaders;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Factions
{
    public static partial class FactionEngine
    {
        private static double Excess(double level) => Policies.PolicyEngine.Excess(level);

        /// <summary>How much the people of each region back each faction: closeness of leanings, hard times held against the ruling faction, exposed scandals. Shares sum to 1.</summary>
        public static void ComputeSupport(SimWorld w, FactionConfig cfg, CivState civ, IReadOnlyList<string> own, CivFactions cf, double sharpness)
        {
            if (cf.List.Count == 1)
            {
                cf.List[0].Support = 1;
                return;
            }

            var ruling = Ruling(cf);
            var totals = new double[cf.List.Count];
            double population = 0;
            var scores = new double[cf.List.Count];
            var shares = new double[cf.List.Count];
            foreach (var id in own)
            {
                var r = w.Regions[id];
                if (r.Population <= 0)
                {
                    continue;
                }

                var lean = r.Leanings.Length == Neutral.Length ? r.Leanings : Neutral;
                var hardTimes = (Excess(WarEngine.Var(r, CoreVariable.Unrest)) + Excess(WarEngine.Var(r, CoreVariable.FoodPrice)) + Excess(r.Crime)) / 3;
                for (var i = 0; i < cf.List.Count; i++)
                {
                    var f = cf.List[i];
                    scores[i] = (-cfg.DistanceWeight * Distance(lean, f.Leanings) - (f == ruling ? cfg.RecordWeight * hardTimes : 0)
                        - (w.Year < f.ScandalUntil ? cfg.ScandalPenalty : 0)) * sharpness;
                }

                var top = scores.Max();
                double sum = 0;
                for (var i = 0; i < scores.Length; i++)
                {
                    shares[i] = Math.Exp(scores[i] - top);
                    sum += shares[i];
                }

                for (var i = 0; i < scores.Length; i++)
                {
                    totals[i] += r.Population * shares[i] / sum;
                }

                population += r.Population;
            }

            for (var i = 0; i < cf.List.Count; i++)
            {
                cf.List[i].Support = population > 0 ? totals[i] / population : 1.0 / cf.List.Count;
            }
        }

        /// <summary>The ruling faction's threat (falling support or a recent exposed crime), and the support reference point every <see cref="FactionConfig.DropYears"/>.</summary>
        public static void UpdateThreat(SimWorld w, FactionConfig cfg, CivFactions cf)
        {
            var ruling = Ruling(cf);
            if (cf.Hidden || ruling == null)
            {
                cf.Threat = 0;
                return;
            }

            var drop = cf.MarkYear.HasValue ? LeaderEngine.Clamp01((cf.MarkSupport - ruling.Support) / cfg.DropScale) : 0;
            var exposed = ruling.ExposedYear.HasValue && w.Year - ruling.ExposedYear.Value < cfg.ExposureMemoryYears ? 1 : 0;
            cf.Threat = Math.Max(drop, exposed);
            if (!cf.MarkYear.HasValue || w.Year - cf.MarkYear.Value >= cfg.DropYears - Epsilon)
            {
                cf.MarkYear = w.Year;
                cf.MarkSupport = ruling.Support;
            }
        }

        /// <summary>Where press freedom drifts: set by the official ideology if it names a value (lowest wins), else the stage base × (participation + tolerance)/2; censorship cuts it.</summary>
        public static double PressTarget(FactionConfig cfg, CivState civ)
        {
            var set = civ.Ideologies.Where(cfg.PressByIdeology.ContainsKey).Select(id => cfg.PressByIdeology[id]).ToList();
            var target = set.Count > 0 ? set.Min()
                : cfg.PressBase[civ.Stage] * (civ.PoliticalSystem.Participation + civ.Society.Tolerance) / 2;
            return civ.Policies.Contains(Policies.PolicyEngine.Censorship) ? target * cfg.CensorshipPressFactor : target;
        }

        private static void DriftPress(FactionConfig cfg, CivState civ)
        {
            var s = civ.Society;
            s.PressFreedom = LeaderEngine.Clamp01(s.PressFreedom + cfg.PressDrift * (PressTarget(cfg, civ) - s.PressFreedom));
        }
    }
}
