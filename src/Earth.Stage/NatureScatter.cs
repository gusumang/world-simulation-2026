using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Core.Rng;

namespace Earth.Stage
{
    /// <summary>One nature prop on a cell's tangent plane: its manifest entry (null = the plain cone tree), kind, size jitter and turn.</summary>
    public sealed record Prop(NatureEntry? Entry, string Kind, double East, double North, double Scale, double TurnDeg);

    /// <summary>
    /// A cell's nature: Poisson disk points over the cell in a seeded order (so capped props spread over the whole cell
    /// rather than the first patch the disk grew), only where `clear` holds (off towns, roads, farms). Each point draws a
    /// climate from the climate shares there (so borders mix), then a tree where a seeded value noise (lattice of reach / 3)
    /// makes woods, else a bush, grass or rock, each by the climate's chances below (the stage shows those near the focus
    /// only). A tree with no model for its climate is a cone; a small prop with no model is left out. At most MaxTrees
    /// trees and MaxSmall small props. The same inputs give the same nature.
    /// </summary>
    public static class NatureScatter
    {
        public const int MaxTrees = 40;
        public const int MaxSmall = 80;
        public const double Spacing = 0.003;
        private const double Woods = 0.45;

        /// <summary>Per climate (Forest, Grass, Savanna, Steppe, Desert, Tundra, Ice): tree chance, small prop chance, bush/grass/rock shares.</summary>
        private static readonly (double Tree, double Small, double Bush, double Grass, double Rock)[] Rates =
        {
            (1.0, 0.5, 0.6, 0.2, 0.2),
            (0.9, 0.4, 0.4, 0.4, 0.2),
            (0.25, 0.3, 0.5, 0.3, 0.2),
            (0.03, 0.35, 0.3, 0.5, 0.2),
            (0.05, 0.15, 0.6, 0, 0.4),
            (0.6, 0.2, 0, 0.5, 0.5),
            (0, 0.1, 0, 0, 1),
        };

        public static IReadOnlyList<Prop> Scatter(long seed, string cellId, double reach, Func<double, double, bool> clear,
            Func<double, double, bool> inside, Func<double, double, double[]> biomeAt, NatureManifest manifest)
        {
            var key = $"{seed}:{cellId}:trees";
            var lattice = reach / 3;
            var points = PoissonDisk.Fill(new Random((int)StableHash.Fnv1a64(key)), 0, reach, Spacing, inside);
            var props = new List<Prop>();
            var (trees, small) = (0, 0);
            var order = Enumerable.Range(0, points.Count).OrderBy(i => StableHash.Fnv1a64($"{key}:{i}:order")).ToList();
            foreach (var i in order)
            {
                if (trees == MaxTrees && small == MaxSmall)
                {
                    break;
                }

                var (e, n) = points[i];
                if (!clear(e, n))
                {
                    continue;
                }

                double Draw(string what) => (StableHash.Fnv1a64($"{key}:{i}:{what}") >> 11) / (double)(1UL << 53);
                var biome = BiomeMap.Pick(biomeAt(e, n), StableHash.Fnv1a64($"{key}:{i}:biome"));
                var rate = Rates[(int)biome];
                string kind;
                if (Noise(key, e / lattice, n / lattice) >= Woods && Draw("tree") < rate.Tree)
                {
                    if (trees == MaxTrees)
                    {
                        continue;
                    }

                    kind = NatureManifest.Tree;
                }
                else if (small < MaxSmall && Draw("small") < rate.Small)
                {
                    var k = Draw("kind") * (rate.Bush + rate.Grass + rate.Rock);
                    kind = k < rate.Bush ? NatureManifest.Bush : k < rate.Bush + rate.Grass ? NatureManifest.Grass : NatureManifest.Rock;
                }
                else
                {
                    continue;
                }

                var entries = manifest.Pick(biome, kind);
                if (entries.Count == 0 && kind != NatureManifest.Tree)
                {
                    continue;
                }

                var entry = entries.Count == 0 ? null : entries[(int)(StableHash.Fnv1a64($"{key}:{i}:entry") % (ulong)entries.Count)];
                props.Add(new Prop(entry, kind, e, n, 0.85 + 0.3 * Draw("scale"), 360 * Draw("turn")));
                if (kind == NatureManifest.Tree)
                {
                    trees++;
                }
                else
                {
                    small++;
                }
            }

            return props;
        }

        /// <summary>Smoothly interpolated value noise in 0..1 with lattice values hashed from the key.</summary>
        private static double Noise(string key, double x, double y)
        {
            var (ix, iy) = ((long)Math.Floor(x), (long)Math.Floor(y));
            var (fx, fy) = (Smooth(x - ix), Smooth(y - iy));
            var top = Lerp(At(ix, iy), At(ix + 1, iy), fx);
            var bottom = Lerp(At(ix, iy + 1), At(ix + 1, iy + 1), fx);
            return Lerp(top, bottom, fy);

            double At(long gx, long gy) => (StableHash.Fnv1a64($"{key}:{gx}:{gy}") >> 11) / (double)(1UL << 53);
        }

        private static double Smooth(double t) => t * t * (3 - 2 * t);

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    }
}
