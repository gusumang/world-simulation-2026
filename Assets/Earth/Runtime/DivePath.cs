using UnityEngine;

namespace Earth.Unity
{
    /// <summary>
    /// The camera's path from its orbit (looking at the globe centre) down to the region view: above the raised slab,
    /// tilted 55 degrees from level and looking north. The view direction turns first, then the camera closes in.
    /// </summary>
    public static class DivePath
    {
        public const float Pitch = 55f;

        /// <summary>Height of the slab top above the globe surface at the cell centre.</summary>
        public const float Lift = 0.02f;

        /// <param name="start">Camera position at s = 0 (globe local space, looking at the origin).</param>
        /// <param name="centre">Unit direction of the region centre.</param>
        /// <param name="s">0 = start, 1 = region view.</param>
        /// <param name="endDistance">Camera distance from the slab centre at s = 1.</param>
        public static (Vector3 Position, Quaternion Rotation) Evaluate(Vector3 start, Vector3 centre, float s, float endDistance)
        {
            var early = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.6f, s));
            var late = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 1f, s));

            var pitch = Pitch * Mathf.Deg2Rad;
            var endOffset = centre * Mathf.Sin(pitch) - RegionSlab.North(centre) * Mathf.Cos(pitch);
            var target = Vector3.Lerp(Vector3.zero, centre * (1f + Lift), late);
            var direction = Vector3.Slerp(start.normalized, endOffset, early);
            var position = target + direction * Mathf.Lerp(start.magnitude, endDistance, late);
            var up = Vector3.Slerp(Vector3.up, centre, late);
            return (position, Quaternion.LookRotation(target - position, up));
        }
    }
}
