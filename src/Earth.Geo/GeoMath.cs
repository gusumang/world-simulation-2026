using System;

namespace Earth.Geo
{
    /// <summary>
    /// Sphere and grid maths shared by the cell generator and the globe. Grid: x=0 is longitude -180, y=0 is latitude +90
    /// (north on top), values are taken at pixel centres. Directions: Y is the north pole, chosen so that in Unity
    /// (left-handed, Y up) east is to the right when the globe is seen from outside.
    /// </summary>
    public static class GeoMath
    {
        public const double EarthRadiusKm = 6371.0088;

        private const double Deg = Math.PI / 180.0;

        /// <summary>Great-circle distance.</summary>
        public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
        {
            var dLat = (lat2 - lat1) * Deg;
            var dLon = (lon2 - lon1) * Deg;
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(lat1 * Deg) * Math.Cos(lat2 * Deg) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return 2 * EarthRadiusKm * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
        }

        /// <summary>Out-of-range coordinates are cut to the edge pixel.</summary>
        public static (int X, int Y) ToPixel(double lat, double lon, int width, int height)
        {
            var x = (int)Math.Floor((lon + 180.0) / 360.0 * width);
            var y = (int)Math.Floor((90.0 - lat) / 180.0 * height);
            return (Math.Max(0, Math.Min(width - 1, x)), Math.Max(0, Math.Min(height - 1, y)));
        }

        public static (double Lat, double Lon) PixelCenter(int x, int y, int width, int height)
        {
            return (90.0 - (y + 0.5) * 180.0 / height, -180.0 + (x + 0.5) * 360.0 / width);
        }

        public static double PixelAreaKm2(int y, int width, int height)
        {
            var top = (90.0 - y * 180.0 / height) * Deg;
            var bottom = (90.0 - (y + 1) * 180.0 / height) * Deg;
            return EarthRadiusKm * EarthRadiusKm * (2 * Math.PI / width) * (Math.Sin(top) - Math.Sin(bottom));
        }

        public static (double X, double Y, double Z) ToDirection(double lat, double lon)
        {
            var cos = Math.Cos(lat * Deg);
            return (cos * Math.Cos(lon * Deg), Math.Sin(lat * Deg), cos * Math.Sin(lon * Deg));
        }

        /// <summary>Accepts vectors that are not normalised.</summary>
        public static (double Lat, double Lon) FromDirection(double x, double y, double z)
        {
            var length = Math.Sqrt(x * x + y * y + z * z);
            return (Math.Asin(Math.Max(-1.0, Math.Min(1.0, y / length))) / Deg, Math.Atan2(z, x) / Deg);
        }
    }
}
