using System;
using Earth.Contracts;

namespace Earth.Core.Decisions
{
    /// <summary>Fully connected network, tanh hidden layers, linear output (logits). Weights are row-major [out * in].</summary>
    public sealed class Mlp
    {
        public MlpShape Shape { get; set; } = new MlpShape();

        public double[][] Weights { get; set; } = Array.Empty<double[]>();

        public double[][] Biases { get; set; } = Array.Empty<double[]>();

        public static Mlp Zeros(MlpShape shape)
        {
            shape.Validate();
            var dims = shape.Dims();
            var m = new Mlp { Shape = shape, Weights = new double[4][], Biases = new double[4][] };
            for (var l = 0; l < 4; l++)
            {
                m.Weights[l] = new double[dims[l] * dims[l + 1]];
                m.Biases[l] = new double[dims[l + 1]];
            }

            return m;
        }

        public double[] Forward(double[] input)
        {
            if (input == null || input.Length != Shape.Inputs)
            {
                throw new ContractException("Mlp", "expected " + Shape.Inputs + " inputs, got " + (input?.Length ?? 0));
            }

            var dims = Shape.Dims();
            var x = input;
            for (var l = 0; l < 4; l++)
            {
                var n = dims[l];
                var y = new double[dims[l + 1]];
                for (var o = 0; o < y.Length; o++)
                {
                    var sum = Biases[l][o];
                    for (var i = 0; i < n; i++)
                    {
                        sum += Weights[l][o * n + i] * x[i];
                    }

                    y[o] = l < 3 ? Math.Tanh(sum) : sum;
                }

                x = y;
            }

            return x;
        }

        public string ToJson()
        {
            return JsonContracts.Save(this);
        }

        public static Mlp FromJson(string json)
        {
            var m = JsonContracts.Load<Mlp>(json, "Mlp");
            m.Shape.Validate();
            var dims = m.Shape.Dims();
            if (m.Weights.Length != 4 || m.Biases.Length != 4)
            {
                throw new ContractException("Mlp", "expected 4 weight and bias layers");
            }

            for (var l = 0; l < 4; l++)
            {
                if (m.Weights[l].Length != dims[l] * dims[l + 1] || m.Biases[l].Length != dims[l + 1])
                {
                    throw new ContractException("Mlp", "layer " + l + " size does not match the shape");
                }
            }

            return m;
        }
    }
}
