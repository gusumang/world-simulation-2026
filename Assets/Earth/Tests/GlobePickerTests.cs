using Earth.Geo;
using NUnit.Framework;
using UnityEngine;

namespace Earth.Unity.Tests
{
    public class GlobePickerTests
    {
        private GameObject _globe;
        private CellMap _cells;

        /// <summary>360x180 grid: longitude 0..90 north = r000, longitude 90..180 north = r001, the rest ocean.</summary>
        private static CellMap TwoCells()
        {
            var ids = new ushort[360 * 180];
            for (var y = 0; y < 90; y++)
            {
                for (var x = 180; x < 360; x++)
                {
                    ids[y * 360 + x] = (ushort)(x < 270 ? 1 : 2);
                }
            }

            return new CellMap(360, 180, ids, new[] { new Cell { Id = "r000" }, new Cell { Id = "r001" } });
        }

        private static Ray RayFrom(double lat, double lon)
        {
            var origin = GlobePicker.LocalDirection(lat, lon) * 3f;
            return new Ray(origin, -origin);
        }

        [SetUp]
        public void SetUp()
        {
            _globe = new GameObject("globe");
            _cells = TwoCells();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_globe);
        }

        [Test]
        public void Pick_HitsCellAtLatLon()
        {
            Assert.AreEqual("r000", GlobePicker.Pick(RayFrom(45, 45), _globe.transform, 1f, _cells));
            Assert.AreEqual("r001", GlobePicker.Pick(RayFrom(45, 135), _globe.transform, 1f, _cells));
            Assert.IsNull(GlobePicker.Pick(RayFrom(-45, 45), _globe.transform, 1f, _cells));
        }

        [Test]
        public void Pick_Miss_ReturnsNull()
        {
            var origin = GlobePicker.LocalDirection(45, 45) * 3f;
            Assert.IsNull(GlobePicker.Pick(new Ray(origin, origin), _globe.transform, 1f, _cells));
            Assert.IsNull(GlobePicker.Pick(new Ray(origin, Vector3.up), _globe.transform, 1f, _cells));
        }

        [Test]
        public void Pick_Pole_NoException()
        {
            Assert.DoesNotThrow(() => GlobePicker.Pick(RayFrom(90, 0), _globe.transform, 1f, _cells));
            Assert.DoesNotThrow(() => GlobePicker.Pick(RayFrom(-90, 0), _globe.transform, 1f, _cells));
        }

        [Test]
        public void Pick_RotatedGlobe()
        {
            _globe.transform.rotation = Quaternion.Euler(0, 90, 0);
            var ray = RayFrom(45, 45);
            var local = _globe.transform.InverseTransformDirection(GlobePicker.LocalDirection(45, 45));
            var (lat, lon) = GeoMath.FromDirection(local.x, local.y, local.z);
            var expected = _cells.RegionAt(lat, lon);

            Assert.AreEqual("r001", expected);
            Assert.AreEqual(expected, GlobePicker.Pick(ray, _globe.transform, 1f, _cells));
        }

        [Test]
        public void EastIsRight()
        {
            var cameraObject = new GameObject("camera");
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.transform.position = GlobePicker.LocalDirection(0, 0) * 3f;
                camera.transform.LookAt(Vector3.zero, Vector3.up);

                // A little right of and above the centre: north-east of (0, 0), which is r000. West would be ocean.
                var ray = camera.ViewportPointToRay(new Vector3(0.6f, 0.6f, 0f));
                Assert.AreEqual("r000", GlobePicker.Pick(ray, _globe.transform, 1f, _cells));
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
