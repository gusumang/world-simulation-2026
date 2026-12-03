using System.Collections.Generic;
using Earth.Contracts.Render;
using Earth.Geo;
using NUnit.Framework;
using UnityEngine;

namespace Earth.Unity.Tests
{
    public class RegionSlabTests
    {
        private static IEnumerable<int> TopIndices(Mesh mesh)
        {
            return mesh.GetTriangles(0);
        }

        private static (double Lat, double Lon) LatLon(Vector3 direction)
        {
            return GeoMath.FromDirection(direction.x, direction.y, direction.z);
        }

        [Test]
        public void Build_TopVerticesLieInTheRegion()
        {
            var cells = TestMaps.Boxes();
            var mesh = RegionSlab.Build(cells, new[] { "r000" }, RegionSlab.Centre(cells, "r000"));
            var uvs = new List<Vector3>();
            mesh.GetUVs(0, uvs);

            var count = 0;
            foreach (var i in TopIndices(mesh))
            {
                var (lat, lon) = LatLon(uvs[i]);
                Assert.AreEqual("r000", cells.RegionAt(lat, lon));
                count++;
            }

            Assert.Greater(count, 0);
        }

        [Test]
        public void Build_TopIsTheTangentPlane()
        {
            var cells = TestMaps.Boxes();
            var centre = RegionSlab.Centre(cells, "r000");
            var mesh = RegionSlab.Build(cells, new[] { "r000" }, RegionSlab.Centre(cells, "r000"));
            var vertices = mesh.vertices;

            foreach (var i in TopIndices(mesh))
            {
                Assert.Less(Mathf.Abs(Vector3.Dot(vertices[i], centre) - 1f), 1e-4f);
            }
        }

        [Test]
        public void Build_HasWalls()
        {
            var cells = TestMaps.Boxes();
            var centre = RegionSlab.Centre(cells, "r000");
            var mesh = RegionSlab.Build(cells, new[] { "r000" }, RegionSlab.Centre(cells, "r000"));
            var vertices = mesh.vertices;

            // r000 lies in open sea: the slab's edge is sea, whose walls go down to the bottom.
            Assert.AreEqual(5, mesh.subMeshCount);
            var bottom = false;
            foreach (var i in mesh.GetTriangles(3))
            {
                bottom |= Mathf.Abs(Vector3.Dot(vertices[i], centre) - 0.98f) < 1e-4f;
            }

            Assert.IsTrue(bottom);
        }

        [Test]
        public void Build_RegionAcrossTheDateLine_KeepsBothSides()
        {
            var cells = TestMaps.Boxes();
            var mesh = RegionSlab.Build(cells, new[] { "r001" }, RegionSlab.Centre(cells, "r001"));
            var uvs = new List<Vector3>();
            mesh.GetUVs(0, uvs);

            bool east = false, west = false;
            foreach (var i in TopIndices(mesh))
            {
                var lon = LatLon(uvs[i]).Lon;
                east |= lon > 170;
                west |= lon < -170;
            }

            Assert.IsTrue(east);
            Assert.IsTrue(west);
        }

        [Test]
        public void Build_SameInputSameMesh()
        {
            var cells = TestMaps.Boxes();

            CollectionAssert.AreEqual(RegionSlab.Build(cells, new[] { "r000" }, RegionSlab.Centre(cells, "r000")).vertices, RegionSlab.Build(cells, new[] { "r000" }, RegionSlab.Centre(cells, "r000")).vertices);
        }
    
        private static WorldFrame World(string r000, string r001, string r002)
        {
            return new WorldFrame
            {
                Regions = new[]
                {
                    new RegionSummary { Id = "r000", OwnerCivId = r000 },
                    new RegionSummary { Id = "r001", OwnerCivId = r001 },
                    new RegionSummary { Id = "r002", OwnerCivId = r002 },
                },
            };
        }

        [Test]
        public void Territory_SameOwnerWithinAngle()
        {
            // r002 is next to r000; r001 has the same owner but is about 140 degrees away.
            CollectionAssert.AreEquivalent(new[] { "r000", "r002" }, RegionSlab.Territory(World("a", "a", "a"), TestMaps.Boxes(), "r000"));
        }

        [Test]
        public void Territory_OtherOwnerLeftOut()
        {
            CollectionAssert.AreEquivalent(new[] { "r000" }, RegionSlab.Territory(World("a", "a", "b"), TestMaps.Boxes(), "r000"));
        }

        [Test]
        public void Territory_Unowned_IsJustThatCell()
        {
            CollectionAssert.AreEquivalent(new[] { "r000" }, RegionSlab.Territory(World(null, null, null), TestMaps.Boxes(), "r000"));
        }

