using NUnit.Framework;
using UnityEngine;

namespace Earth.Unity.Tests
{
    public class DivePathTests
    {
        private static readonly Vector3 Centre = GlobePicker.LocalDirection(20, 35);

        private static Vector3 FinalOffset(Vector3 centre)
        {
            return centre * Mathf.Sin(55f * Mathf.Deg2Rad) - RegionSlab.North(centre) * Mathf.Cos(55f * Mathf.Deg2Rad);
        }

        [Test]
        public void Evaluate_AtZero_IsTheStartLookingAtTheCentre()
        {
            var start = GlobePicker.LocalDirection(30, 20) * 3f;

            var (position, rotation) = DivePath.Evaluate(start, Centre, 0f, 0.35f);

            Assert.Less(Vector3.Distance(start, position), 1e-4f);
            Assert.Less(Vector3.Angle(rotation * Vector3.forward, -start), 0.01f);
        }

        [Test]
        public void Evaluate_AtOne_IsAboveTheRegionAt55Degrees()
        {
            var start = GlobePicker.LocalDirection(30, 20) * 3f;

            var (position, rotation) = DivePath.Evaluate(start, Centre, 1f, 0.35f);

            var expected = Centre * 1.02f + FinalOffset(Centre) * 0.35f;
            Assert.Less(Vector3.Distance(expected, position), 1e-4f);
            Assert.AreEqual(145f, Vector3.Angle(rotation * Vector3.forward, Centre), 0.1f);
        }

        [Test]
        public void Evaluate_NeverEntersTheGlobe()
        {
            var starts = new[] { Centre * 3f, -Centre * 3f, GlobePicker.LocalDirection(0, 125) * 3f, GlobePicker.LocalDirection(-60, -100) * 1.3f };
            foreach (var start in starts)
            {
                foreach (var end in new[] { 0.35f, 0.05f })
                {
                    for (var step = 0; step <= 100; step++)
                    {
                        var (position, _) = DivePath.Evaluate(start, Centre, step / 100f, end);
                        Assert.Greater(position.magnitude, 1.03f, "start " + start + " end " + end + " s " + step / 100f);
                    }
                }
            }
        }

        [Test]
        public void Evaluate_AtNorthPole_IsFinite()
        {
            var start = GlobePicker.LocalDirection(30, 20) * 3f;
            for (var step = 0; step <= 100; step++)
            {
                var (position, rotation) = DivePath.Evaluate(start, Vector3.up, step / 100f, 0.35f);
                Assert.IsFalse(float.IsNaN(position.x + position.y + position.z));
                Assert.IsFalse(float.IsNaN(rotation.x + rotation.y + rotation.z + rotation.w));
            }
        }
    }
}
