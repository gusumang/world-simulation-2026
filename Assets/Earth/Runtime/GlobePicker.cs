#nullable enable
using Earth.Geo;
using UnityEngine;

namespace Earth.Unity
{
    /// <summary>Turns a click ray into a region cell. Uses the same direction rule as the shader (GeoMath).</summary>
    public static class GlobePicker
    {
        /// <summary>
        /// The cell under the near hit of the ray on the globe sphere (centre globe.position). A miss or ocean = null.
        /// The globe's rotation is taken into account.
        /// </summary>
        public static string? Pick(Ray ray, Transform globe, float radius, CellMap cells)
        {
            var toOrigin = ray.origin - globe.position;
            var b = Vector3.Dot(toOrigin, ray.direction);
            var discriminant = b * b - (toOrigin.sqrMagnitude - radius * radius);
            if (discriminant < 0f)
            {
                return null;
            }

            var distance = -b - Mathf.Sqrt(discriminant);
            if (distance < 0f)
            {
                return null;
            }

            var local = globe.InverseTransformDirection(toOrigin + ray.direction * distance);
            var (lat, lon) = GeoMath.FromDirection(local.x, local.y, local.z);
            return cells.RegionAt(lat, lon);
        }

        /// <summary>GeoMath.ToDirection as a Vector3 (globe local space, Y = north pole).</summary>
        public static Vector3 LocalDirection(double lat, double lon)
        {
            var (x, y, z) = GeoMath.ToDirection(lat, lon);
            return new Vector3((float)x, (float)y, (float)z);
        }
    }
}
