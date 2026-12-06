using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Earth.Core.Policies
{
    /// <summary>A civ's average crime at an earlier time, the reference point for "crime is rising".</summary>
    public sealed class CrimeMark
    {
        public double Year { get; set; }

        public double Value { get; set; }
    }

    /// <summary>What the policy rules remember between ticks (plan 4e-2). Core state: saved and hashed, not a contract. Empty when policies are off.</summary>
    public sealed class PolicyMemory
    {
        /// <summary>"civId|policyId" -> year the policy was turned on.</summary>
        public SortedDictionary<string, double> OnSince { get; set; } = new SortedDictionary<string, double>(StringComparer.Ordinal);

        /// <summary>civId -> year a war ended without the civ losing it (peace-first is owed).</summary>
        public SortedDictionary<string, double> PeaceOwed { get; set; } = new SortedDictionary<string, double>(StringComparer.Ordinal);

        public SortedDictionary<string, CrimeMark> CrimeMarks { get; set; } = new SortedDictionary<string, CrimeMark>(StringComparer.Ordinal);

        /// <summary>Years accumulated since the slow policy groups were last reviewed.</summary>
        public double ReviewClock { get; set; }

        [JsonIgnore]
        public bool IsEmpty => OnSince.Count == 0 && PeaceOwed.Count == 0 && CrimeMarks.Count == 0 && ReviewClock == 0;

        public PolicyMemory Copy()
        {
            var c = new PolicyMemory { ReviewClock = ReviewClock };
            foreach (var kv in OnSince)
            {
                c.OnSince[kv.Key] = kv.Value;
            }

            foreach (var kv in PeaceOwed)
            {
                c.PeaceOwed[kv.Key] = kv.Value;
            }

            foreach (var kv in CrimeMarks)
            {
                c.CrimeMarks[kv.Key] = new CrimeMark { Year = kv.Value.Year, Value = kv.Value.Value };
            }

            return c;
        }
    }
}
