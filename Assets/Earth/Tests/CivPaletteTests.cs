#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.Render;
using Earth.Core.Wars;
using NUnit.Framework;
using UnityEngine;

namespace Earth.Unity.Tests
{
    public class CivPaletteTests
    {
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

        /// <summary>A row of regions r000, r001, ... each owned by the civ at the same position; neighbours are the ones next to each other.</summary>
        private static (IRenderView View, WorldAdjacency Adjacency) Row(params string[] owners)
        {
            var regions = owners.Select((o, i) => new RegionSummary { Id = "r" + i.ToString("D3"), OwnerCivId = o }).ToArray();
            var pairs = Enumerable.Range(0, owners.Length - 1).Select(i => ("r" + i.ToString("D3"), "r" + (i + 1).ToString("D3")));
            return (new FakeView { World = new WorldFrame { Regions = regions } }, WorldAdjacency.FromPairs(pairs));
        }

        [Test]
        public void Neighbours_GetDifferentColours()
        {
            var (view, adjacency) = Row("a", "b", "c", "a");
            var palette = new CivPalette(adjacency);

            var a = palette.For("a", view);
            var b = palette.For("b", view);
            var c = palette.For("c", view);

            Assert.AreNotEqual(a, b);
            Assert.AreNotEqual(b, c);
        }

        [Test]
        public void SameCiv_KeepsItsColour()
        {
            var (view, adjacency) = Row("a", "b");
            var palette = new CivPalette(adjacency);

            var first = palette.For("a", view);
            palette.For("b", view);

            Assert.AreEqual(first, palette.For("a", view));
        }

        [Test]
        public void ManyCivs_NeverShareAColour()
        {
            var owners = Enumerable.Range(0, 60).Select(i => "civ" + i).ToArray();
            var (view, adjacency) = Row(owners);
            var palette = new CivPalette(adjacency);

            var colours = owners.Select(o => palette.For(o, view)).ToList();

            Assert.AreEqual(colours.Count, colours.Distinct().Count());
        }

        [Test]
        public void NoAdjacency_UsesTheIdHash()
        {
            var (view, _) = Row("a", "b");

            Assert.AreEqual(CivColors.For("a"), new CivPalette(null).For("a", view));
        }

        [Test]
        public void Known_CivWithoutLand_UsesTheIdHash()
        {
            var (_, adjacency) = Row("a", "b");

            Assert.AreEqual(CivColors.For("landless"), new CivPalette(adjacency).Known("landless"));
        }
    }
}
