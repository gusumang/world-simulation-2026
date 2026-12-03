using System;
using System.Collections;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.Render;
using Earth.Contracts.World;
using Earth.Geo;
using Earth.Stage;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Earth.Unity.Tests
{
    public class RegionViewTests
    {
        /// <summary>A snapshot of the three Boxes cells for the region view.</summary>
        public sealed class FakeView : IRenderView
        {
            public long Seq { get; set; }
            public WorldFrame World { get; set; }
            public RegionFrame Region(string regionId) => null;
            public VillageFrame Village(string regionId) => null;
            public IReadOnlyList<Marker> Markers => Array.Empty<Marker>();
            public IReadOnlyList<CausalEvent> NewEvents => System.Array.Empty<CausalEvent>();
            public CausalEvent Event(string id) => null;
            public IReadOnlyList<CausalEvent> CivEvents(string civId) => System.Array.Empty<CausalEvent>();
            public Earth.Contracts.World.CivState CivDetail(string civId) => null;
        }

        public static FakeView View(CivStage r000Stage = CivStage.Medieval, double r000Population = 200000)
        {
            return new FakeView
            {
                World = new WorldFrame
                {
                    Seed = 1,
                    Year = 1200,
                    Regions = new[]
                    {
                        new RegionSummary { Id = "r000", OwnerCivId = "a", Stage = r000Stage, Population = r000Population },
                        new RegionSummary { Id = "r001", OwnerCivId = "b", Stage = CivStage.Medieval, Population = 50000 },
                        new RegionSummary { Id = "r002", OwnerCivId = "a", Stage = CivStage.Medieval, Population = 100000 },
                    },
                },
            };
        }

        /// <summary>Houses only, pointing at real slimmed GLBs: one for Medieval, another for EarlyModern.</summary>
        public static readonly BuildingManifest Houses = BuildingManifest.Parse(
            "id,kind,stage,group,source,size,status\n" +
            "east_asia_medieval_house_01,house,Medieval,common,s,1,확인\n" +
            "west_europe_medieval_house_01,house,EarlyModern,common,s,1,확인\n");

        /// <summary>Houses and one farm (so the village gets fields).</summary>
        public static readonly BuildingManifest Farms = BuildingManifest.Parse(
            "id,kind,stage,group,source,size,status\n" +
            "east_asia_medieval_house_01,house,Medieval,common,s,1,확인\n" +
            "east_asia_medieval_farm_01,farm,Medieval,common,s,2,확인\n");

        public static readonly NatureManifest NoNature = NatureManifest.Parse("id,kind,biomes,source,size,status\n");

        /// <summary>A real slimmed nature GLB as the only tree, for every climate.</summary>
        public static readonly NatureManifest Conifers = NatureManifest.Parse(
            "id,kind,biomes,source,size,status\n" +
            "nature_conifer_01,tree,forest|grass|savanna|steppe|desert|tundra|ice,s,0.5,확인\n");

        /// <summary>One pixel, all grass.</summary>
        public static BiomeMap AllGrass()
        {
            var raw = new List<byte>();
            raw.AddRange(BitConverter.GetBytes(1));
            raw.AddRange(BitConverter.GetBytes(1));
            raw.AddRange(new byte[] { 0, 255, 0, 0, 0, 0, 0, 0 });
            var gz = new System.IO.MemoryStream();
            using (var zip = new System.IO.Compression.GZipStream(gz, System.IO.Compression.CompressionLevel.Optimal, true))
            {
                zip.Write(raw.ToArray(), 0, raw.Count);
            }

            return BiomeMap.Load(gz.ToArray());
        }

        public static StageCulture Culture(CellMap cells) => StageCulture.Load("civId,nameKo,cultureId\n", "regionId,kind,cultureId,fromYear,toYear\n",
            "region,kind,latMin,latMax,lonMin,lonMax,note\n", "cultureId,stage,group\n", cells);

        private CellMap _cells;
        private RegionView _view;
        private BuildingLoader _loader;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = BuildingLoader.Dir;
            BuildingLoader.Dir = BuildingLoaderTests.RepoBuildings;
            _cells = TestMaps.Boxes();
            _view = new GameObject("view").AddComponent<RegionView>();
            _loader = _view.gameObject.AddComponent<BuildingLoader>();
            _view.Init(Houses, NoNature, AllGrass(), Culture(_cells), _loader);
        }

        [TearDown]
        public void TearDown()
        {
            _view.Hide();
            Object.DestroyImmediate(_view.gameObject);
            BuildingLoader.Dir = _dir;
        }

        private IEnumerator UntilReady()
        {
            while (!_view.Ready)
            {
                yield return null;
            }
        }

        /// <summary>The building holders of a cell ("B {cell}/{slot}").</summary>
        private List<GameObject> Buildings(string cellId)
        {
            var found = new List<GameObject>();
            foreach (var t in _view.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("B " + cellId + "/"))
                {
                    found.Add(t.gameObject);
                }
            }

            return found;
        }

        private List<GameObject> Children(string holder)
        {
            var found = new List<GameObject>();
            foreach (var t in _view.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == holder)
                {
                    foreach (Transform b in t)
                    {
                        found.Add(b.gameObject);
                    }
                }
            }

            return found;
        }

        [UnityTest]
        public IEnumerator Show_StandsBuildingsOnOwnLandOnly()
        {
            _view.Show(_cells, new[] { "r000" }, "r000", View(), null);
            yield return UntilReady();

            var buildings = Buildings("r000");
            Assert.Greater(buildings.Count, 0);
            foreach (var b in buildings)
            {
                var d = b.transform.localPosition.normalized;
                var (lat, lon) = GeoMath.FromDirection(d.x, d.y, d.z);
                Assert.AreEqual("r000", _cells.RegionAt(lat, lon));
                Assert.Greater(b.transform.childCount, 0, b.name + " has its model");
            }
        }

        [Test]
        public void Show_NoMarkers()
        {
            _view.Show(_cells, new[] { "r000", "r002" }, "r000", View(), null);
            foreach (var t in _view.GetComponentsInChildren<Transform>(true))
            {
                Assert.IsFalse(t.name.StartsWith("Marker"), t.name);
            }
        }

        [UnityTest]
        public IEnumerator Show_NothingStandsOverTheSea()
        {
            // A small island: its coast squares are drawn as sea, so nothing may stand on them.
            var island = TestMaps.Island();
            _view.Init(Houses, NoNature, AllGrass(), Culture(island), _loader);
            var world = new FakeView
            {
                World = new WorldFrame
                {
                    Seed = 1,
                    Regions = new[] { new RegionSummary { Id = "r000", OwnerCivId = "a", Stage = CivStage.Medieval, Population = 2000000 } },
                },
            };
            _view.Show(island, new[] { "r000" }, "r000", world, null);
            yield return UntilReady();

            var centre = RegionSlab.Centre(island, "r000");
            var north = RegionSlab.North(centre);
            var east = Vector3.Cross(north, centre).normalized;
            Vector2 Plane(Vector3 p) => new Vector2(Vector3.Dot(p, east), Vector3.Dot(p, north));
            var slab = _view.transform.Find("Slab r000");
            var mesh = slab.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            var top = mesh.GetTriangles(0);

            var things = new List<Transform>();
            foreach (var t in slab.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("B ") || (t.parent != null && t.parent.name.StartsWith("Trees ")))
                {
                    things.Add(t);
                }
            }

            Assert.Greater(things.Count, 10);
            foreach (var thing in things)
            {
                var p = Plane(thing.localPosition);
                var on = false;
                for (var i = 0; i < top.Length && !on; i += 3)
                {
                    on = InTriangle(p, Plane(vertices[top[i]]), Plane(vertices[top[i + 1]]), Plane(vertices[top[i + 2]]));
                }

                Assert.IsTrue(on, thing.name + " at " + thing.localPosition);
            }
        }

        private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float Side(Vector2 u, Vector2 v, Vector2 w) => (v.x - u.x) * (w.y - u.y) - (v.y - u.y) * (w.x - u.x);
            float d1 = Side(a, b, p), d2 = Side(b, c, p), d3 = Side(c, a, p);
            const float e = 1e-7f;
            return !((d1 < -e || d2 < -e || d3 < -e) && (d1 > e || d2 > e || d3 > e));
        }

        [Test]
        public void GroundTextures_Incomplete_DetailOff()
        {
            var some = new Dictionary<string, Texture2D>();
            foreach (var name in new[] { "grass", "sand", "snow" })
            {
                some[name] = Texture2D.whiteTexture;
            }

            Assert.IsFalse(RegionView.GroundTexturesComplete(some));
            var all = new Dictionary<string, Texture2D>();
            foreach (var name in RegionView.GroundNames)
            {
                all[name] = Texture2D.whiteTexture;
            }

            Assert.IsTrue(RegionView.GroundTexturesComplete(all));
        }

        [Test]
        public void Show_DoesNotTouchGlobeMaterial()
        {
            var globe = new Material(Shader.Find("Earth/Globe"));
            _view.Show(_cells, new[] { "r000" }, "r000", View(), globe);

            var top = _view.transform.Find("Slab r000").GetComponent<MeshRenderer>().sharedMaterials[0];
            Assert.AreNotSame(globe, top);
            Assert.AreEqual(0f, globe.GetFloat("_Detail"));
            Assert.AreEqual(1f, top.GetFloat("_Detail"), "바닥 그림 8장(Resources/Ground)이 다 있으면 무대 바닥에 그림을 깐다");
            Object.DestroyImmediate(globe);
        }

        [Test]
        public void Show_ConesWhenNoNatureEntries()
        {
            _view.Show(_cells, new[] { "r000" }, "r000", View(), null);

            var trees = Children("Trees r000");
            Assert.Greater(trees.Count, 0);
            Assert.That(trees, Has.All.Matches<GameObject>(t => t.GetComponent<MeshFilter>().sharedMesh.name == "Cone"));
        }

        [UnityTest]
        public IEnumerator Show_DetailCell_StandsNatureModels()
        {
            _view.Init(Houses, Conifers, AllGrass(), Culture(_cells), _loader);
            _view.Show(_cells, new[] { "r000" }, "r000", View(), null);
            yield return UntilReady();

            var trees = Children("Trees r000");
            Assert.Greater(trees.Count, 0);
            Assert.That(trees, Has.All.Matches<GameObject>(t => t.name.StartsWith("nature_conifer_01")));
        }

        [Test]
        public void Show_Hamlet_HasFields_NoYard()
        {
            // r002 borders the capital r000, so it is no town: a hamlet of three farm-house pairs. Yards are not drawn.
            _view.Init(Farms, NoNature, AllGrass(), Culture(_cells), _loader);
            _view.Show(_cells, new[] { "r000", "r002" }, "r000", View(), null);

            var hamlet = Children("Ground r002");
            Assert.AreEqual(0, hamlet.FindAll(g => g.name == "Yard").Count);
            Assert.GreaterOrEqual(hamlet.FindAll(g => g.name == "Field").Count, 2);
        }

        [UnityTest]
        public IEnumerator Refresh_PopulationGrows_KeepsHolders_AddsNew()
        {
            _view.Show(_cells, new[] { "r000" }, "r000", View(), null);
            yield return UntilReady();
            var before = Buildings("r000").ConvertAll(b => b.GetInstanceID());
            Assert.Greater(before.Count, 0);

            _view.Refresh(View(r000Population: 2000000));
            yield return UntilReady();

            var after = Buildings("r000").ConvertAll(b => b.GetInstanceID());
            CollectionAssert.IsSubsetOf(before, after);
            Assert.Greater(after.Count, before.Count);
        }

        [UnityTest]
        public IEnumerator Refresh_StageChange_SameHolders_NewModels()
        {
            _view.Show(_cells, new[] { "r000" }, "r000", View(), null);
            yield return UntilReady();
            var before = Buildings("r000").ConvertAll(b => b.GetInstanceID());
            Assert.Greater(before.Count, 0);

            _view.Refresh(View(CivStage.EarlyModern));
            yield return UntilReady();

            var after = Buildings("r000");
            CollectionAssert.AreEquivalent(before, after.ConvertAll(b => b.GetInstanceID()));
            foreach (var holder in after)
            {
                Assert.AreEqual(1, holder.transform.childCount, holder.name);
                StringAssert.StartsWith("west_europe_medieval_house_01", holder.transform.GetChild(0).name);
            }
        }

        [UnityTest]
        public IEnumerator Refresh_HousesOnly_KeepsTrees()
        {
            // r002's trees (r000, the big box, grows none with seed 1: its woods noise stays under the threshold).
            _view.Show(_cells, new[] { "r000", "r002" }, "r000", View(), null);
            yield return UntilReady();
            var trees = Children("Trees r002").ConvertAll(t => t.GetInstanceID());
            Assert.Greater(trees.Count, 0);

            _view.Refresh(View(r000Population: 300000));
            yield return UntilReady();

            CollectionAssert.AreEqual(trees, Children("Trees r002").ConvertAll(t => t.GetInstanceID()));
        }

        private Mesh RoadMesh() => _view.transform.Find("Slab r000/Roads")?.GetComponent<MeshFilter>().sharedMesh;

        [Test]
        public void Show_HasRoadMesh()
        {
            _view.Show(_cells, new[] { "r000", "r002" }, "r000", View(), null);
            Assert.IsNotNull(RoadMesh());
            Assert.Greater(RoadMesh().vertexCount, 0);
        }

        [Test]
        public void Refresh_HousesOnly_KeepsRoadMesh()
        {
            _view.Show(_cells, new[] { "r000", "r002" }, "r000", View(), null);
            var mesh = RoadMesh();
            _view.Refresh(View(r000Population: 300000));
            Assert.AreSame(mesh, RoadMesh());
        }

        [Test]
        public void Describe_CountsCitiesAndRoads()
        {
            _view.Show(_cells, new[] { "r000", "r002" }, "r000", View(), null);
            var line = _view.Describe();
            StringAssert.Contains("도시 1곳", line);
            StringAssert.Contains("길 ", line);
        }
    }
}
