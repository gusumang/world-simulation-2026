using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Earth.Contracts;
using Earth.Contracts.World;

namespace Earth.Core.Ideology
{
    public sealed class IdeologyDef
    {
        public string Id { get; set; } = "";

        public string NameKo { get; set; } = "";

        public string Category { get; set; } = "";

        public List<CivStage> Stages { get; set; } = new List<CivStage>();

        /// <summary>False for ideologies a society only reaches when opened to them (fascism, nazism).</summary>
        public bool Natural { get; set; } = true;

        /// <summary>Target value (0..1) per civilization field in <see cref="IdeologyAxes.Fields"/>.</summary>
        public SortedDictionary<string, double> Shape { get; set; } = new SortedDictionary<string, double>(StringComparer.Ordinal);
    }

    /// <summary>The ideologies, economies, values, religions and nationalisms a civilization can be classified as (plan 4e-1). Claude's draft; tunable.</summary>
    public sealed class IdeologyCatalog
    {
        public List<IdeologyDef> Ideologies { get; set; } = new List<IdeologyDef>();

        public IReadOnlyList<string> Categories
        {
            get { return Ideologies.Select(i => i.Category).Distinct().ToList(); }
        }

        public IdeologyDef? ById(string id)
        {
            return Ideologies.FirstOrDefault(i => i.Id == id);
        }

        /// <summary>Mean absolute difference between the shape and the civilization's fields.</summary>
        public static double Distance(IdeologyDef d, CivState civ)
        {
            return d.Shape.Average(kv => Math.Abs(IdeologyAxes.Get(civ, kv.Key) - kv.Value));
        }

        /// <summary>Mean absolute difference over the shape's leaning-axis fields only; null when the shape has none.</summary>
        public static double? Distance(IdeologyDef d, double[] leanings) => Distance(d.Shape, leanings);

        /// <summary>Mean absolute difference over the shape's leaning-axis fields only; null when the shape has none.</summary>
        public static double? Distance(IReadOnlyDictionary<string, double> shape, double[] leanings)
        {
            double sum = 0;
            var n = 0;
            for (var i = 0; i < IdeologyAxes.Names.Length; i++)
            {
                if (shape.TryGetValue(IdeologyAxes.Names[i], out var v))
                {
                    sum += Math.Abs(leanings[i] - v);
                    n++;
                }
            }

            return n == 0 ? (double?)null : sum / n;
        }

        /// <summary>Mean absolute difference over the fields both shapes define; null when they share none.</summary>
        public static double? Distance(IdeologyDef a, IdeologyDef b)
        {
            double sum = 0;
            var n = 0;
            foreach (var kv in a.Shape)
            {
                if (b.Shape.TryGetValue(kv.Key, out var v))
                {
                    sum += Math.Abs(kv.Value - v);
                    n++;
                }
            }

            return n == 0 ? (double?)null : sum / n;
        }

        /// <summary>The closest candidate of the category at the stage (natural, or listed in <paramref name="open"/>); null when none is within <paramref name="maxDistance"/>. Ties go to the earlier entry.</summary>
        public IdeologyDef? Classify(string category, CivStage stage, Func<IdeologyDef, double?> distance, IReadOnlyCollection<string> open, double maxDistance)
        {
            IdeologyDef? best = null;
            var bestDistance = double.MaxValue;
            foreach (var d in Ideologies)
            {
                if (d.Category != category || !d.Stages.Contains(stage) || !(d.Natural || open.Contains(d.Id)))
                {
                    continue;
                }

                var dist = distance(d);
                if (dist.HasValue && dist.Value < bestDistance)
                {
                    best = d;
                    bestDistance = dist.Value;
                }
            }

            return bestDistance > maxDistance ? null : best;
        }

        public static IdeologyCatalog Load(string path)
        {
            var catalog = JsonContracts.Load<IdeologyCatalog>(File.ReadAllText(path), path);
            var file = Path.GetFileName(path);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in catalog.Ideologies)
            {
                var where = "ideology '" + d.Id + "'";
                if (d.Id.Length == 0 || !ids.Add(d.Id))
                {
                    throw new ContractException(file, where + ": id is empty or repeated");
                }

                if (d.Stages.Count == 0)
                {
                    throw new ContractException(file, where + ": stages is empty");
                }

                foreach (var kv in d.Shape)
                {
                    if (Array.IndexOf(IdeologyAxes.Fields, kv.Key) < 0)
                    {
                        throw new ContractException(file, where + ": unknown shape field '" + kv.Key + "'");
                    }

                    if (!(kv.Value >= 0 && kv.Value <= 1))
                    {
                        throw new ContractException(file, where + ": shape " + kv.Key + " must be in [0,1], got " + kv.Value);
                    }
                }
            }

            return catalog;
        }

