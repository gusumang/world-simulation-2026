using System;
using System.Collections.Generic;
using System.Linq;

namespace Earth.Geo
{
    public sealed class RegrowOptions
    {
        public double NoiseStrength { get; set; } = 0.8;

        public double NoiseScaleKm { get; set; } = 250;

        public int NoiseOctaves { get; set; } = 4;

        public int NoiseSeed { get; set; } = 1;

        /// <summary>Extra cost (km) for a step that crosses a country border.</summary>
        public double BorderCostKm { get; set; } = 150;

        /// <summary>These cells never leave their own country.</summary>
        public IReadOnlyCollection<string> LockedCells { get; set; } = Array.Empty<string>();

        /// <summary>Only cells that start inside one of these countries may enter it.</summary>
        public IReadOnlyCollection<string> LockedCountries { get; set; } = Array.Empty<string>();
    }

    /// <summary>
    /// Regrows the cells of an existing map from their stored centres with noisy step costs (wavy borders) and a cost
    /// for crossing country borders (cells follow borders). Ids, centres and the coastline stay as they were.
    /// </summary>
    public static class CellRegrow
    {
        public static CellMap Regrow(CellMap old, CountryMap countries, RegrowOptions options)
        {
            var w = old.Width;
            var h = old.Height;
            var land = new bool[old.Ids.Length];
            for (var p = 0; p < land.Length; p++)
            {
                land[p] = old.Ids[p] != 0;
            }

            var grid = new CellGenerator.Grid(new LandMask(w, h, land));
            var seeds = FindSeeds(old);
            var labels = countries.Labels;

            var multiplier = new double[land.Length];
            for (var p = 0; p < land.Length; p++)
            {
                if (!land[p])
                {
                    continue;
                }

                var (lat, lon) = GeoMath.PixelCenter(p % w, p / w, w, h);
                var (x, y, z) = GeoMath.ToDirection(lat, lon);
                var k = GeoMath.EarthRadiusKm / options.NoiseScaleKm;
                multiplier[p] = Math.Max(0.1, 1 + options.NoiseStrength * SphereNoise.Fbm(x * k, y * k, z * k, options.NoiseOctaves, options.NoiseSeed));
            }

            var lockedCells = new HashSet<string>(options.LockedCells);
            var lockedSeed = old.Cells.Select(c => lockedCells.Contains(c.Id)).ToArray();
            var codeIndex = new Dictionary<string, int>();
            for (var i = 0; i < countries.Codes.Count; i++)
            {
                codeIndex[countries.Codes[i]] = i;
            }

            var lockedCountry = new HashSet<int>();
            foreach (var code in options.LockedCountries)
            {
                if (codeIndex.TryGetValue(code, out var n))
                {
                    lockedCountry.Add(n);
                }
            }

            double Step(int seed, int from, int to, double km)
            {
                int c = labels[to];
                if (c != 0 && (lockedSeed[seed] || lockedCountry.Contains(c)) && labels[seeds[seed]] != c)
                {
                    return double.PositiveInfinity;
                }

                var cost = km * (multiplier[from] + multiplier[to]) / 2;
                if (labels[from] != 0 && c != 0 && labels[from] != c)
                {
                    cost += options.BorderCostKm;
                }

                return cost;
            }

            var owner = grid.Assign(seeds, false, Step);
            var ids = new ushort[owner.Length];
            var areas = new double[old.Cells.Count];
            for (var p = 0; p < owner.Length; p++)
            {
                if (!land[p])
                {
                    continue;
                }

                ids[p] = owner[p] < 0 ? old.Ids[p] : (ushort)(owner[p] + 1);
                areas[ids[p] - 1] += GeoMath.PixelAreaKm2(p / w, w, h);
            }

            var cells = old.Cells.Select((c, i) => new Cell { Id = c.Id, Lat = c.Lat, Lon = c.Lon, AreaKm2 = areas[i] }).ToList();
            return new CellMap(w, h, ids, cells);
        }

        /// <summary>The pixel of the stored centre; when that pixel is not the cell's own, the own pixel closest to the centre.</summary>
        private static List<int> FindSeeds(CellMap old)
        {
            var w = old.Width;
            var h = old.Height;
            var n = old.Cells.Count;
            var seeds = new int[n];
            var exact = new bool[n];
            var best = new double[n];
            var wanted = new (double X, double Y, double Z)[n];
            for (var i = 0; i < n; i++)
            {
                var (x, y) = GeoMath.ToPixel(old.Cells[i].Lat, old.Cells[i].Lon, w, h);
                var pixel = y * w + x;
                exact[i] = old.Ids[pixel] == i + 1;
                seeds[i] = exact[i] ? pixel : -1;
                wanted[i] = GeoMath.ToDirection(old.Cells[i].Lat, old.Cells[i].Lon);
                best[i] = double.NegativeInfinity;
            }

            for (var p = 0; p < old.Ids.Length; p++)
            {
                var i = old.Ids[p] - 1;
                if (i < 0 || exact[i])
                {
                    continue;
                }

                var (lat, lon) = GeoMath.PixelCenter(p % w, p / w, w, h);
                var (x, y, z) = GeoMath.ToDirection(lat, lon);
                var dot = x * wanted[i].X + y * wanted[i].Y + z * wanted[i].Z;
                if (dot > best[i])
                {
                    best[i] = dot;
                    seeds[i] = p;
                }
            }

            return seeds.ToList();
        }
    }
}
