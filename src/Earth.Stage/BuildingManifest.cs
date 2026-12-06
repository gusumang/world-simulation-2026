using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Earth.Contracts.World;

namespace Earth.Stage
{
    /// <summary>One building model: what it is (kind, stage, group), where its source GLB is and its size (house = 1).</summary>
    public sealed record BuildingEntry(string Id, string Kind, CivStage Stage, string Group, string Source, double Size, string Status);

    /// <summary>
    /// The building list (`building-manifest.csv`, header `id,kind,stage,group,source,size,status`). Pick fills empty
    /// combinations: same group, then common, then any other group, then the stage before, and so on.
    /// </summary>
    public sealed class BuildingManifest
    {
        public const string Common = "common";

        private BuildingManifest(IReadOnlyList<BuildingEntry> entries) => Entries = entries;

        public IReadOnlyList<BuildingEntry> Entries { get; }

        public static BuildingManifest Parse(string csv)
        {
            var entries = new List<BuildingEntry>();
            foreach (var line in csv.Split('\n').Skip(1))
            {
                var row = line.Trim();
                if (row.Length == 0)
                {
                    continue;
                }

                var f = row.Split(',');
                entries.Add(new BuildingEntry(f[0], f[1], (CivStage)Enum.Parse(typeof(CivStage), f[2]), f[3], f[4],
                    double.Parse(f[5], CultureInfo.InvariantCulture), f[6]));
            }

            return new BuildingManifest(entries);
        }

        /// <summary>All variants of the first non-empty combination, by Id; empty if the kind is nowhere at or before the stage.</summary>
        public IReadOnlyList<BuildingEntry> Pick(string kind, CivStage stage, string group)
        {
            for (var s = stage; s >= CivStage.Prehistory; s--)
            {
                var atStage = Entries.Where(e => e.Kind == kind && e.Stage == s).OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
                foreach (var found in new[]
                         {
                             atStage.Where(e => e.Group == group).ToList(),
                             atStage.Where(e => e.Group == Common).ToList(),
                             atStage,
                         })
                {
                    if (found.Count > 0)
                    {
                        return found;
                    }
                }
            }

            return Array.Empty<BuildingEntry>();
        }
    }
}
