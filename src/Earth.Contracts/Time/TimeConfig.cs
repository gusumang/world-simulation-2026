using System;
using Newtonsoft.Json;

namespace Earth.Contracts.Time
{
    public sealed class TimeConfig
    {
        /// <summary>First simulated year (negative = BCE).</summary>
        [JsonProperty(Required = Required.Always)]
        public int StartYear { get; set; }

        /// <summary>End year (exclusive) of the first five eras. Future has no end (undecided).</summary>
        [JsonProperty(Required = Required.Always)]
        public int[] EraEndYears { get; set; } = Array.Empty<int>();

        /// <summary>Real minutes at 1x per era, in Era order (length 6).</summary>
        [JsonProperty(Required = Required.Always)]
        public int[] MinutesPerEra { get; set; } = Array.Empty<int>();

        [JsonProperty(Required = Required.Always)]
        public double SecondsPerTickAt1x { get; set; } = 1.0;

        public static TimeConfig Default()
        {
            return new TimeConfig
            {
                StartYear = -40000,
                EraEndYears = new[] { 500, 1500, 1800, 1945, 2026 },
                MinutesPerEra = new[] { 80, 110, 110, 150, 140, 130 },
                SecondsPerTickAt1x = 1.0,
            };
        }
    }
}
