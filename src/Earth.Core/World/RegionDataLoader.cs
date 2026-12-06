using System;
using System.Collections.Generic;
using System.IO;
using Earth.Contracts;
using Earth.Contracts.World;
using Earth.Core.Engine;

namespace Earth.Core.World
{
    /// <summary>Region data file: terrain, climate and resources per region id. Missing fields leave the region as it was.</summary>
    public sealed class RegionDataFile
    {
        public List<RegionDataEntry> Regions { get; set; } = new List<RegionDataEntry>();
    }

    public sealed class RegionDataEntry
    {
        public string Id { get; set; } = "";

        public string? Terrain { get; set; }

        public RegionClimate? Climate { get; set; }

        public Dictionary<string, double>? Resources { get; set; }
    }

    /// <summary>Puts terrain, climate and resources from a data file onto a world's regions (plan 4f-3a). The caller runs this before the simulation starts.</summary>
    public static class RegionDataLoader
    {
        public static void Apply(SimWorld world, string path)
        {
            Apply(world, File.ReadAllText(path), path);
        }

        public static void ApplyJson(SimWorld world, string json)
        {
            Apply(world, json, "region data");
        }

        private static void Apply(SimWorld world, string json, string source)
        {
            var file = JsonContracts.Load<RegionDataFile>(json, source);
            foreach (var entry in file.Regions)
            {
                Validate(world, entry, source);
            }

            foreach (var entry in file.Regions)
            {
                var region = world.Regions[entry.Id];
                if (entry.Terrain != null)
                {
                    region.Terrain = entry.Terrain;
                }

                if (entry.Climate != null)
                {
                    region.Climate = entry.Climate;
                }

                if (entry.Resources != null)
                {
                    foreach (var pair in entry.Resources)
                    {
                        region.Resources[pair.Key] = pair.Value;
                    }
                }
            }
        }

        private static void Validate(SimWorld world, RegionDataEntry entry, string source)
        {
            if (!world.Regions.ContainsKey(entry.Id))
            {
                throw new ContractException(source, "unknown region '" + entry.Id + "'");
            }

            if (entry.Climate != null)
            {
                CheckLevel(source, entry.Id, "temperature", entry.Climate.Temperature);
                CheckLevel(source, entry.Id, "rainfall", entry.Climate.Rainfall);
                CheckLevel(source, entry.Id, "variability", entry.Climate.Variability);
            }

            if (entry.Resources != null)
            {
                foreach (var pair in entry.Resources)
                {
                    if (Array.IndexOf(ClimateEngine.ResourceKeys, pair.Key) < 0)
                    {
                        throw new ContractException(source, "region '" + entry.Id + "': unknown resource '" + pair.Key + "'");
                    }

                    CheckLevel(source, entry.Id, pair.Key, pair.Value);
                }
            }
        }

        private static void CheckLevel(string source, string regionId, string name, double value)
        {
            if (!(value >= 0 && value <= 1))
            {
                throw new ContractException(source, "region '" + regionId + "': " + name + " must be in [0,1], got " + value);
            }
        }
    }
}
