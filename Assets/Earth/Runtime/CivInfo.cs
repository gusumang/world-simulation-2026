using System.Collections.Generic;
using System.Linq;
using Earth.Chronicle;
using Earth.Contracts.Render;
using Earth.Contracts.World;
using Earth.Core.Wars;

namespace Earth.Unity
{
    /// <summary>What the country panel shows for one civ, worked out from a world snapshot.</summary>
    public sealed class CivInfo
    {
        public const int StageCount = 6;
        private const int MaxNeighbours = 4;

        public string Id { get; private set; }

        public string Name { get; private set; }

        /// <summary>"…에서 갈라져 나옴" for a fragment or seceded civ, else null.</summary>
        public string Origin { get; private set; }

        public string Stage { get; private set; }

        /// <summary>0 = prehistory ... 5 = future.</summary>
        public int StageIndex { get; private set; }

        public string Culture { get; private set; }
        public int Regions { get; private set; }
        public long Population { get; private set; }

        /// <summary>Regions / population relative to the biggest country now (0..1), for the bars.</summary>
        public float RegionsShare { get; private set; }

        public float PopulationShare { get; private set; }

        /// <summary>Civ ids of the neighbouring countries, the ones sharing the most borders first.</summary>
        public IReadOnlyList<string> NeighbourIds { get; private set; }

        /// <summary>Political form in Korean; "" while the civ's traits are not set (or no state was given).</summary>
        public string Form { get; private set; }

        /// <summary>Mobilization x professionalism; null while the traits are not set.</summary>
        public double? Military { get; private set; }

        public double? Literacy { get; private set; }

        public double? Legitimacy { get; private set; }

        /// <summary>The 19 trait numbers (<see cref="WorldStats.Traits"/>); empty while the traits are not set.</summary>
        public IReadOnlyList<TraitRow> Traits { get; private set; }

        /// <summary>The overall score 0..100; filled by the caller.</summary>
        public int? Score { get; set; }

        /// <summary>Null when the civ is not in the snapshot. <paramref name="state"/> (null = no traits) gives the form and the trait numbers.</summary>
        public static CivInfo For(WorldFrame world, string civId, CivNames names, WorldAdjacency adjacency, CivState state = null, TraitNames traitNames = null)
        {
            var civ = world.Civs.FirstOrDefault(c => c.Id == civId);
            if (civ == null)
            {
                return null;
            }

            var regions = new Dictionary<string, int>();
            var population = new Dictionary<string, double>();
            var owners = new Dictionary<string, string>();
            foreach (var region in world.Regions)
            {
                if (region.OwnerCivId == null)
                {
                    continue;
                }

                owners[region.Id] = region.OwnerCivId;
                regions[region.OwnerCivId] = regions.TryGetValue(region.OwnerCivId, out var n) ? n + 1 : 1;
                population[region.OwnerCivId] = population.TryGetValue(region.OwnerCivId, out var p) ? p + region.Population : region.Population;
            }

            var touching = new Dictionary<string, int>();
            foreach (var region in world.Regions.Where(r => r.OwnerCivId == civId))
            {
                foreach (var next in adjacency.NeighborsOf(region.Id))
                {
                    if (owners.TryGetValue(next, out var other) && other != civId)
                    {
                        touching[other] = touching.TryGetValue(other, out var t) ? t + 1 : 1;
                    }
                }
            }

            var own = regions.TryGetValue(civId, out var r0) ? r0 : 0;
            var ownPopulation = population.TryGetValue(civId, out var p0) ? p0 : 0;
            var traits = state == null ? new List<TraitRow>() : WorldStats.Traits(state);
            var set = traits.Count > 0;
            return new CivInfo
            {
                Id = civ.Id,
                Form = set ? traitNames.Political(state.PoliticalSystem.Form) : "",
                Military = set ? state.Military.Mobilization * state.Military.Professionalism : (double?)null,
                Literacy = set ? state.Society.Literacy : (double?)null,
                Legitimacy = set ? state.PoliticalSystem.Legitimacy : (double?)null,
                Traits = traits,
                Name = names.Display(civ.Id, civ.DisplayName),
                Origin = names.Origin(civ.Id),
                Stage = DailyTalk.StageName(civ.Stage),
                StageIndex = (int)civ.Stage,
                Culture = string.IsNullOrEmpty(civ.CultureId) ? "-" : civ.CultureId,
                Regions = own,
                Population = (long)ownPopulation,
                RegionsShare = regions.Count == 0 ? 0f : own / (float)regions.Values.Max(),
                PopulationShare = population.Count == 0 || population.Values.Max() <= 0 ? 0f : (float)(ownPopulation / population.Values.Max()),
                NeighbourIds = touching.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).Take(MaxNeighbours).Select(pair => pair.Key).ToList(),
            };
        }
    }
}
