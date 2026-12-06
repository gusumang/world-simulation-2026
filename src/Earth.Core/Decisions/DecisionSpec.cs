using System.Collections.Generic;
using Earth.Contracts.People;

namespace Earth.Core.Decisions
{
    public enum DecisionTier
    {
        Key,
        Resident,
    }

    /// <summary>Fixed input names and options for the decision networks. Key figures see more than residents.</summary>
    public static class DecisionSpec
    {
        public static readonly string[] TraitNames =
        {
            "trait_courage", "trait_greed", "trait_faith", "trait_curiosity",
            "trait_sociability", "trait_diligence", "trait_impulse", "trait_fairness",
        };

        public static int TraitCount => TraitNames.Length;

        private static readonly string[] ResidentNames = Concat(TraitNames, "hunger", "safety", "fatigue", "social", "time_of_day",
            "obedience", "order_strength", "weather", "rumor", "neighbor_threat");

        private static readonly string[] KeyNames = Concat(
            ResidentNames,
            "wealth", "relation_trust", "relation_fear", "relation_grudge",
            "family_children", "family_spouse", "family_burden",
            "memory_1", "memory_2", "memory_3");

        private static readonly string[] ZeroNeutral = { "obedience", "order_strength", "weather", "rumor", "neighbor_threat" };

        /// <summary>The "no effect" value of an input: 0 for order/obedience/external factors, 0.5 for the rest.</summary>
        public static double NeutralValue(string inputName)
        {
            return System.Array.IndexOf(ZeroNeutral, inputName) >= 0 ? 0.0 : 0.5;
        }

        public static string[] InputNames(DecisionTier t)
        {
            return (string[])(t == DecisionTier.Key ? KeyNames : ResidentNames).Clone();
        }

        public static MlpShape DefaultShape(DecisionTier t, ActionCatalog catalog)
        {
            var h = t == DecisionTier.Key ? 16 : 8;
            return new MlpShape { Inputs = InputNames(t).Length, Hidden = new[] { h, h, h }, Outputs = catalog.Count };
        }

        private static string[] Concat(string[] a, params string[] b)
        {
            var l = new List<string>(a);
            l.AddRange(b);
            return l.ToArray();
        }
    }
}
