using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Contracts.People;
using Earth.Contracts.Providers;
using Earth.Core.Rng;

namespace Earth.Core.Decisions
{
    /// <summary>
    /// Picks an action by sampling softmax over the network's scores, restricted to the offered options.
    /// The sample is keyed by (world seed, person, situation), so it is deterministic yet varies between people and situations.
    /// </summary>
    public sealed class NeuralDecisionProvider : IDecisionProvider
    {
        private const int TopCount = 3;

        private readonly Mlp _net;
        private readonly Dictionary<string, int> _index;
        private readonly ulong _worldSeed;
        private readonly double _temperature;
        private readonly bool _computeTopInputs;
        private readonly Func<string, double> _neutral;

        public NeuralDecisionProvider(Mlp net, DecisionTier tier, ulong worldSeed, ActionCatalog catalog, double temperature = 1.0, bool computeTopInputs = true)
            : this(CheckSpec(net, tier, catalog), catalog.Ids(), DecisionSpec.NeutralValue, worldSeed, temperature, computeTopInputs)
        {
        }

        /// <summary>A provider for a network whose outputs are not the action catalog (leader networks).</summary>
        public static NeuralDecisionProvider ForOutputs(Mlp net, string[] outputs, Func<string, double> neutral, ulong worldSeed, double temperature = 1.0, bool computeTopInputs = true)
        {
            if (net.Shape.Outputs != outputs.Length)
            {
                throw new ContractException("NeuralDecisionProvider", "network outputs do not match the output list");
            }

            return new NeuralDecisionProvider(net, outputs, neutral, worldSeed, temperature, computeTopInputs);
        }

        private NeuralDecisionProvider(Mlp net, string[] outputs, Func<string, double> neutral, ulong worldSeed, double temperature, bool computeTopInputs)
        {
            _net = net;
            _index = new Dictionary<string, int>();
            for (var i = 0; i < outputs.Length; i++)
            {
                _index[outputs[i]] = i;
            }

            _neutral = neutral;
            _worldSeed = worldSeed;
            _temperature = temperature;
            _computeTopInputs = computeTopInputs;
        }

        private static Mlp CheckSpec(Mlp net, DecisionTier tier, ActionCatalog catalog)
        {
            if (net.Shape.Inputs != DecisionSpec.InputNames(tier).Length || net.Shape.Outputs != catalog.Count)
            {
                throw new ContractException("NeuralDecisionProvider", "network shape does not match the " + tier + " decision spec");
            }

            return net;
        }

        public double[] Probabilities(DecisionContext ctx)
        {
            return Probs(ctx, ctx.Inputs);
        }

        public Decision Decide(DecisionContext ctx)
        {
            var probs = Probs(ctx, ctx.Inputs);
            var idx = _temperature <= 0 ? ArgMax(probs) : Sample(ctx, probs);
            var chosen = ctx.Options[idx];

            var contributions = new List<CausalInput>();
            for (var i = 0; _computeTopInputs && i < ctx.Inputs.Length; i++)
            {
                var alt = (double[])ctx.Inputs.Clone();
                alt[i] = _neutral(ctx.InputNames[i]);
                contributions.Add(new CausalInput { Name = ctx.InputNames[i], Contribution = probs[idx] - Probs(ctx, alt)[idx] });
            }

            var d = new Decision
            {
                Chosen = chosen,
                TopInputs = contributions.OrderByDescending(c => Math.Abs(c.Contribution)).ThenBy(c => c.Name, StringComparer.Ordinal).Take(TopCount).ToList(),
            };
            return ProviderGuard.EnsureValid(d, ctx);
        }

        private double[] Probs(DecisionContext ctx, double[] inputs)
        {
            if (ctx.Options.Length == 0)
            {
                throw new ContractException("NeuralDecisionProvider", "person '" + ctx.PersonId + "': no options offered");
            }

            if (ctx.InputNames.Length != inputs.Length)
            {
                throw new ContractException("NeuralDecisionProvider", "person '" + ctx.PersonId + "': input names and values differ in length");
            }

            foreach (var x in inputs)
            {
                if (double.IsNaN(x) || double.IsInfinity(x))
                {
                    throw new ContractException("NeuralDecisionProvider", "person '" + ctx.PersonId + "': inputs must be finite");
                }
            }

            var logits = _net.Forward(inputs);
            var scores = new double[ctx.Options.Length];
            for (var i = 0; i < scores.Length; i++)
            {
                if (!_index.TryGetValue(ctx.Options[i], out var o))
                {
                    throw new ContractException("NeuralDecisionProvider", "person '" + ctx.PersonId + "': option '" + ctx.Options[i] + "' is not in the action catalog");
                }

                scores[i] = logits[o];
            }

            var result = new double[scores.Length];
            if (_temperature <= 0)
            {
                result[ArgMax(scores)] = 1.0;
                return result;
            }

            var max = scores.Max();
            var sum = 0.0;
            for (var i = 0; i < scores.Length; i++)
            {
                result[i] = Math.Exp((scores[i] - max) / _temperature);
                sum += result[i];
            }

            for (var i = 0; i < result.Length; i++)
            {
                result[i] /= sum;
            }

            return result;
        }

        private int Sample(DecisionContext ctx, double[] probs)
        {
            var h = _worldSeed ^ StableHash.Fnv1a64(ctx.PersonId);
            foreach (var x in ctx.Inputs)
            {
                h = RngStream.Mix64(h ^ (ulong)BitConverter.DoubleToInt64Bits(x));
            }

            var u = RngStream.FromState(h).NextDouble();
            var acc = 0.0;
            for (var i = 0; i < probs.Length; i++)
            {
                acc += probs[i];
                if (u < acc)
                {
                    return i;
                }
            }

            return probs.Length - 1;
        }

        private static int ArgMax(double[] v)
        {
            var best = 0;
            for (var i = 1; i < v.Length; i++)
            {
                if (v[i] > v[best])
                {
                    best = i;
                }
            }

            return best;
        }
    }
}
