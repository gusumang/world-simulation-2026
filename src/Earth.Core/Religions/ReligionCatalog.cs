using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Earth.Contracts;
using Earth.Contracts.World;

namespace Earth.Core.Religions
{
    public sealed class ReligionDef
    {
        public string Id { get; set; } = "";

        public string NameKo { get; set; } = "";

        /// <summary>The religion can only appear once a civ reaches this stage.</summary>
        public CivStage Stage { get; set; }

        /// <summary>Multiplier on a lineage's weight when picking the birthplace; a lineage not listed counts 1.</summary>
        public SortedDictionary<string, double> LineageAffinity { get; set; } = new SortedDictionary<string, double>(StringComparer.Ordinal);
    }

    /// <summary>The real-world religions that can emerge (plan 4e-3b). Claude's draft; tunable. Display only.</summary>
    public sealed class ReligionCatalog
    {
        public List<ReligionDef> Religions { get; set; } = new List<ReligionDef>();

        public ReligionDef? ById(string id)
        {
            return Religions.FirstOrDefault(r => r.Id == id);
        }

        /// <summary>Sum of lineage share times its affinity (1 when the religion lists none for that lineage), in ordinal key order.</summary>
        public static double LineageFactor(ReligionDef d, RegionState r)
        {
            double sum = 0;
            foreach (var key in r.Lineage.Shares.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                sum += r.Lineage.Shares[key] * (d.LineageAffinity.TryGetValue(key, out var a) ? a : 1.0);
            }

            return sum;
        }

        public static ReligionCatalog Load(string path)
        {
            var catalog = JsonContracts.Load<ReligionCatalog>(File.ReadAllText(path), path);
            var file = Path.GetFileName(path);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in catalog.Religions)
            {
                var where = "religion '" + r.Id + "'";
                if (r.Id.Length == 0 || !ids.Add(r.Id))
                {
                    throw new ContractException(file, where + ": id is empty or repeated");
                }

                foreach (var pair in r.LineageAffinity)
                {
                    if (double.IsNaN(pair.Value) || double.IsInfinity(pair.Value) || pair.Value <= 0)
                    {
                        throw new ContractException(file, where + ": affinity for '" + pair.Key + "' must be a finite number > 0, got " + pair.Value);
                    }
                }
            }

            return catalog;
        }

        public static ReligionCatalog Default()
        {
            var c = new ReligionCatalog();
            void Add(string id, string ko, CivStage stage, params (string lineage, double mult)[] affinity)
            {
                var d = new ReligionDef { Id = id, NameKo = ko, Stage = stage };
                foreach (var (lineage, mult) in affinity)
                {
                    d.LineageAffinity[lineage] = mult;
                }

                c.Religions.Add(d);
            }

            Add("hinduism", "힌두교", CivStage.Medieval, ("south_asian", 3));
            Add("judaism", "유대교", CivStage.Medieval, ("middle_eastern", 2));
            Add("buddhism", "불교", CivStage.Medieval, ("east_asian", 3), ("south_asian", 2));
            Add("confucianism", "유교(전통 신앙)", CivStage.Medieval, ("east_asian", 3));
            Add("taoism", "도교", CivStage.Medieval, ("east_asian", 3));
            Add("christianity", "기독교", CivStage.Medieval, ("west_eurasian", 3), ("middle_eastern", 1.5));
            Add("islam", "이슬람", CivStage.Medieval, ("middle_eastern", 3), ("south_asian", 1.5));
            Add("sikhism", "시크교", CivStage.EarlyModern, ("south_asian", 2));
            return c;
        }
    }
}
