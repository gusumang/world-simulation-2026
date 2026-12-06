using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Earth.Stage
{
    /// <summary>One nature model: its kind (tree, bush, grass, rock), the climates it grows in, its source GLB and size (house = 1).</summary>
    public sealed record NatureEntry(string Id, string Kind, IReadOnlyList<Biome> Biomes, string Source, double Size, string Status);

    /// <summary>The nature list (`nature-manifest.csv`, header `id,kind,biomes,source,size,status`, biomes like `grass|tundra`).</summary>
    public sealed class NatureManifest
    {
        public const string Tree = "tree";
        public const string Bush = "bush";
        public const string Grass = "grass";
        public const string Rock = "rock";

        private readonly Dictionary<(Biome, string), IReadOnlyList<NatureEntry>> _byBiomeAndKind;

        private NatureManifest(IReadOnlyList<NatureEntry> entries)
        {
            Entries = entries;
            _byBiomeAndKind = entries.SelectMany(e => e.Biomes.Select(b => (Key: (b, e.Kind), Entry: e)))
                .GroupBy(x => x.Key)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<NatureEntry>)g.Select(x => x.Entry).OrderBy(e => e.Id, StringComparer.Ordinal).ToList());
        }

        public IReadOnlyList<NatureEntry> Entries { get; }

        public static NatureManifest Parse(string csv)
        {
            var entries = new List<NatureEntry>();
            foreach (var line in csv.Split('\n').Skip(1))
            {
                var row = line.Trim();
                if (row.Length == 0)
                {
                    continue;
                }

                var f = row.Split(',');
                var biomes = f[2].Split('|').Select(b => (Biome)Enum.Parse(typeof(Biome), b, true)).ToList();
                entries.Add(new NatureEntry(f[0], f[1], biomes, f[3], double.Parse(f[4], CultureInfo.InvariantCulture), f[5]));
            }

            return new NatureManifest(entries);
        }

        /// <summary>Entries of this kind that grow in this climate, by Id.</summary>
        public IReadOnlyList<NatureEntry> Pick(Biome biome, string kind)
        {
            return _byBiomeAndKind.TryGetValue((biome, kind), out var found) ? found : Array.Empty<NatureEntry>();
        }
    }
}