        public static IdeologyCatalog Default()
        {
            const CivStage P = CivStage.Prehistory, M = CivStage.Medieval, E = CivStage.EarlyModern, Mo = CivStage.Modern, C = CivStage.Contemporary, F = CivStage.Future;
            var all = new[] { P, M, E, Mo, C, F };
            var c = new IdeologyCatalog();
            void Add(string id, string ko, string category, CivStage[] stages, bool natural, params (string, double)[] shape)
            {
                var d = new IdeologyDef { Id = id, NameKo = ko, Category = category, Stages = stages.ToList(), Natural = natural };
                foreach (var (field, v) in shape)
                {
                    d.Shape[field] = v;
                }

                c.Ideologies.Add(d);
            }

            Add("tribal_tradition", "부족 전통주의", "ideology", new[] { P }, true, ("centralization", .2), ("participation", .6), ("hierarchy", .3), ("stateControl", .3));
            Add("divine_kingship", "왕권신수", "ideology", new[] { M, E }, true, ("centralization", .7), ("participation", .1), ("hierarchy", .8), ("tolerance", .3));
            Add("feudalism", "봉건주의", "ideology", new[] { M }, true, ("centralization", .25), ("participation", .15), ("hierarchy", .85));
            Add("conservatism", "보수주의", "ideology", new[] { E, Mo, C, F }, true, ("hierarchy", .6), ("tolerance", .4), ("participation", .45), ("stateControl", .45));
            Add("liberalism", "자유주의", "ideology", new[] { E, Mo, C, F }, true, ("participation", .75), ("tolerance", .7), ("stateControl", .25), ("hierarchy", .35), ("openness", .65));
            Add("social_democracy", "사회민주주의", "ideology", new[] { Mo, C, F }, true, ("participation", .75), ("stateControl", .55), ("tolerance", .65), ("hierarchy", .3));
            Add("socialism", "사회주의", "ideology", new[] { Mo, C, F }, true, ("stateControl", .75), ("hierarchy", .25), ("participation", .5), ("centralization", .65));
            Add("communism", "공산주의", "ideology", new[] { Mo, C, F }, true, ("stateControl", .9), ("centralization", .85), ("participation", .2), ("tolerance", .3), ("hierarchy", .3));
            Add("anarchism", "무정부주의", "ideology", new[] { Mo, C, F }, true, ("centralization", .1), ("hierarchy", .1), ("stateControl", .2), ("participation", .8));
            Add("fascism", "파시즘", "ideology", new[] { Mo, C, F }, false, ("centralization", .9), ("participation", .1), ("tolerance", .2), ("hierarchy", .7), ("stateControl", .6), ("expansionism", .8));
            Add("nazism", "나치즘", "ideology", new[] { Mo, C, F }, false, ("hierarchy", .95), ("tolerance", .05), ("expansionism", .9), ("participation", .05), ("centralization", .95), ("stateControl", .65));
            Add("communal_economy", "공유 경제", "economy", new[] { P }, true, ("stateControl", .3), ("commerce", .1));
            Add("manorial_economy", "장원 경제", "economy", new[] { M }, true, ("agrarian", .8), ("stateControl", .5));
            Add("mercantilism", "중상주의", "economy", new[] { E, Mo }, true, ("stateControl", .6), ("commerce", .4), ("openness", .4));
            Add("capitalism", "자본주의", "economy", new[] { E, Mo, C, F }, true, ("stateControl", .2), ("commerce", .5));
            Add("mixed_economy", "혼합경제", "economy", new[] { Mo, C, F }, true, ("stateControl", .5), ("commerce", .45));
            Add("planned_economy", "계획경제", "economy", new[] { Mo, C, F }, true, ("stateControl", .9), ("industry", .5));
            Add("tradition_first", "전통 중시", "values", all, true, ("hierarchy", .65), ("tolerance", .35));
            Add("individualism", "개인주의", "values", new[] { E, Mo, C, F }, true, ("participation", .7), ("tolerance", .7), ("hierarchy", .3));
            Add("collectivism", "집단주의", "values", all, true, ("centralization", .65), ("tolerance", .4), ("participation", .35));
            Add("theocratic_faith", "신정 종교", "religion", all, true, ("tolerance", .25), ("hierarchy", .7));
            Add("secularism", "세속주의", "religion", new[] { E, Mo, C, F }, true, ("tolerance", .7), ("hierarchy", .35));
            Add("nationalism", "민족주의", "nationalism", new[] { E, Mo, C, F }, true, ("expansionism", .7), ("openness", .3), ("tolerance", .35));
            Add("cosmopolitanism", "세계시민주의", "nationalism", new[] { E, Mo, C, F }, true, ("openness", .8), ("tolerance", .75), ("expansionism", .35));
            return c;
        }
    }
}
