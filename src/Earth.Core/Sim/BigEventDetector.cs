using System;
using System.Collections.Generic;
using System.Globalization;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Core.Causality;
using Earth.Core.World;

namespace Earth.Core.Sim
{
    /// <summary>
    /// Watches the world between two ticks and flags big events that should stop the world
    /// (design §10). For now: a region's population falling by a threshold fraction in one tick.
    /// </summary>
    public sealed class BigEventDetector
    {
        private readonly double _dropFraction;

        public BigEventDetector(double populationDropFraction = 0.3)
        {
            if (double.IsNaN(populationDropFraction) || populationDropFraction <= 0 || populationDropFraction > 1)
            {
                throw new ContractException("BigEventDetector", "populationDropFraction must be in (0, 1], got " + populationDropFraction);
            }

            _dropFraction = populationDropFraction;
        }

        public List<PauseRequest> Detect(SimWorld world, IReadOnlyDictionary<string, double> populationBefore)
        {
            var pauses = new List<PauseRequest>();
            foreach (var region in world.Regions.Values)
            {
                if (!populationBefore.TryGetValue(region.Id, out var before) || before <= 0)
                {
                    continue;
                }

                var drop = (before - region.Population) / before;
                if (drop < _dropFraction)
                {
                    continue;
                }

                var crash = new CausalEvent
                {
                    Id = world.Causality.NextId("big"),
                    Kind = "big.population_crash",
                    Time = world.Year,
                    RegionId = region.Id,
                    SummaryKey = "big.population_crash",
                };
                CivTags.Append(crash, region.OwnerCivId);
                world.Causality.Append(crash);

                var percent = Math.Round(drop * 100).ToString("0", CultureInfo.InvariantCulture);
                pauses.Add(new PauseRequest
                {
                    Id = "big:" + region.Id + ":" + world.Year.ToString("R", CultureInfo.InvariantCulture),
                    Kind = PauseKind.BigEvent,
                    RegionId = region.Id,
                    Year = world.Year,
                    Reason = "population fell by " + percent + "%",
                    CausalEventId = crash.Id,
                });
            }

            return pauses;
        }
    }
}
