using System;
using Earth.Geo;

namespace Earth.Stage
{
    /// <summary>A point on the globe in degrees.</summary>
    public sealed record GeoPoint(double Lat, double Lon);

    /// <summary>
    /// The tangent plane at a point (globe radius = 1): east is growing longitude, north growing latitude. A plane point
    /// (east, north) is the direction origin + east·E + north·N, the same projection the region view uses.
    /// </summary>
    public sealed class Tangent
    {
        private readonly (double X, double Y, double Z) _c;
        private readonly (double X, double Y, double Z) _e;
        private readonly (double X, double Y, double Z) _n;

        public Tangent(GeoPoint origin)
        {
            Origin = origin;
            _c = GeoMath.ToDirection(origin.Lat, origin.Lon);
            var up = (X: 0.0, Y: 1.0, Z: 0.0);
            var n = Sub(up, Scale(_c, Dot(up, _c)));
            if (Dot(n, n) < 1e-6)
            {
                up = (0, 0, 1);
                n = Sub(up, Scale(_c, Dot(up, _c)));
            }

            _n = Scale(n, 1 / Math.Sqrt(Dot(n, n)));
            _e = Cross(_c, _n);
        }

        public GeoPoint Origin { get; }

        public GeoPoint ToGeo(double east, double north)
        {
            var d = (X: _c.X + east * _e.X + north * _n.X, Y: _c.Y + east * _e.Y + north * _n.Y, Z: _c.Z + east * _e.Z + north * _n.Z);
            var (lat, lon) = GeoMath.FromDirection(d.X, d.Y, d.Z);
            return new GeoPoint(lat, lon);
        }

        public (double East, double North) ToPlane(GeoPoint p)
        {
            var d = GeoMath.ToDirection(p.Lat, p.Lon);
            var q = Sub(Scale(d, 1 / Dot(d, _c)), _c);
            return (Dot(q, _e), Dot(q, _n));
        }

        /// <summary>The angle between the two directions (radians = globe units).</summary>
        public static double Distance(GeoPoint a, GeoPoint b)
        {
            var u = GeoMath.ToDirection(a.Lat, a.Lon);
            var v = GeoMath.ToDirection(b.Lat, b.Lon);
            var x = Cross(u, v);
            return Math.Atan2(Math.Sqrt(Dot(x, x)), Dot(u, v));
        }

        /// <summary>The angle between two bearings in degrees (0..180).</summary>
        public static double AngleGap(double a, double b)
        {
            var d = Math.Abs(a - b) % 360;
            return Math.Min(d, 360 - d);
        }

        /// <summary>Plane distance from (px, py) to the segment (ax, ay)–(bx, by).</summary>
        public static double ToSegment(double px, double py, double ax, double ay, double bx, double by)
        {
            var (dx, dy) = (bx - ax, by - ay);
            var len2 = dx * dx + dy * dy;
            var s = len2 == 0 ? 0 : Math.Max(0, Math.Min(1, ((px - ax) * dx + (py - ay) * dy) / len2));
            var (x, y) = (ax + s * dx - px, ay + s * dy - py);
            return Math.Sqrt(x * x + y * y);
        }

        private static double Dot((double X, double Y, double Z) a, (double X, double Y, double Z) b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        private static (double X, double Y, double Z) Sub((double X, double Y, double Z) a, (double X, double Y, double Z) b) => (a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        private static (double X, double Y, double Z) Scale((double X, double Y, double Z) a, double s) => (a.X * s, a.Y * s, a.Z * s);

        private static (double X, double Y, double Z) Cross((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
            (a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    }
}
