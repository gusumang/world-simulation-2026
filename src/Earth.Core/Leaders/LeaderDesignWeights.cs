using System;
using Earth.Core.Decisions;
using Earth.Core.Rng;

namespace Earth.Core.Leaders
{
    /// <summary>
    /// Design-value starting weights for the leader networks (the fallback until training replaces them). Same layout as
    /// <see cref="DesignWeights"/>: the first units of each hidden layer carry named features, the output layer maps
    /// features to outputs, the rest is small seeded noise. Values are Claude drafts for the user to adjust.
    /// </summary>
    public static class LeaderDesignWeights
    {
        private const double InputGain = 4.0;
        private const double PassGain = 1.2;
        private const double Noise = 0.05;

        /// <summary>A neural provider over the design weights of a kind (no per-input contributions: cheap, for benches and tests).</summary>
        public static Earth.Contracts.Providers.IDecisionProvider Provider(LeaderDecisionKind kind, ulong seed, bool computeTopInputs = false)
        {
            return NeuralDecisionProvider.ForOutputs(Create(kind, seed), LeaderSpec.Outputs(kind), LeaderSpec.NeutralValue, seed, 1.0, computeTopInputs);
        }

        public static Mlp Create(LeaderDecisionKind kind, ulong seed)
        {
            var net = Mlp.Zeros(LeaderSpec.DefaultShape(kind));
            var rng = RngStream.FromState(seed ^ StableHash.Fnv1a64("leader-design:" + kind));
            for (var l = 0; l < 4; l++)
            {
                for (var i = 0; i < net.Weights[l].Length; i++)
                {
                    net.Weights[l][i] = (rng.NextDouble() * 2 - 1) * Noise;
                }
            }

            var names = LeaderSpec.InputNames(kind);
            var inN = names.Length;
            var outs = LeaderSpec.Outputs(kind);
            var h3 = net.Shape.Hidden[2];

            // A feature is a weighted sum of inputs measured from their neutral values.
            var features = 0;
            void Feature(int f, params (string name, double w)[] terms)
            {
                features = Math.Max(features, f + 1);
                double bias = 0;
                foreach (var (name, w) in terms)
                {
                    net.Weights[0][f * inN + Array.IndexOf(names, name)] = w * InputGain;
                    bias -= LeaderSpec.NeutralValue(name) * w;
                }

                net.Biases[0][f] = bias * InputGain;
            }

            void Out(string output, double bias, params (int feature, double w)[] terms)
            {
                var o = Array.IndexOf(outs, output);
                net.Biases[3][o] = bias;
                foreach (var (f, w) in terms)
                {
                    net.Weights[3][o * h3 + f] = w;
                }
            }

            switch (kind)
            {
                case LeaderDecisionKind.Stance:
                    // 0 war drive, 1 friendship, 2 hostility, 3 caution
                    Feature(0, ("self_food", -1.0), ("strength_ratio", 0.5), ("grudge", 1.0), ("same_religion", -0.5), ("leader_ambition", 1.0),
                        ("self_expansionism", 1.0), ("self_humiliation", 0.8));
                    Feature(1, ("trust", 1.0), ("opinion", 1.0), ("leader_fear", 1.0), ("self_openness", 0.8));
                    Feature(2, ("grudge", 1.0), ("opinion", -1.0));
                    Feature(3, ("leader_caution", 1.0), ("at_war_count", 0.5), ("self_unrest", 1.0),
                        ("self_war_trauma", 1.0), ("self_participation", 0.5), ("self_legitimacy", -0.5));
                    Out("wait", 0, (3, 1.5));
                    Out("declare_war", -4, (0, 2.0), (3, -1.0));
                    Out("ally", -4, (1, 2.0), (0, -1.0));
                    Out("break_alliance", -4.5, (2, 2.0), (1, -1.0));
                    break;
                case LeaderDecisionKind.Migration:
                    Feature(0, ("pop_pressure", 1.0), ("food", -1.0), ("stability", -0.5), ("neighbour_food", 0.5), ("neighbour_pop_room", 0.5), ("unrest", 1.0),
                        ("tolerance", -0.3), ("centralization", 0.3));
                    Out("stay", 0);
                    Out("encourage_migration", -3, (0, 2.0));
                    break;
                default:
                    // 0 hunger, 1 war, 2 unrest (low legitimacy adds), 3 crowding, 4 technology, 5 hierarchy
                    Feature(0, ("food", -1.0), ("food_price", 1.0));
                    Feature(1, ("at_war", 1.0));
                    Feature(2, ("stability", -1.0), ("unrest", 1.0), ("legitimacy", -1.0));
                    Feature(3, ("pop_pressure", 1.0));
                    Feature(4, ("tech", 1.0));
                    Feature(5, ("hierarchy", 1.0));
                    Out("none", 1.5);
                    Out("farm", 0, (0, 2.0));
                    Out("gather", 0, (0, 1.5));
                    Out("fight", 0, (1, 2.0));
                    Out("patrol", 0, (1, 1.0), (2, 1.0));
                    Out("worship", 0, (2, 1.5), (5, 0.5));
                    Out("build", 0, (3, 1.0));
                    Out("trade", 0, (3, 0.5), (4, 1.0));
                    Out("rest", -1, (0, -0.5));
                    break;
            }

            for (var l = 1; l <= 2; l++)
            {
                var n = net.Shape.Hidden[l - 1];
                for (var f = 0; f < features; f++)
                {
                    net.Weights[l][f * n + f] = PassGain;
                }
            }

            return net;
        }
    }
}
