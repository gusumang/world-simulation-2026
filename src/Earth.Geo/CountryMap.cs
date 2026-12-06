using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Earth.Geo
{
    /// <summary>Which country (ADM0_A3) each pixel belongs to. Index = y * Width + x; label 0 = no country.</summary>
    public sealed class CountryMap
    {
        public CountryMap(int width, int height, ushort[] labels, IReadOnlyList<string> codes)
        {
            Width = width;
            Height = height;
            Labels = labels;
            Codes = codes;
        }

        public int Width { get; }

        public int Height { get; }

        public ushort[] Labels { get; }

        /// <summary>Codes[0] is empty (no country); the rest follow the GeoJSON feature order.</summary>
        public IReadOnlyList<string> Codes { get; }

        /// <summary>Same pixel rule as <see cref="LandMask"/>. Where countries overlap, the first feature wins.</summary>
        public static CountryMap FromGeoJson(string json, int width, int height, double minLat = -60)
        {
            var labels = new ushort[width * height];
            var codes = new List<string> { string.Empty };
            foreach (var feature in (JArray)JObject.Parse(json)["features"]!)
            {
                var n = (ushort)codes.Count;
                codes.Add((string?)feature["properties"]!["ADM0_A3"] ?? string.Empty);
                Action<int> paint = p =>
                {
                    if (labels[p] == 0)
                    {
                        labels[p] = n;
                    }
                };

                LandMask.FillGeometry(paint, width, height, minLat, feature["geometry"]!);
            }

            return new CountryMap(width, height, labels, codes);
        }
    }
}
