using System.IO;
using System.Linq;
using Earth.Contracts;
using Earth.Core.Decisions;
using Newtonsoft.Json.Linq;

namespace Earth.Core.Leaders
{
    /// <summary>
    /// A leader network plus what it was built for, in the same JSON layout as <see cref="WeightFile"/> (tools/train/train.py
    /// writes it). Loading refuses a file whose kind, input names or outputs differ from the current spec.
    /// </summary>
    public static class LeaderWeightFile
    {
        private sealed class Data
        {
            public string Tier { get; set; } = "";

            public string[] InputNames { get; set; } = new string[0];

            public string[] ActionIds { get; set; } = new string[0];

            public JObject Mlp { get; set; } = new JObject();
        }

        public static string Save(Mlp net, LeaderDecisionKind kind)
        {
            CheckShape(net, kind, "LeaderWeightFile.Save");
            return JsonContracts.Save(new Data
            {
                Tier = TierName(kind),
                InputNames = LeaderSpec.InputNames(kind),
                ActionIds = LeaderSpec.Outputs(kind),
                Mlp = JObject.Parse(net.ToJson()),
            });
        }

        public static Mlp Load(string json, LeaderDecisionKind kind)
        {
            const string source = "LeaderWeightFile";
            var d = JsonContracts.Load<Data>(json, source);
            if (d.Tier != TierName(kind))
            {
                throw new ContractException(source, "file is for '" + d.Tier + "', expected '" + TierName(kind) + "'");
            }

            if (!d.InputNames.SequenceEqual(LeaderSpec.InputNames(kind)))
            {
                throw new ContractException(source, "input names differ from the current " + kind + " spec");
            }

            if (!d.ActionIds.SequenceEqual(LeaderSpec.Outputs(kind)))
            {
                throw new ContractException(source, "outputs or their order differ from the current " + kind + " spec");
            }

            var net = Mlp.FromJson(d.Mlp.ToString());
            CheckShape(net, kind, source);
            return net;
        }

        public static void SaveToFile(string path, Mlp net, LeaderDecisionKind kind)
        {
            File.WriteAllText(path, Save(net, kind));
        }

        public static Mlp LoadFromFile(string path, LeaderDecisionKind kind)
        {
            return Load(File.ReadAllText(path), kind);
        }

        private static string TierName(LeaderDecisionKind kind)
        {
            return "Leader" + kind;
        }

        private static void CheckShape(Mlp net, LeaderDecisionKind kind, string source)
        {
            if (net.Shape.Inputs != LeaderSpec.InputNames(kind).Length || net.Shape.Outputs != LeaderSpec.Outputs(kind).Length)
            {
                throw new ContractException(source, "network shape does not match the " + kind + " spec");
            }
        }
    }
}
