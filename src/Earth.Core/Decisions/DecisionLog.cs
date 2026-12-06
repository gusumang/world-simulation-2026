using System;
using System.Collections.Generic;
using System.Text;
using Earth.Contracts;
using Earth.Contracts.Providers;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace Earth.Core.Decisions
{
    /// <summary>One decision as training data: the situation, the offered options (mask) and the choice.</summary>
    public sealed class DecisionRecord
    {
        public string PersonId { get; set; } = "";

        public string Tier { get; set; } = "";

        public double Year { get; set; }

        public string[] InputNames { get; set; } = Array.Empty<string>();

        public double[] Inputs { get; set; } = Array.Empty<double>();

        public string[] Options { get; set; } = Array.Empty<string>();

        public string Chosen { get; set; } = "";
    }

    /// <summary>Collects decisions and writes them as JSON Lines for the training pipeline (plan 4b).</summary>
    public sealed class DecisionLog
    {
        private static readonly JsonSerializerSettings Compact = new JsonSerializerSettings
        {
            ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy() },
            Converters = { new StringEnumConverter { AllowIntegerValues = false } },
            Formatting = Formatting.None,
        };

        private readonly List<DecisionRecord> _records = new List<DecisionRecord>();

        public IReadOnlyList<DecisionRecord> Records => _records;

        public void Add(DecisionRecord r)
        {
            _records.Add(r);
        }

        public string ToJsonLines()
        {
            var sb = new StringBuilder();
            foreach (var r in _records)
            {
                sb.Append(JsonConvert.SerializeObject(r, Compact)).Append('\n');
            }

            return sb.ToString();
        }

        public static DecisionLog FromJsonLines(string text)
        {
            var log = new DecisionLog();
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0)
                {
                    continue;
                }

                try
                {
                    log.Add(JsonContracts.Load<DecisionRecord>(lines[i], "DecisionLog"));
                }
                catch (ContractException ex)
                {
                    throw new ContractException("DecisionLog", "line " + (i + 1) + ": " + ex.Message);
                }
            }

            return log;
        }
    }

    /// <summary>Wraps a provider and records every decision it makes; the wrapped provider's choice is unchanged.</summary>
    public sealed class LoggingDecisionProvider : IDecisionProvider
    {
        private readonly IDecisionProvider _inner;
        private readonly DecisionLog _log;
        private readonly DecisionTier _tier;
        private readonly Func<double> _year;

        public LoggingDecisionProvider(IDecisionProvider inner, DecisionLog log, DecisionTier tier, Func<double> year)
        {
            _inner = inner;
            _log = log;
            _tier = tier;
            _year = year;
        }

        public Decision Decide(DecisionContext ctx)
        {
            var d = _inner.Decide(ctx);
            _log.Add(new DecisionRecord
            {
                PersonId = ctx.PersonId,
                Tier = _tier.ToString(),
                Year = _year(),
                InputNames = (string[])ctx.InputNames.Clone(),
                Inputs = (double[])ctx.Inputs.Clone(),
                Options = (string[])ctx.Options.Clone(),
                Chosen = d.Chosen,
            });
            return d;
        }
    }
}
