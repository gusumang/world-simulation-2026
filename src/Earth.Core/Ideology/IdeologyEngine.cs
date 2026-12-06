using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Doctrine;
using Earth.Core.Dynasties;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Ideology
{
    public sealed class IdeologyTargets
    {
        public SortedDictionary<string, double> Fields { get; } = new SortedDictionary<string, double>(StringComparer.Ordinal);

        public double LegitimacyCut { get; set; }
    }

    /// <summary>
    /// Ideology (plan 4e-1): civs are classified once from their actual values, regions hold leanings that follow the
    /// owner's actual values, and a gap between leanings and the official ideology raises unrest.
    /// </summary>
    public static partial class IdeologyEngine
    {
        public const string None = "none";

        private const string OfficialCategory = "ideology";

        public static readonly IdeologyConfig Fixed = new IdeologyConfig();

        private static readonly int VariableCount = Enum.GetValues(typeof(CoreVariable)).Length;

        public static IReadOnlyCollection<string> OpenOf(SimWorld w, string civId)
        {
            return w.OpenIdeologies.TryGetValue(civId, out var open) ? open : (IReadOnlyCollection<string>)Array.Empty<string>();
        }

        public static void Tick(SimWorld w, SimOptions o, double years)
        {
            if (!(o.Ideology && o.Traits) || years <= 0)
            {
                return;
            }

            var cfg = o.IdeologyRules;
            var k = Math.Min(1, years / cfg.RegionGenerationYears);
            var owners = new OwnerIndex(w);
            foreach (var civ in w.Civs.Values)
            {
                var own = owners.RegionsOf(civ.Id);
                if (!TraitEngine.Has(civ) || own.Count == 0)
                {
                    continue;
                }

                if (civ.Ideologies.Count == 0)
                {
                    Classify(w, cfg, civ, own);
                }

                var values = IdeologyAxes.Of(civ);
                foreach (var id in own)
                {
                    var region = w.Regions[id];
                    SeedLeanings(region, values);
                    var l = region.Leanings;
                    for (var i = 0; i < l.Length; i++)
                    {
                        l[i] += k * (values[i] - l[i]);
                    }

                    var unrest = WarEngine.Var(region, CoreVariable.Unrest);
                    if (unrest > 0.5)
                    {
                        var d = cfg.UnrestParticipation * years * (unrest - 0.5);
                        l[IdeologyAxes.ParticipationIndex] = PersonFactory.Clamp01(l[IdeologyAxes.ParticipationIndex] + d);
                        l[IdeologyAxes.HierarchyIndex] = PersonFactory.Clamp01(l[IdeologyAxes.HierarchyIndex] - d);
                    }
                }
            }

            if (o.Dynasties)
            {
                People(w, o, years);
            }
        }

        /// <summary>A region without leanings starts from a copy of <paramref name="values"/>.</summary>
        internal static void SeedLeanings(RegionState region, double[] values)
        {
            if (region.Leanings.Length == 0)
            {
                region.Leanings = (double[])values.Clone();
            }
        }

        private static void Classify(SimWorld w, IdeologyConfig cfg, CivState civ, IReadOnlyList<string> own)
        {
            var open = OpenOf(w, civ.Id);
            foreach (var category in cfg.Catalog.Categories)
            {
                var def = cfg.Catalog.Classify(category, civ.Stage, d => IdeologyCatalog.Distance(d, civ), open, cfg.ClassifyMaxDistance);
                if (def != null)
                {
                    civ.Ideologies.Add(def.Id);
                }
            }

            if (civ.Ideologies.Count == 0)
            {
                civ.Ideologies.Add(None);
            }

            Record(w, civ, own, Array.Empty<string>(), null);
        }

        /// <summary>
        /// A coup or regime change may change the official ideologies: per category the current one stays unless the basis leaning is farther
        /// than <see cref="IdeologyConfig.ClassifyMaxDistance"/> from it, then the category is classified again from the basis (empty when nothing fits).
        /// Does nothing for a civ that has not been classified yet.
        /// </summary>
        public static void Reclassify(SimWorld w, IdeologyConfig cfg, CivState civ, IReadOnlyList<string> own, double[] basis, string causeId)
        {
            if (civ.Ideologies.Count == 0)
            {
                return;
            }

            var before = civ.Ideologies.ToList();
            var open = OpenOf(w, civ.Id);
            var after = new List<string>();
            foreach (var category in cfg.Catalog.Categories)
            {
                var current = before.Select(id => cfg.Catalog.ById(id)).FirstOrDefault(d => d != null && d.Category == category);
                var distance = current == null ? null : IdeologyCatalog.Distance(current, basis);
                if (current != null && (distance == null || distance.Value <= cfg.ClassifyMaxDistance))
                {
                    after.Add(current.Id);
                    continue;
                }

                var def = cfg.Catalog.Classify(category, civ.Stage, d => IdeologyCatalog.Distance(d, basis), open, cfg.ClassifyMaxDistance);
                if (def != null)
                {
                    after.Add(def.Id);
                }
            }

            if (after.Count == 0)
            {
                after.Add(None);
            }

            if (after.SequenceEqual(before))
            {
                return;
            }

            civ.Ideologies.Clear();
            civ.Ideologies.AddRange(after);
            Record(w, civ, own, before, causeId);
        }

        private static void Record(SimWorld w, CivState civ, IReadOnlyList<string> own, IEnumerable<string> from, string? causeId)
        {
            var ev = TraitEngine.CivEvent(w, "civ.ideology", civ, own);
            foreach (var id in from)
            {
                ev.TopInputs.Add(new CausalInput { Name = "from:" + id, Contribution = 1 });
            }

            foreach (var id in civ.Ideologies)
            {
                ev.TopInputs.Add(new CausalInput { Name = "to:" + id, Contribution = 1 });
            }

            if (causeId != null)
            {
                ev.CauseIds.Add(causeId);
            }

            w.Causality.AppendNew("civ", ev);
        }

        /// <summary>Population-weighted average of the region leanings (6 axes); 0.5 everywhere when nobody lives there. Regions without leanings count as 0.5.</summary>
        public static double[] RegionAverage(SimWorld w, IReadOnlyList<string> own)
        {
            var sum = new double[IdeologyAxes.Names.Length];
            double pop = 0;
            foreach (var id in own)
            {
                var r = w.Regions[id];
                for (var i = 0; i < sum.Length; i++)
                {
                    sum[i] += r.Population * (r.Leanings.Length > i ? r.Leanings[i] : 0.5);
                }

                pop += r.Population;
            }

            for (var i = 0; i < sum.Length; i++)
            {
                sum[i] = pop > 0 ? sum[i] / pop : 0.5;
            }

            return sum;
        }

        /// <summary>
        /// Weighted mean distance between the leanings and the civ's official ideologies (0 when it has none). With doctrines each
        /// ideology's distance is to its effective shape and is scaled by its grip.
        /// </summary>
        public static double Mismatch(SimWorld w, SimOptions o, CivState civ, double[] leanings)
        {
            var cfg = o.IdeologyRules;
            double total = 0;
            double weight = 0;
            foreach (var id in civ.Ideologies)
            {
                var def = cfg.Catalog.ById(id);
                var distance = def == null ? null : IdeologyCatalog.Distance(DoctrineEngine.Shape(w, o, civ, def), leanings);
                if (distance == null)
                {
                    continue;
                }

                var wt = def!.Category == OfficialCategory ? cfg.IdeologyCategoryWeight : 1;
                total += wt * DoctrineEngine.Grip(w, civ, id) * distance.Value;
                weight += wt;
            }

            return weight > 0 ? total / weight : 0;
        }

        /// <summary>Adds the yearly pushes of ideology mismatch and state control to the regions of civs that have an ideology.</summary>
        public static void AddPushes(SimWorld w, SimOptions o, Dictionary<string, double[]> pushes)
        {
            var cfg = o.IdeologyRules;
            foreach (var region in w.Regions.Values)
            {
                var civ = region.OwnerCivId == null ? null : w.Civ(region.OwnerCivId);
                if (civ == null || civ.Ideologies.Count == 0)
                {
                    continue;
                }

                if (!pushes.TryGetValue(region.Id, out var push))
                {
                    push = new double[VariableCount];
                    pushes[region.Id] = push;
                }

                if (region.Leanings.Length > 0)
                {
                    push[(int)CoreVariable.Unrest] += cfg.MismatchUnrest * Math.Max(0, Mismatch(w, o, civ, region.Leanings) - cfg.MismatchFree) / (1 - cfg.MismatchFree);
                }

                var control = civ.Economy.StateControl - 0.5;
                push[(int)CoreVariable.Trade] -= cfg.ControlTrade * control;
                push[(int)CoreVariable.Stability] += cfg.ControlStability * control;
                if (civ.Stage >= CivStage.Modern)
                {
                    push[(int)CoreVariable.Technology] -= cfg.ControlTech * control;
                }
            }
        }

        /// <summary>What the official ideologies pull a civ's fields toward, and how much a gap to the regions' leanings costs legitimacy.</summary>
        public static IdeologyTargets Targets(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<string> own, double trade, double foodPrice)
        {
            var cfg = o.IdeologyRules;
            var sums = new SortedDictionary<string, (double Sum, int N)>(StringComparer.Ordinal);
            var doctrine = w.Doctrines.ContainsKey(civ.Id);
            foreach (var id in civ.Ideologies)
            {
                var def = cfg.Catalog.ById(id);
                if (def == null)
                {
                    continue;
                }

                // With a doctrine the ideology's share is fb + grip * (effective - fb); without one the catalog value as before.
                var grip = DoctrineEngine.Grip(w, civ, id);
                foreach (var kv in DoctrineEngine.Shape(w, o, civ, def))
                {
                    var fb = doctrine ? Fallback(o, civ, kv.Key) : 0;
                    sums.TryGetValue(kv.Key, out var s);
                    sums[kv.Key] = (s.Sum + (doctrine ? fb + grip * (kv.Value - fb) : kv.Value), s.N + 1);
                }
            }

            var t = new IdeologyTargets();
            foreach (var kv in sums)
            {
                t.Fields[kv.Key] = kv.Value.Sum / kv.Value.N;
            }

            var control = t.Fields.TryGetValue("stateControl", out var shape) ? shape : Fallback(o, civ, "stateControl");
            t.Fields["stateControl"] = PersonFactory.Clamp01(control - cfg.StateControlTrade * Math.Max(0, trade - 0.5) * 2 + cfg.StateControlCrisis * Math.Max(0, foodPrice - 0.5) * 2);
            t.LegitimacyCut = cfg.MismatchLegitimacy * Math.Max(0, Mismatch(w, o, civ, RegionAverage(w, own)) - cfg.MismatchFree);
            TiltToLeader(w, o, civ, t);
            return t;
        }

        /// <summary>How much two civilizations' official ideologies pull them together (+) or apart (-) in war and alliance; 0 unless both have one.</summary>
        public static double Affinity(CivState? a, CivState? b)
        {
            if (a == null || b == null || a.Ideologies.Count == 0 || b.Ideologies.Count == 0)
            {
                return 0;
            }

            var distance = OfficialDistance(a, b);
            return distance.HasValue ? -Fixed.RivalryWeight * (distance.Value - Fixed.RivalryNeutral) : 0;
        }

        /// <summary>Distance between two civilizations' official ideologies; null unless both have one.</summary>
        public static double? OfficialDistance(CivState a, CivState b)
        {
            var da = Official(a);
            var db = Official(b);
            return da == null || db == null ? null : IdeologyCatalog.Distance(da, db);
        }

        private static IdeologyDef? Official(CivState civ) => OfficialOf(Fixed, civ);

        /// <summary>The civ's official ideology of category "ideology"; null when it has none.</summary>
        public static IdeologyDef? OfficialOf(IdeologyConfig cfg, CivState civ)
        {
            foreach (var id in civ.Ideologies)
            {
                var def = cfg.Catalog.ById(id);
                if (def != null && def.Category == OfficialCategory)
                {
                    return def;
                }
            }

            return null;
        }
    }
}
