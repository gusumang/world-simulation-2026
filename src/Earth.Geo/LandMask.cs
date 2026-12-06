using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Earth.Geo
{
    /// <summary>Which pixels of the grid are land. Index = y * Width + x.</summary>
    public sealed class LandMask
    {
        public LandMask(int width, int height, bool[] land)
        {
            Width = width;
            Height = height;
            Land = land;
        }

        public int Width { get; }

        public int Height { get; }

        public bool[] Land { get; }

        /// <summary>
        /// A pixel is land when its centre is inside a Polygon/MultiPolygon of the FeatureCollection (even-odd rule, so
        /// holes are ocean). Everything south of <paramref name="minLat"/> is ocean (Antarctica). Only features for which
        /// <paramref name="include"/> returns true are painted (null = all).
        /// </summary>
        public static LandMask FromGeoJson(string json, int width, int height, double minLat = -60, Func<JToken, bool>? include = null)
        {
            var land = new bool[width * height];
            Action<int> paint = p => land[p] = true;
            foreach (var feature in (JArray)JObject.Parse(json)["features"]!)
            {
                if (include != null && !include(feature))
                {
                    continue;
                }

                FillGeometry(paint, width, height, minLat, feature["geometry"]!);
            }

            return new LandMask(width, height, land);
        }

        /// <summary>Paints a Polygon or MultiPolygon geometry.</summary>
        internal static void FillGeometry(Action<int> paint, int width, int height, double minLat, JToken geometry)
        {
            var coordinates = (JArray)geometry["coordinates"]!;
            if ((string?)geometry["type"] == "Polygon")
            {
                Fill(paint, width, height, minLat, coordinates);
            }
            else
            {
                foreach (var polygon in coordinates)
                {
                    Fill(paint, width, height, minLat, (JArray)polygon);
                }
            }
        }

        internal static void Fill(Action<int> paint, int width, int height, double minLat, JArray rings)
        {
            var edges = new List<(double Lon1, double Lat1, double Lon2, double Lat2)>();
            var top = -90.0;
            var bottom = 90.0;
            foreach (var ring in rings)
            {
                var points = (JArray)ring;
                for (var i = 0; i + 1 < points.Count; i++)
                {
                    var lat1 = (double)points[i][1]!;
                    var lat2 = (double)points[i + 1][1]!;
                    edges.Add(((double)points[i][0]!, lat1, (double)points[i + 1][0]!, lat2));
                    top = Math.Max(top, Math.Max(lat1, lat2));
                    bottom = Math.Min(bottom, Math.Min(lat1, lat2));
                }
            }

            var crossings = new List<double>();
            var yFrom = GeoMath.ToPixel(top, 0, width, height).Y;
            var yTo = GeoMath.ToPixel(bottom, 0, width, height).Y;
            for (var y = yFrom; y <= yTo; y++)
            {
                var lat = GeoMath.PixelCenter(0, y, width, height).Lat;
                if (lat < minLat)
                {
                    break;
                }

                crossings.Clear();
                foreach (var e in edges)
                {
                    if ((e.Lat1 <= lat) != (e.Lat2 <= lat))
                    {
                        crossings.Add(e.Lon1 + (lat - e.Lat1) / (e.Lat2 - e.Lat1) * (e.Lon2 - e.Lon1));
                    }
                }

                crossings.Sort();
                for (var i = 0; i + 1 < crossings.Count; i += 2)
                {
                    // Pixels whose centre longitude lies in [crossings[i], crossings[i + 1]).
                    var xFrom = (int)Math.Ceiling((crossings[i] + 180.0) / 360.0 * width - 0.5);
                    var xTo = (int)Math.Ceiling((crossings[i + 1] + 180.0) / 360.0 * width - 0.5) - 1;
                    for (var x = Math.Max(0, xFrom); x <= Math.Min(width - 1, xTo); x++)
                    {
                        paint(y * width + x);
                    }
                }
            }
        }
    }
}
