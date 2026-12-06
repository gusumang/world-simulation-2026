using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Contracts.Providers;

namespace Earth.Core.Decisions
{
    public sealed class DecisionSituation
    {
        public double[] Traits { get; set; } = Array.Empty<double>();

        public double Hunger { get; set; }

        public double Safety { get; set; } = 0.5;

        public double Wealth { get; set; } = 0.5;

        public double Fatigue { get; set; }

        public double Social { get; set; } = 0.5;

        public double TimeOfDay { get; set; }

        /// <summary>How readily this person follows orders [0,1].</summary>
        public double Obedience { get; set; }

        /// <summary>Strength of the leader's current order [0,1] (0 = none).</summary>
        public double OrderStrength { get; set; }

        /// <summary>0 = fine weather, 1 = very bad.</summary>
        public double Weather { get; set; }

        /// <summary>Strength of rumours around [0,1].</summary>
        public double Rumor { get; set; }

        /// <summary>Danger from neighbouring regions, e.g. a war next door [0,1].</summary>
        public double NeighborThreat { get; set; }

        /// <summary>Key figures only: trust, fear, grudge averages.</summary>
        public double[] RelationSummary { get; set; } = Array.Empty<double>();

        /// <summary>Key figures only: children, spouse, burden.</summary>
        public double[] FamilyState { get; set; } = Array.Empty<double>();

        /// <summary>Key figures only: three recent-outcome summaries.</summary>
        public double[] Memory { get; set; } = Array.Empty<double>();
    }

    public static class DecisionInputs
    {
        public static DecisionContext Build(string personId, DecisionTier tier, DecisionSituation s, string[] options)
        {
            var v = new List<double>();
            for (var i = 0; i < DecisionSpec.TraitCount; i++)
            {
                v.Add(Norm(personId, "trait", i < s.Traits.Length ? s.Traits[i] : 0.5));
            }

            v.Add(Norm(personId, "hunger", s.Hunger));
            v.Add(Norm(personId, "safety", s.Safety));
            v.Add(Norm(personId, "fatigue", s.Fatigue));
            v.Add(Norm(personId, "social", s.Social));
            v.Add(Norm(personId, "time_of_day", s.TimeOfDay));
            v.Add(Norm(personId, "obedience", s.Obedience));
            v.Add(Norm(personId, "order_strength", s.OrderStrength));
            v.Add(Norm(personId, "weather", s.Weather));
            v.Add(Norm(personId, "rumor", s.Rumor));
            v.Add(Norm(personId, "neighbor_threat", s.NeighborThreat));

            if (tier == DecisionTier.Key)
            {
                v.Add(Norm(personId, "wealth", s.Wealth));
                AddGroup(v, personId, s.RelationSummary, 3);
                AddGroup(v, personId, s.FamilyState, 3);
                AddGroup(v, personId, s.Memory, 3);
            }

            return new DecisionContext
            {
                PersonId = personId,
                InputNames = DecisionSpec.InputNames(tier),
                Inputs = v.ToArray(),
                Options = options,
            };
        }

        private static void AddGroup(List<double> v, string id, double[] g, int n)
        {
            for (var i = 0; i < n; i++)
            {
                v.Add(Norm(id, "group", i < g.Length ? g[i] : 0.0));
            }
        }

        private static double Norm(string id, string name, double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x))
            {
                throw new ContractException("DecisionInputs", "person '" + id + "': input '" + name + "' must be finite, got " + x);
            }

            return Math.Max(0.0, Math.Min(1.0, x));
        }
    }
}
