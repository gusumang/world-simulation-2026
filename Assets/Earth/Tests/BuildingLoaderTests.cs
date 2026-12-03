using System.Collections;
using System.IO;
using System.Threading.Tasks;
using Earth.Contracts.World;
using Earth.Stage;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Earth.Unity.Tests
{
    public class BuildingLoaderTests
    {
        /// <summary>A real slimmed GLB from the repo (the manifest's first row).</summary>
        public static readonly BuildingEntry House = new BuildingEntry("east_asia_medieval_house_01", "house", CivStage.Medieval, "east_asia", "", 1.0, "확인");

        public static string RepoBuildings => Path.GetFullPath(Path.Combine(Application.dataPath, "../../data/buildings"));

        private BuildingLoader _loader;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = BuildingLoader.Dir;
            BuildingLoader.Dir = RepoBuildings;
            _loader = new GameObject("loader").AddComponent<BuildingLoader>();
        }

        [TearDown]
        public void TearDown()
        {
            _loader.Clear();
            Object.DestroyImmediate(_loader.gameObject);
            BuildingLoader.Dir = _dir;
        }

        public static IEnumerator Wait<T>(Task<T> task)
        {
            while (!task.IsCompleted)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Template_LoadsOnceAndSitsOnTheGround()
        {
            var first = _loader.Template(House);
            var second = _loader.Template(House);
            yield return Wait(first);

            Assert.AreSame(first, second);
            Assert.IsNotNull(first.Result);
            var copy = _loader.Spawn(first.Result, _loader.transform);
            var bounds = new Bounds();
            var any = false;
            foreach (var r in copy.GetComponentsInChildren<Renderer>())
            {
                if (!any)
                {
                    bounds = r.bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }

            Assert.IsTrue(any);
            Assert.AreEqual(0f, bounds.min.y, 1e-4f);
            Assert.AreEqual((float)(House.Size * VillagePlan.HouseSize), Mathf.Max(bounds.size.x, bounds.size.z), 1e-4f);
        }

        [UnityTest]
        public IEnumerator Template_MissingFile_ReturnsNullOnce()
        {
            var missing = new BuildingEntry("no_such_building", "house", CivStage.Medieval, "east_asia", "", 1.0, "확인");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("no_such_building"));
            var first = _loader.Template(missing);
            yield return Wait(first);
            var second = _loader.Template(missing);
            yield return Wait(second);

            Assert.IsNull(first.Result);
            Assert.IsNull(second.Result);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Clear_WhileLoading_DiscardsLateResults()
        {
            var task = _loader.Template(House);
            _loader.Clear();
            yield return Wait(task);

            Assert.IsNull(task.Result);
            Assert.AreEqual(0, _loader.transform.childCount);
        }

        [UnityTest]
        public IEnumerator Clear_RemovesEverything()
        {
            var task = _loader.Template(House);
            yield return Wait(task);
            for (var i = 0; i < 3; i++)
            {
                _loader.Spawn(task.Result, _loader.transform);
            }

            _loader.Clear();

            Assert.AreEqual(0, _loader.transform.childCount);
        }
    }
}
