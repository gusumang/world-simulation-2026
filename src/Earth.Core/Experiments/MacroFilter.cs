using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts;

namespace Earth.Core.Experiments
{
    public sealed class MetricRange
    {
        public double Min { get; set; }

        public double Max { get; set; }
    }

    /// <summary>Allowed ranges of the macro numbers (shared/data/macro-criteria.json). The shipped values are placeholders until real history data fills them.</summary>
    public sealed class MacroCriteria
    {
        public string Note { get; set; } = "";

        public Dictionary<string, MetricRange> Metrics { get; set; } = new Dictionary<string, MetricRange>();

        public static MacroCriteria FromJson(string json, string sourceName = "macro-criteria")
        {
            var c = JsonContracts.Load<MacroCriteria>(json, sourceName);
            var probe = new WorldMetrics();
            foreach (var kv in c.Metrics)
            {
                if (probe.Get(kv.Key) == null)
                {
                    throw new ContractException(sourceName, "unknown metric '" + kv.Key + "'");
                }

                if (double.IsNaN(kv.Value.Min) || double.IsNaN(kv.Value.Max) || kv.Value.Min > kv.Value.Max)
                {
                    throw new ContractException(sourceName, "metric '" + kv.Key + "' needs min <= max");
                }
            }

            return c;
        }
    }

    public sealed class FilterResult
    {
        public bool Passed => Reasons.Count == 0;

        public List<string> Reasons { get; } = new List<string>();
    }

    /// <summary>Throws away worlds whose macro numbers leave the allowed ranges.</summary>
    public static class MacroFilter
    {
        public static FilterResult Check(WorldMetrics m, MacroCriteria c)
        {
            var result = new FilterResult();
            foreach (var kv in c.Metrics.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                var value = m.Get(kv.Key)!.Value;
                if (value < kv.Value.Min || value > kv.Value.Max)
                {
                    result.Reasons.Add(kv.Key + "=" + value.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " outside [" + kv.Value.Min + ", " + kv.Value.Max + "]");
                }
            }

            return result;
        }

        public static List<RunReport> Pass(IEnumerable<RunReport> runs, MacroCriteria c)
        {
            return runs.Where(r => Check(r.Metrics, c).Passed).ToList();
        }
    }
}
