using System.Linq;
using Earth.Contracts.Render;
using Earth.Contracts.World;
using Earth.Core.Wars;
using NUnit.Framework;

namespace Earth.Unity.Tests
{
    public class CivInfoTests
    {
        private static readonly CivNames Names = CivNames.Parse("{\"names\":{\"a\":\"가나라\"}}");

        private static readonly WorldAdjacency Adjacency = WorldAdjacency.FromPairs(new[] { ("r000", "r002"), ("r001", "r002"), ("r001", "r003"), ("r003", "r004") });

        private static WorldFrame World()
        {
            return new WorldFrame
            {
                Civs = new[]
                {
                    new CivFrame { Id = "a", DisplayName = "a", CultureId = "han", Stage = CivStage.Medieval },
                    new CivFrame { Id = "b", DisplayName = "b", Stage = CivStage.Prehistory },
                    new CivFrame { Id = "c", DisplayName = "c", Stage = CivStage.Prehistory },
                },
                Regions = new[]
                {
                    new RegionSummary { Id = "r000", OwnerCivId = "a", Population = 100.9 },
                    new RegionSummary { Id = "r001", OwnerCivId = "a", Population = 50 },
                    new RegionSummary { Id = "r002", OwnerCivId = "b", Population = 300 },
                    new RegionSummary { Id = "r003", OwnerCivId = "c", Population = 10 },
                    new RegionSummary { Id = "r004", OwnerCivId = "c", Population = 10 },
                    new RegionSummary { Id = "r005", OwnerCivId = null, Population = 999 },
                },
            };
        }

        [Test]
        public void For_SumsOnlyThatCivsRegions_AndUsesTheKoreanName()
        {
            var info = CivInfo.For(World(), "a", Names, Adjacency);

            Assert.AreEqual("가나라", info.Name);
            Assert.AreEqual("중세", info.Stage);
            Assert.AreEqual(1, info.StageIndex);
            Assert.AreEqual("han", info.Culture);
            Assert.AreEqual(2, info.Regions);
            Assert.AreEqual(150, info.Population);
        }

        [Test]
        public void For_BarsAreRelativeToTheBiggestCountry()
        {
            var info = CivInfo.For(World(), "a", Names, Adjacency);

            Assert.AreEqual(1f, info.RegionsShare, 1e-5);
            Assert.AreEqual(150.9f / 300f, info.PopulationShare, 1e-5);
        }

        [Test]
        public void For_NeighboursAreOtherCivsTouchingItsRegions()
        {
            var info = CivInfo.For(World(), "a", Names, Adjacency);

            CollectionAssert.AreEquivalent(new[] { "b", "c" }, info.NeighbourIds.ToArray());
        }

        private static readonly TraitNames Forms = TraitNames.Parse(
            "{\"political\":[{\"id\":\"kingdom\",\"nameKo\":\"왕정\"}],\"military\":[]}", "{\"ideologies\":[]}", "{\"policies\":[]}");

        [Test]
        public void CivInfo_reads_state_values()
        {
            var state = new CivState { Id = "a" };
            state.PoliticalSystem.Form = "kingdom";
            state.PoliticalSystem.Legitimacy = 0.6;
            state.Society.Literacy = 0.3;
            state.Military.Mobilization = 0.5;
            state.Military.Professionalism = 0.4;

            var info = CivInfo.For(World(), "a", Names, Adjacency, state, Forms);

            Assert.AreEqual("a", info.Id);
            Assert.AreEqual("왕정", info.Form);
            Assert.AreEqual(0.2, info.Military.Value, 1e-9);
            Assert.AreEqual(0.3, info.Literacy.Value, 1e-9);
            Assert.AreEqual(0.6, info.Legitimacy.Value, 1e-9);
            Assert.AreEqual(19, info.Traits.Count);
            Assert.IsNull(info.Score);
        }

        [Test]
        public void CivInfo_without_traits_has_null_military()
        {
            var info = CivInfo.For(World(), "a", Names, Adjacency, new CivState { Id = "a" }, Forms);

            Assert.AreEqual("", info.Form);
            Assert.IsNull(info.Military);
            Assert.IsNull(info.Literacy);
            Assert.IsNull(info.Legitimacy);
            Assert.AreEqual(0, info.Traits.Count);
        }

        [Test]
        public void For_UnknownCiv_IsNull()
        {
            Assert.IsNull(CivInfo.For(World(), "zzz", Names, Adjacency));
        }
    }
}
