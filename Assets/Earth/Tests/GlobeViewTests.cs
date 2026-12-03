#nullable enable
using System;
using System.Collections.Generic;
using Earth.Contracts.Causality;
using Earth.Contracts.Render;
using Earth.Geo;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Earth.Unity.Tests
{
    public class GlobeViewTests
    {
        private GlobeView _globe = null!;

        private sealed class FakeView : IRenderView
        {
            public long Seq { get; set; }

            public WorldFrame World { get; set; } = new WorldFrame();

            public IReadOnlyList<Marker> Markers => Array.Empty<Marker>();

            public RegionFrame? Region(string regionId) => null;

            public VillageFrame? Village(string regionId) => null;

            public IReadOnlyList<CausalEvent> NewEvents => System.Array.Empty<CausalEvent>();

            public CausalEvent? Event(string id) => null;

            public IReadOnlyList<CausalEvent> CivEvents(string civId) => System.Array.Empty<CausalEvent>();
            public Earth.Contracts.World.CivState CivDetail(string civId) => null;
        }

        /// <summary>A snapshot of the two regions r000 and r001: (owner, ChangedSeq) each.</summary>
        private static IRenderView View(long seq, (string? Owner, long ChangedSeq) r000, (string? Owner, long ChangedSeq) r001)
        {
            return new FakeView
            {
                Seq = seq,
                World = new WorldFrame
                {
                    Regions = new[]
                    {
                        new RegionSummary { Id = "r000", OwnerCivId = r000.Owner, ChangedSeq = r000.ChangedSeq },
                        new RegionSummary { Id = "r001", OwnerCivId = r001.Owner, ChangedSeq = r001.ChangedSeq },
                    },
                },
            };
        }

        private Color32 Pixel(int k)
        {
            return _globe.Palette.GetPixel(k, 0);
        }

        [SetUp]
        public void SetUp()
        {
            var cells = new CellMap(4, 2, new ushort[] { 0, 1, 2, 0, 0, 1, 2, 0 }, new[] { new Cell { Id = "r000" }, new Cell { Id = "r001" } });
            _globe = new GameObject("globe").AddComponent<GlobeView>();
            _globe.Build(cells, RegionViewTests.AllGrass());
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_globe.gameObject);
        }

        [Test]
        public void Build_PaletteIsOceanThenUnowned()
        {
            Assert.AreEqual(3, _globe.Palette.width);
            Assert.AreEqual(CivColors.Ocean, Pixel(0));
            Assert.AreEqual(CivColors.Unowned, Pixel(1));
            Assert.AreEqual(CivColors.Unowned, Pixel(2));
        }

        [Test]
        public void Apply_PaintsOwnerColour()
        {
            _globe.Apply(View(1, (null, 1), ("a", 1)));

            Assert.AreEqual(CivColors.For("a"), Pixel(2));
            Assert.AreEqual(CivColors.Unowned, Pixel(1));
            Assert.AreEqual(CivColors.Ocean, Pixel(0));
        }

        [Test]
        public void Apply_OnlyChangedRegions()
        {
            _globe.Apply(View(1, ("a", 1), ("a", 1)));

            // r000 has a new owner but an old ChangedSeq: it must be left alone. r001 changed at Seq 2: repainted.
            _globe.Apply(View(2, ("b", 1), ("c", 2)));

            Assert.AreEqual(CivColors.For("a"), Pixel(1));
            Assert.AreEqual(CivColors.For("c"), Pixel(2));
        }

        [Test]
        public void Apply_SeqWentBack_RepaintsAll()
        {
            _globe.Apply(View(5, ("a", 5), ("b", 5)));

            _globe.Apply(View(2, (null, 1), ("c", 1)));

            Assert.AreEqual(CivColors.Unowned, Pixel(1));
            Assert.AreEqual(CivColors.For("c"), Pixel(2));
        }

        [Test]
        public void Apply_OwnerLost_BackToUnowned()
        {
            _globe.Apply(View(1, ("a", 1), ("a", 1)));

            _globe.Apply(View(2, (null, 2), ("a", 1)));

            Assert.AreEqual(CivColors.Unowned, Pixel(1));
            Assert.AreEqual(CivColors.For("a"), Pixel(2));
        }

        [Test]
        public void Build_SphereCarriesDirectionsInUv0AndNormals()
        {
            var mesh = _globe.GetComponent<MeshFilter>().sharedMesh;
            var uvs = new List<Vector3>();
            mesh.GetUVs(0, uvs);
            var vertices = mesh.vertices;
            var normals = mesh.normals;

            Assert.AreEqual(vertices.Length, uvs.Count);
            for (var i = 0; i < vertices.Length; i++)
            {
                Assert.Less(Vector3.Distance(vertices[i], uvs[i]), 1e-5f);
                Assert.Less(Vector3.Distance(vertices[i], normals[i]), 1e-5f);
            }
        }

        [Test]
        public void BiomeTextures_MatchFileBytes()
        {
            var raw = new List<byte>();
            raw.AddRange(BitConverter.GetBytes(2));
            raw.AddRange(BitConverter.GetBytes(1));
            raw.AddRange(new byte[] { 10, 20, 30, 40, 50, 60, 45, 0 });
            raw.AddRange(new byte[] { 0, 0, 0, 0, 0, 0, 255, 0 });
            var gz = new System.IO.MemoryStream();
            using (var zip = new System.IO.Compression.GZipStream(gz, System.IO.Compression.CompressionLevel.Optimal, true))
            {
                zip.Write(raw.ToArray(), 0, raw.Count);
            }

            var (a, b) = GlobeView.BiomeTextures(Earth.Stage.BiomeMap.Load(gz.ToArray()));
            Assert.AreEqual(new Color32(10, 20, 30, 40), a.GetPixels32()[0]);
            Assert.AreEqual(new Color32(50, 60, 45, 0), b.GetPixels32()[0]);
            Assert.AreEqual(new Color32(0, 0, 255, 0), b.GetPixels32()[1]);
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }

        [Test]
        public void Highlight_LowersAlphaOfThatCivOnly_AndNullRestores()
        {
            _globe.Apply(View(1, ("a", 1), ("b", 1)));

            _globe.Highlight("a");

            Assert.Less(Pixel(1).a, 255);
            Assert.AreEqual(255, Pixel(2).a);
            Assert.AreEqual(CivColors.For("a").r, Pixel(1).r);

            _globe.Highlight(null);

            Assert.AreEqual(CivColors.For("a"), Pixel(1));
        }
    }
}
