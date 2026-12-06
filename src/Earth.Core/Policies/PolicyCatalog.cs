using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Earth.Contracts;
using Earth.Contracts.World;

namespace Earth.Core.Policies
{
    public sealed class PolicyDef
    {
        public string Id { get; set; } = "";

        public string NameKo { get; set; } = "";

        /// <summary>At most one policy of a group is in force; a policy alone in its group is simply on or off.</summary>
        public string Group { get; set; } = "";

        /// <summary>Stages that may hold this policy. Empty = every stage.</summary>
        public List<CivStage> Stages { get; set; } = new List<CivStage>();

        /// <summary>Label only (slavery): no engine turns it on or off and it has no effect.</summary>
        public bool Display { get; set; }
    }

    /// <summary>The policies a civilization can hold (plan 4e-2). Claude's draft; tunable.</summary>
    public sealed class PolicyCatalog
    {
        public List<PolicyDef> Policies { get; set; } = new List<PolicyDef>();

        public IReadOnlyList<string> Groups
        {
            get { return Policies.Select(p => p.Group).Distinct().ToList(); }
        }

        public PolicyDef? ById(string id)
        {
            return Policies.FirstOrDefault(p => p.Id == id);
        }

        public IEnumerable<PolicyDef> InGroup(string group)
        {
            return Policies.Where(p => p.Group == group);
        }

        public static PolicyCatalog Load(string path)
        {
            var catalog = JsonContracts.Load<PolicyCatalog>(File.ReadAllText(path), path);
            var file = Path.GetFileName(path);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in catalog.Policies)
            {
                var where = "policy '" + p.Id + "'";
                if (p.Id.Length == 0 || !ids.Add(p.Id))
                {
                    throw new ContractException(file, where + ": id is empty or repeated");
                }

                if (p.Group.Length == 0)
                {
                    throw new ContractException(file, where + ": group is empty");
                }
            }

            return catalog;
        }

        public static PolicyCatalog Default()
        {
            var c = new PolicyCatalog();
            void Add(string id, string ko, string group, bool display = false)
            {
                c.Policies.Add(new PolicyDef { Id = id, NameKo = ko, Group = group, Display = display });
            }

            Add("mobilization", "동원령", "war_posture");
            Add("peace_first", "평화 우선", "war_posture");
            Add("conscription", "징병제", "conscription");
            Add("protectionism", "보호무역", "trade_stance");
            Add("free_trade", "자유무역", "trade_stance");
            Add("refugee_welcome", "난민 수용", "refugees");
            Add("refugee_refusal", "난민 거부", "refugees");
            Add("ration_relief", "배급·구호", "ration");
            Add("crackdown", "치안 강화", "crackdown");
            Add("slavery", "노예제", "slavery", true);
            Add("censorship", "검열", "press");
            return c;
        }
    }
}
