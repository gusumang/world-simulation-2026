using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Earth.Chronicle;
using Earth.Contracts.Rail;
using Earth.Geo;
using Earth.Stage;
using UnityEngine;

namespace Earth.Unity
{
    /// <summary>The earth cell files, history rail and building tables that tools/unity-sync.ps1 copies into StreamingAssets/earth.</summary>
    public static class EarthData
    {
        private static string Dir => Path.Combine(Application.streamingAssetsPath, "earth");

        public static CellMap LoadCells()
        {
            return CellMapFile.Load(File.ReadAllText(Path.Combine(Dir, "cells.json")), File.ReadAllBytes(Path.Combine(Dir, "cells.idmap.gz")));
        }

        public static string LoadAdjacencyJson()
        {
            return File.ReadAllText(Path.Combine(Dir, "adjacency.json"));
        }

        /// <summary>Pixel numbers (y * width + x) of the islands the coast rounding must keep (keep-islands.csv: lat,lon,...).</summary>
        public static List<int> LoadKeepIslandPixels(int width, int height)
        {
            var pixels = new List<int>();
            foreach (var line in File.ReadAllLines(Path.Combine(Dir, "keep-islands.csv")).Skip(1))
            {
                var f = line.Split(',');
                if (f.Length >= 2)
                {
                    var (x, y) = GeoMath.ToPixel(double.Parse(f[0], CultureInfo.InvariantCulture), double.Parse(f[1], CultureInfo.InvariantCulture), width, height);
                    pixels.Add(y * width + x);
                }
            }

            return pixels;
        }

        public static CivNames LoadCivNames()
        {
            return CivNames.Parse(File.ReadAllText(Path.Combine(Dir, "civ-names-ko.json")));
        }

        /// <summary>The Korean names of political forms, military forms, ideologies and policies.</summary>
        public static TraitNames LoadTraitNames()
        {
            string Read(string name) => File.ReadAllText(Path.Combine(Dir, name));
            return TraitNames.Parse(Read("civ-forms.json"), Read("ideologies.json"), Read("policies.json"));
        }

        public static CivFlags LoadFlags()
        {
            return new CivFlags(Path.Combine(Dir, "flags"));
        }

        /// <summary>The region stage's building list (building-manifest.csv).</summary>
        public static BuildingManifest LoadManifest()
        {
            return BuildingManifest.Parse(File.ReadAllText(Path.Combine(Dir, "building-manifest.csv")));
        }

        public static BiomeMap LoadBiomes()
        {
            return BiomeMap.Load(File.ReadAllBytes(Path.Combine(Dir, "biomes.gz")));
        }

        public static NatureManifest LoadNature()
        {
            return NatureManifest.Parse(File.ReadAllText(Path.Combine(Dir, "nature-manifest.csv")));
        }

        /// <summary>Which asset group each cell's buildings come from.</summary>
        public static StageCulture LoadCulture(CellMap cells)
        {
            string Read(string name) => File.ReadAllText(Path.Combine(Dir, name));
            return StageCulture.Load(Read("civ-colors-culture-draft.csv"), Read("region-culture-draft.csv"), Read("rail-regions.csv"), Read("culture-asset-group.csv"), cells);
        }

        /// <summary>The chronicle sentence templates, the resident names and the id-to-name functions (civ names, rail event names).</summary>
        public static (ChronicleTemplates, ResidentNames, ChronicleNames) LoadChronicle(CivNames names, RailData rail)
        {
            var railNames = new Dictionary<string, string>();
            foreach (var e in rail.Events)
            {
                railNames[e.Id] = e.NameKo;
            }

            return (
                ChronicleTemplates.Parse(File.ReadAllText(Path.Combine(Dir, "chronicle-templates.json"))),
                ResidentNames.Parse(File.ReadAllText(Path.Combine(Dir, "resident-names-draft.csv"))),
                new ChronicleNames
                {
                    Civ = id => names.Display(id, id),
                    Rail = id => railNames.TryGetValue(id, out var ko) && !string.IsNullOrEmpty(ko) ? ko : id,
                });
        }

        /// <summary>The history rail with cell ids as region ids.</summary>
        public static RailData LoadRail()
        {
            const string name = "rail-0-now.cells.json";
            return RailLoader.Load(File.ReadAllText(Path.Combine(Dir, name)), name);
        }
    }
}
