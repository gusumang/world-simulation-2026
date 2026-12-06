using System;
using Earth.Contracts.Time;
using Earth.Contracts.World;

namespace Earth.Core.World
{
    public static class WorldFactory
    {
        /// <summary>A neutral test/dummy world: regions r000, r001, ... each at neutral values with population 1000.</summary>
        public static SimWorld CreateDemo(long seed, int regionCount, TimeConfig time)
        {
            var world = new SimWorld(seed) { Year = time.StartYear };
            for (var i = 0; i < regionCount; i++)
            {
                var id = "r" + i.ToString("D3");
                var region = new RegionState { Id = id, Name = id, Population = 1000, Terrain = "plain" };
                foreach (CoreVariable variable in Enum.GetValues(typeof(CoreVariable)))
                {
                    region.Variables[variable] = 0.5;
                }

                region.Lineage.Shares["A"] = 1.0;
                world.Regions[id] = region;
            }

            return world;
        }
    }
}
