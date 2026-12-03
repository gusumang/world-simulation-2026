using System.Collections;
using Earth.Stage;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Earth.Unity.Tests
{
    public class RegionDiveTests
    {
        private static readonly string[] Territory = { "r000", "r002" };

        private GameObject _host;
        private GameObject _globe;
        private Camera _camera;
        private OrbitCamera _orbit;
        private RegionView _view;
        private RegionDive _dive;
        private Vector3 _start;
        private float _fade = -1f;
        private string _dir;
        private readonly RegionViewTests.FakeView _world = RegionViewTests.View();

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("host");
            _globe = new GameObject("globe");
            _globe.transform.SetParent(_host.transform);
            _camera = new GameObject("camera").AddComponent<Camera>();
            _camera.transform.SetParent(_host.transform);
            _orbit = _camera.gameObject.AddComponent<OrbitCamera>();
            _orbit.SetView(30, 20, 3f);
            _start = _camera.transform.position;
            _view = new GameObject("view").AddComponent<RegionView>();
            _view.transform.SetParent(_host.transform);
            _dir = BuildingLoader.Dir;
            BuildingLoader.Dir = BuildingLoaderTests.RepoBuildings;
            InitView(BuildingManifest.Parse("id,kind,stage,group,source,size,status\n"));
            _dive = _host.AddComponent<RegionDive>();
            _dive.Init(_camera, _orbit, _view, _globe, TestMaps.Boxes(), null, alpha => _fade = alpha);
        }

        [TearDown]
        public void TearDown()
        {
            _view.Hide();
            Object.DestroyImmediate(_host);
            BuildingLoader.Dir = _dir;
        }

        private void InitView(BuildingManifest manifest)
        {
            var loader = _view.GetComponent<BuildingLoader>();
            if (loader == null)
            {
                loader = _view.gameObject.AddComponent<BuildingLoader>();
            }
            _view.Init(manifest, RegionViewTests.NoNature, RegionViewTests.AllGrass(), RegionViewTests.Culture(TestMaps.Boxes()), loader);
        }

        [UnityTest]
        public IEnumerator Enter_HoldsWhiteUntilReady()
        {
            InitView(RegionViewTests.Houses);
            _dive.Enter("r000", Territory, _world);
            _dive.Advance(RegionDive.Seconds);

            Assert.AreEqual(DiveState.Diving, _dive.State);
            Assert.AreEqual(1f, _fade, 1e-5f);
            while (!_view.Ready)
            {
                yield return null;
            }

            _dive.Advance(0.5f);
            Assert.AreEqual(DiveState.Region, _dive.State);
        }

        [Test]
        public void Enter_EmptyManifest_DoesNotHold()
        {
            _dive.Enter("r000", Territory, _world);
            _dive.Advance(RegionDive.Seconds);

            Assert.AreEqual(DiveState.Region, _dive.State);
        }

        private (Vector3 Focus, float Distance) Overview()
        {
            return RegionDive.Overview(_view.StageBounds, _camera.fieldOfView, _camera.aspect);
        }

        [Test]
        public void Overview_IsCentredAndFartherForBiggerLand()
        {
            var small = RegionDive.Overview(new Bounds(new Vector3(10f, 0f, 20f), new Vector3(40f, 2f, 40f)), 40f, 16f / 9f);
            var big = RegionDive.Overview(new Bounds(new Vector3(10f, 0f, 20f), new Vector3(200f, 2f, 200f)), 40f, 16f / 9f);

            Assert.AreEqual(new Vector3(10f, 0f, 20f), small.Focus);
            Assert.Greater(big.Distance, small.Distance * 4f);
        }

        [Test]
        public void Zoom_StaysBetweenCloseAndOneAndAHalfOverviews()
        {
            _dive.Enter("r000", Territory, _world);
            _dive.Advance(RegionDive.Seconds);
            var (focus, distance) = Overview();

            _dive.Zoom(-100f);
            Assert.Less(Vector3.Distance(RegionDive.StagePose(focus, distance * RegionDive.MaxZoomOut).Position, _camera.transform.position), 1e-2f);

            _dive.Zoom(100f);
            Assert.Less(Vector3.Distance(RegionDive.StagePose(focus, RegionDive.MinStageDistance).Position, _camera.transform.position), 1e-2f);
        }

        [Test]
        public void Enter_ThenFullTime_IsOnTheStage()
        {
            _dive.Enter("r000", Territory, _world);
            _dive.Advance(RegionDive.Seconds);

            Assert.AreEqual(DiveState.Region, _dive.State);
            Assert.IsFalse(_orbit.enabled);
            Assert.IsFalse(_globe.activeSelf);
            Assert.AreEqual(0f, _fade, 1e-5f);
            var (focus, distance) = Overview();
            var expected = RegionDive.StagePose(focus, distance).Position;
            Assert.Less(Vector3.Distance(expected, _camera.transform.position), 1e-3f);
        }

        [Test]
        public void Enter_AtTheWhitePoint_IsAllWhiteOverTheGlobe()
        {
            _dive.Enter("r000", Territory, _world);
            _dive.Advance(RegionDive.DiveSeconds + RegionDive.PlungeSeconds);

            Assert.AreEqual(1f, _fade, 1e-5f);
            Assert.IsTrue(_globe.activeSelf);
        }

        [Test]
        public void Exit_ThenFullTime_ReturnsToTheStart()
        {
            _dive.Enter("r000", Territory, _world);
            _dive.Advance(RegionDive.Seconds);

            _dive.Exit();
            _dive.Advance(RegionDive.Seconds);

            Assert.AreEqual(DiveState.Globe, _dive.State);
            Assert.IsTrue(_orbit.enabled);
            Assert.IsTrue(_globe.activeSelf);
            Assert.AreEqual(0f, _fade);
            Assert.Less(Vector3.Distance(_start, _camera.transform.position), 1e-4f);
            Assert.IsNull(_view.RegionId);
        }

        [Test]
        public void Enter_WhileDiving_IsIgnored()
        {
            _dive.Enter("r000", Territory, _world);
            _dive.Advance(0.5f);

            _dive.Enter("r001", new[] { "r001" }, _world);

            Assert.AreEqual(DiveState.Diving, _dive.State);
            _dive.Advance(RegionDive.Seconds);
            Assert.AreEqual(DiveState.Region, _dive.State);
            Assert.AreEqual("r000", _view.RegionId);
        }

        [Test]
        public void Pan_StaysOverTheSlab()
        {
            _dive.Enter("r000", Territory, _world);
            _dive.Advance(RegionDive.Seconds);

            _dive.Pan(new Vector3(1e6f, 0f, -1e6f));

            var focus = _camera.transform.position - RegionDive.StagePose(Vector3.zero, Overview().Distance).Position;
            var bounds = _view.StageBounds;
            Assert.AreEqual(bounds.max.x, focus.x, 1e-2f);
            Assert.AreEqual(bounds.min.z, focus.z, 1e-2f);
        }
    }
}
