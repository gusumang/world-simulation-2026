using System;
using Earth.Contracts;
using Earth.Core.Rng;
using Earth.Contracts.People;

namespace Earth.Core.Decisions
{
    /// <summary>
    /// Personality-based starting weights (design §12-2: the fallback until training replaces them).
    /// The first 8 units of each hidden layer carry named features (food need, tiredness, threat, fight, faith,
    /// sociability, work, curiosity); the output layer maps features to actions. All other weights get small seeded noise.
    /// </summary>
    public static class DesignWeights
    {
        private const double InputGain = 4.0;
        private const double PassGain = 1.2;
        private const double Noise = 0.05;

        private const int Food = 0, Rest = 1, Threat = 2, Fight = 3, Faith = 4, Social = 5, Work = 6, Curious = 7, FeatureCount = 8;

        private static readonly string[] FeatureNames = { "food", "rest", "threat", "fight", "faith", "social", "work", "curious" };

        public static Mlp Create(DecisionTier tier, ulong seed, ActionCatalog catalog)
        {
            var net = Mlp.Zeros(DecisionSpec.DefaultShape(tier, catalog));
            var rng = RngStream.FromState(seed ^ StableHash.Fnv1a64("design:" + tier));
            for (var l = 0; l < 4; l++)
            {
                for (var i = 0; i < net.Weights[l].Length; i++)
                {
                    net.Weights[l][i] = (rng.NextDouble() * 2 - 1) * Noise;
                }
            }

            var names = DecisionSpec.InputNames(tier);
            var inN = names.Length;

            void Feature(int f, double bias, params (string name, double w)[] terms)
            {
                var row = f * inN;
                foreach (var (name, w) in terms)
                {
                    net.Weights[0][row + Array.IndexOf(names, name)] = w * InputGain;
                    bias -= 0.5 * w;
                }

                net.Biases[0][f] = bias * InputGain;
            }

            // Extra inputs are 0 when absent, so they add weight without shifting the bias.
            void Extra(int f, string name, double w)
            {
                net.Weights[0][f * inN + Array.IndexOf(names, name)] = w * InputGain;
            }

            Feature(Food, 0, ("hunger", 1.0));
            Feature(Rest, 0, ("fatigue", 1.0));
            Feature(Threat, 0, ("safety", -1.0));
            Feature(Fight, 0, ("trait_courage", 0.5), ("safety", -0.5));
            Feature(Faith, 0, ("trait_faith", 1.0));
            Feature(Social, 0, ("trait_sociability", 0.5), ("social", 0.5));
            Feature(Work, 0, ("trait_diligence", 1.0));
            Feature(Curious, 0, ("trait_curiosity", 1.0));

            Extra(Food, "weather", 0.5);
            Extra(Threat, "neighbor_threat", 1.0);
            Extra(Fight, "neighbor_threat", 0.5);
            Extra(Curious, "rumor", 0.5);
            Extra(Social, "rumor", 0.5);

            for (var l = 1; l <= 2; l++)
            {
                var n = net.Shape.Hidden[l - 1];
                for (var f = 0; f < FeatureCount; f++)
                {
                    net.Weights[l][f * n + f] = PassGain;
                }
            }

            var h3 = net.Shape.Hidden[2];
            for (var o = 0; o < catalog.Count; o++)
            {
                var def = catalog.Actions[o];
                foreach (var kv in def.Affinity)
                {
                    var f = Array.IndexOf(FeatureNames, kv.Key);
                    if (f < 0)
                    {
                        throw new ContractException("DesignWeights", "action '" + def.Id + "' has unknown affinity feature '" + kv.Key + "'");
                    }

                    net.Weights[3][o * h3 + f] = kv.Value;
                }
            }

            return net;
        }
    }
}
