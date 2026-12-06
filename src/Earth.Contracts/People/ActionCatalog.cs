using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Earth.Contracts.World;

namespace Earth.Contracts.People
{
    /// <summary>Root object of shared/data/action-catalog.json. Catalog order is the network's output order: only append.</summary>
    public sealed class ActionCatalog
    {
        public List<ActionDef> Actions { get; set; } = new List<ActionDef>();

        public int Count => Actions.Count;

        public int IndexOf(string id)
        {
            return Actions.FindIndex(a => a.Id == id);
        }

        public string[] Ids()
        {
            return Actions.Select(a => a.Id).ToArray();
        }

        public string[] AvailableAt(CivStage stage)
        {
            return Actions.Where(a => a.MinStage <= stage).Select(a => a.Id).ToArray();
        }
    }

    public static class ActionCatalogLoader
    {
        private static readonly Regex IdPattern = new Regex("^[a-z][a-z0-9_]*$");

        public static ActionCatalog Load(string json, string sourceName)
        {
            var catalog = JsonContracts.Load<ActionCatalog>(json, sourceName);
            if (catalog.Actions.Count == 0)
            {
                throw new ContractException(sourceName, "action catalog is empty");
            }

            var seen = new HashSet<string>();
            foreach (var a in catalog.Actions)
            {
                if (!IdPattern.IsMatch(a.Id))
                {
                    throw new ContractException(sourceName, "action id '" + a.Id + "' must be lower snake_case");
                }

                if (!seen.Add(a.Id))
                {
                    throw new ContractException(sourceName, "duplicate action id '" + a.Id + "'");
                }

                if (string.IsNullOrWhiteSpace(a.NameKo))
                {
                    throw new ContractException(sourceName, "action '" + a.Id + "' has an empty nameKo");
                }

                foreach (var kv in a.Affinity)
                {
                    if (double.IsNaN(kv.Value) || double.IsInfinity(kv.Value) || kv.Value < 0)
                    {
                        throw new ContractException(sourceName, "action '" + a.Id + "' affinity '" + kv.Key + "' must be a finite number >= 0");
                    }
                }
            }

            return catalog;
        }
    }
}
