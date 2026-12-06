using System.IO;
using System.Linq;
using Earth.Contracts;
using Earth.Contracts.People;
using Newtonsoft.Json.Linq;

namespace Earth.Core.Decisions
{
    /// <summary>
    /// A network plus what it was built for. Loading refuses a file whose tier, input names or action ids (in catalog order)
    /// differ from the current ones, so old or foreign weights cannot silently drive the wrong outputs.
    /// </summary>
    public static class WeightFile
    {
        private sealed class Data
        {
            public string Tier { get; set; } = "";

            public string[] InputNames { get; set; } = new string[0];

            public string[] ActionIds { get; set; } = new string[0];

            public JObject Mlp { get; set; } = new JObject();
        }

        public static string Save(Mlp net, DecisionTier tier, ActionCatalog catalog)
        {
            CheckShape(net, tier, catalog, "WeightFile.Save");
            return JsonContracts.Save(new Data
            {
                Tier = tier.ToString(),
                InputNames = DecisionSpec.InputNames(tier),
                ActionIds = catalog.Ids(),
                Mlp = JObject.Parse(net.ToJson()),
            });
        }

        public static Mlp Load(string json, DecisionTier tier, ActionCatalog catalog)
        {
            const string source = "WeightFile";
            var d = JsonContracts.Load<Data>(json, source);
            if (d.Tier != tier.ToString())
            {
                throw new ContractException(source, "file is for tier '" + d.Tier + "', expected '" + tier + "'");
            }

            if (!d.InputNames.SequenceEqual(DecisionSpec.InputNames(tier)))
            {
                throw new ContractException(source, "input names differ from the current " + tier + " spec");
            }

            if (!d.ActionIds.SequenceEqual(catalog.Ids()))
            {
                throw new ContractException(source, "action ids or their order differ from the current catalog");
            }

            var net = Mlp.FromJson(d.Mlp.ToString());
            CheckShape(net, tier, catalog, source);
            return net;
        }

        public static void SaveToFile(string path, Mlp net, DecisionTier tier, ActionCatalog catalog)
        {
            File.WriteAllText(path, Save(net, tier, catalog));
        }

        public static Mlp LoadFromFile(string path, DecisionTier tier, ActionCatalog catalog)
        {
            return Load(File.ReadAllText(path), tier, catalog);
        }

        private static void CheckShape(Mlp net, DecisionTier tier, ActionCatalog catalog, string source)
        {
            if (net.Shape.Inputs != DecisionSpec.InputNames(tier).Length || net.Shape.Outputs != catalog.Count)
            {
                throw new ContractException(source, "network shape does not match the " + tier + " spec and the action catalog");
            }
        }
    }
}