        [Test]
        public void Build_Coast_HasSeaBelowTheLand()
        {
            var cells = TestMaps.Boxes();
            var centre = RegionSlab.Centre(cells, "r000");
            var mesh = RegionSlab.Build(cells, new[] { "r000" }, centre);
            var vertices = mesh.vertices;

            var sea = mesh.GetTriangles(2);
            Assert.Greater(sea.Length, 0);
            foreach (var i in sea)
            {
                Assert.Less(Mathf.Abs(Vector3.Dot(vertices[i], centre) - (1f - RegionSlab.SeaDrop)), 1e-4f);
            }
        }

        [Test]
        public void Build_InlandBorder_HasNoSea()
        {
            // r002 is land right east of r000: no sea may cover it.
            var cells = TestMaps.Boxes();
            var mesh = RegionSlab.Build(cells, new[] { "r000" }, RegionSlab.Centre(cells, "r000"));
            var uvs = new List<Vector3>();
            mesh.GetUVs(0, uvs);

            foreach (var i in mesh.GetTriangles(2))
            {
                var (lat, lon) = LatLon(uvs[i]);
                Assert.IsFalse(lat > 11 && lat < 29 && lon > 51 && lon < 59, "sea at " + lat + ", " + lon);
            }
        }

        [Test]
        public void Build_SurroundingsReachAboutSurroundKm()
        {
            // r000's southern coast is at latitude 10; the drawn sea goes about SurroundKm (9 degrees) further south.
            var cells = TestMaps.Boxes();
            var mesh = RegionSlab.Build(cells, new[] { "r000" }, RegionSlab.Centre(cells, "r000"));
            var uvs = new List<Vector3>();
            mesh.GetUVs(0, uvs);

            var south = 90.0;
            foreach (var i in mesh.GetTriangles(2))
            {
                south = System.Math.Min(south, LatLon(uvs[i]).Lat);
            }

            Assert.Less(south, 10.0 - RegionSlab.SurroundKm / 111.2 + 0.5);
        }

        [Test]
        public void Build_OtherLand_IsLevelWithTheTerritory()
        {
            // r002 (land east of r000, not in the territory) is drawn as plain land at the territory's height.
            var cells = TestMaps.Boxes();
            var centre = RegionSlab.Centre(cells, "r000");
            var mesh = RegionSlab.Build(cells, new[] { "r000" }, centre);
            var vertices = mesh.vertices;
            var uvs = new List<Vector3>();
            mesh.GetUVs(0, uvs);

            var count = 0;
            foreach (var i in mesh.GetTriangles(4))
            {
                Assert.Less(Mathf.Abs(Vector3.Dot(vertices[i], centre) - 1f), 1e-4f);
                var (lat, lon) = LatLon(uvs[i]);
                count += cells.RegionAt(lat, lon) == "r002" ? 1 : 0;
            }

            Assert.Greater(count, 0);
        }

        [Test]
        public void OnTerritory_MatchesTheDrawnTop()
        {
            // Every top-centre of a territory square is on the territory; every sea square's centre is not.
            var cells = TestMaps.Island();
            var centre = RegionSlab.Centre(cells, "r000");
            var ids = new[] { "r000" };
            var mesh = RegionSlab.Build(cells, ids, centre);
            var onTerritory = RegionSlab.OnTerritory(cells, ids, centre);
            var vertices = mesh.vertices;
            foreach (var (sub, expected) in new[] { (0, true), (2, false) })
            {
                var triangles = mesh.GetTriangles(sub);
                Assert.Greater(triangles.Length, 0);
                for (var t = 0; t < triangles.Length; t += 6)
                {
                    // Two triangles per square: the middle of its diagonal is the square's centre.
                    var middle = (vertices[triangles[t]] + vertices[triangles[t + 2]]) / 2f;
                    var onPlane = middle + centre * (1f - Vector3.Dot(middle, centre));
                    Assert.AreEqual(expected, onTerritory(onPlane));
                }
            }
        }

        [Test]
        public void Build_TwoCells_TopInEither()
        {
            var cells = TestMaps.Boxes();
            var mesh = RegionSlab.Build(cells, new[] { "r000", "r002" }, RegionSlab.Centre(cells, "r000"));
            var uvs = new List<Vector3>();
            mesh.GetUVs(0, uvs);

            var seen = new HashSet<string>();
            foreach (var i in TopIndices(mesh))
            {
                var (lat, lon) = LatLon(uvs[i]);
                seen.Add(cells.RegionAt(lat, lon));
            }

            CollectionAssert.AreEquivalent(new[] { "r000", "r002" }, seen);
        }
    }
}
