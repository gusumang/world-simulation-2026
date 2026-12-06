using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.Interventions;

namespace Earth.Contracts.Providers
{
    /// <summary>Turns an intervention into pressures. Default: effect tables. Later: an AI provider can be swapped in.</summary>
    public interface IInterventionInterpreter
    {
        IReadOnlyList<Pressure> Interpret(Intervention i, InterventionDef def, IWorldView world);
    }

    public sealed class DecisionContext
    {
        public string PersonId { get; set; } = "";

        public string[] InputNames { get; set; } = Array.Empty<string>();

        public double[] Inputs { get; set; } = Array.Empty<double>();

        /// <summary>Offered action IDs from the action catalog.</summary>
        public string[] Options { get; set; } = Array.Empty<string>();
    }

    public sealed class Decision
    {
        public string Chosen { get; set; } = "";

        /// <summary>The inputs that mattered most for this choice; recorded in the causal log.</summary>
        public List<CausalInput> TopInputs { get; set; } = new List<CausalInput>();
    }

    /// <summary>Chooses a person's action. Default: a neural network. Later: an AI provider can be swapped in.</summary>
    public interface IDecisionProvider
    {
        Decision Decide(DecisionContext ctx);
    }

    /// <summary>Writes the history-style sentence for a cause chain. Default: templates. Later: an AI provider.</summary>
    public interface INarrator
    {
        string Narrate(IReadOnlyList<CausalEvent> chain);
    }
}
