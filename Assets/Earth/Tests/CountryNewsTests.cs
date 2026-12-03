using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Chronicle;
using Earth.Contracts.Causality;
using Earth.Contracts.Render;
using Earth.Contracts.World;
using NUnit.Framework;

namespace Earth.Unity.Tests
{
    public class CountryNewsTests
    {
        internal const string TemplateJson = @"{
  ""timeline"": {
    ""war.declared"": { ""neutral"": ""{0:이} {1}에 전쟁을 선포"", ""roles"": [""{o}에 전쟁을 선포"", ""{o:이} 전쟁을 걸어 옴""] },
    ""war.ended"": { ""neutral"": ""{0:과} {1}의 전쟁이 끝남"", ""roles"": [""{o:과}의 전쟁이 끝남"", ""{o:과}의 전쟁이 끝남""] }
  },
  ""people"": { ""war.declared"": { ""group"": ""사람들"", ""roles"": [[""걱정이야""], [""어쩌지""]] },
    ""migration.flow"": { ""group"": ""떠나는 사람들"", ""roles"": [[""떠난대""]] } }, ""mood"": {}, ""recall"": [], ""daily"": [], ""jobs"": {}
}";

        internal sealed class FakeView : IRenderView
        {
            public long Seq { get; set; }
            public WorldFrame World { get; set; } = new WorldFrame();
            public IReadOnlyList<Marker> Markers { get; set; } = Array.Empty<Marker>();
            public List<CausalEvent> Log { get; } = new List<CausalEvent>();
            public RegionFrame Region(string regionId) => null;
            public VillageFrame Village(string regionId) => null;
            public IReadOnlyList<CausalEvent> NewEvents => Array.Empty<CausalEvent>();
            public CausalEvent Event(string id) => Log.FirstOrDefault(e => e.Id == id);
            public IReadOnlyList<CausalEvent> CivEvents(string civId) => Log.Where(e => e.TopInputs.Any(i => i.Name == "civ:" + civId)).ToList();
            public Earth.Contracts.World.CivState CivDetail(string civId) => null;
        }

        internal static CausalEvent Ev(string id, string kind, double time, params string[] civs)
        {
            var e = new CausalEvent { Id = id, Kind = kind, Time = time };
            foreach (var c in civs)
            {
                e.TopInputs.Add(new CausalInput { Name = "civ:" + c, Contribution = 1 });
            }

            return e;
        }

        internal static CountryNews NewNews()
        {
            var names = new ChronicleNames { Civ = id => id == "rome" ? "로마" : id == "carthage" ? "카르타고" : id };
            return new CountryNews(ChronicleTemplates.Parse(TemplateJson), ResidentNames.Parse("cultureId,fromYear,toYear,gender,names\n"), names, 1);
        }

        internal static FakeView View()
        {
            return new FakeView
            {
                World = new WorldFrame
                {
                    Year = -200,
                    Regions = new[]
                    {
                        new RegionSummary { Id = "r000", OwnerCivId = "rome" },
                        new RegionSummary { Id = "r001", OwnerCivId = "carthage" },
                        new RegionSummary { Id = "r002", OwnerCivId = "rome" },
                    },
                    Civs = new[]
                    {
                        new CivFrame { Id = "rome", Stage = CivStage.Medieval },
                        new CivFrame { Id = "carthage", Stage = CivStage.Medieval },
                    },
                },
            };
        }

        [Test]
        public void Select_builds_the_chronicle_from_civ_events()
        {
            var view = View();
            view.Log.Add(Ev("b", "war.declared", -300, "carthage", "rome"));
            view.Log.Add(Ev("a", "war.declared", -218, "rome", "carthage"));
            var news = NewNews();
            news.Select("rome", view);
            Assert.AreEqual("rome", news.CivId);
            Assert.AreEqual(2, news.Chronicle.Lines.Count);
            Assert.AreEqual("a", news.Chronicle.Lines[0].Events[0].Id);
            StringAssert.Contains("카르타고", news.Chronicle.Lines[0].Text);
            var first = news.Chronicle;
            news.Select("rome", view);
            Assert.AreSame(first, news.Chronicle);
        }

        [Test]
        public void Absorb_adds_new_lines_to_the_chronicle_newest_first()
        {
            var view = View();
            view.Log.Add(Ev("a", "war.declared", -218, "rome", "carthage"));
            var news = NewNews();
            news.Select("rome", view);
            news.Absorb(new[] { Ev("b", "war.ended", -201, "rome", "carthage"), Ev("c", "war.ended", -150, "third", "carthage") }, view);
            Assert.AreEqual(2, news.Chronicle.Lines.Count);
            Assert.AreEqual(-201, news.Chronicle.Lines[0].Year);
            Assert.AreEqual("b", news.Chronicle.Lines[0].Events[0].Id);
        }

        [Test]
        public void Absorb_queues_feed_events_only_while_the_feed_is_open()
        {
            var view = View();
            var news = NewNews();
            news.Select("rome", view);
            news.Absorb(new[] { Ev("a", "war.declared", -218, "rome", "carthage") }, view);
            Assert.AreEqual(0, news.Feed.PendingGroups);
            Assert.AreEqual(1, news.Chronicle.Lines.Count, "the chronicle follows regardless");

            news.OpenFeed(new FeedSituation { Year = -200 });
            news.Absorb(new[] { Ev("b", "war.declared", -217, "rome", "carthage") }, view);
            Assert.AreEqual(1, news.Feed.PendingGroups);

            news.CloseFeed();
            news.Absorb(new[] { Ev("c", "war.declared", -216, "carthage", "rome") }, view);
            Assert.AreEqual(1, news.Feed.PendingGroups);
        }

        [Test]
        public void Absorb_queues_untagged_events_by_the_owner_at_that_moment()
        {
            var view = View();
            var news = NewNews();
            news.Select("rome", view);
            news.OpenFeed(new FeedSituation { Year = -200 });
            var m1 = Ev("m1", "migration.flow", -200);
            m1.RegionId = "r000";
            var m2 = Ev("m2", "migration.flow", -200);
            m2.RegionId = "r001";
            news.Absorb(new[] { m1, m2 }, view);
            Assert.AreEqual(1, news.Feed.PendingGroups);

            // r001 changes hands: the next frame's events see the new owner.
            view.World = new WorldFrame
            {
                Year = -199,
                Civs = view.World.Civs,
                Regions = new[]
                {
                    new RegionSummary { Id = "r000", OwnerCivId = "rome" },
                    new RegionSummary { Id = "r001", OwnerCivId = "rome" },
                    new RegionSummary { Id = "r002", OwnerCivId = "rome" },
                },
            };
            var m3 = Ev("m3", "migration.flow", -199);
            m3.RegionId = "r001";
            news.Absorb(new[] { m3 }, view);
            var line = news.Feed.Next(0, new FeedSituation { Year = -199 });
            CollectionAssert.AreEqual(new[] { "m1", "m3" }, line.Events.Select(e => e.Id).ToArray());
        }

        [Test]
        public void Clear_stops_absorbing()
        {
            var view = View();
            var news = NewNews();
            news.Select("rome", view);
            news.Clear();
            Assert.IsNull(news.CivId);
            Assert.DoesNotThrow(() => news.Absorb(new[] { Ev("a", "war.declared", -218, "rome", "carthage") }, view));
            news.Select("rome", view);
            Assert.IsNotNull(news.Chronicle);
        }

        [Test]
        public void Absorb_before_any_selection_does_nothing()
        {
            Assert.DoesNotThrow(() => NewNews().Absorb(new[] { Ev("b", "war.ended", -201, "rome", "carthage") }, View()));
        }

        [Test]
        public void Situation_marks_war_and_trade_from_markers()
        {
            var cells = TestMaps.Boxes();
            var culture = RegionViewTests.Culture(cells);
            var view = View();

            var calm = CountryNews.Situation(view, "rome", cells, culture, false, 0);
            Assert.IsFalse(calm.AtWar);
            Assert.IsFalse(calm.HasTrade);
            CollectionAssert.AreEqual(new[] { "r000", "r002" }, calm.Cells.Select(c => c.RegionId).ToArray());
            Assert.AreEqual(CivStage.Medieval, calm.Stage);
            Assert.IsTrue(calm.Cells.All(c => c.Coastal), "every Boxes cell touches the sea");

            // An army of carthage marching into rome's land is war for rome; a caravan of rome is trade for rome.
            view.Markers = new[]
            {
                new Marker { Kind = MarkerKind.Army, FromRegionId = "r001", ToRegionId = "r000", CivId = "carthage" },
                new Marker { Kind = MarkerKind.Caravan, FromRegionId = "r000", ToRegionId = "r001", CivId = "rome" },
            };
            var busy = CountryNews.Situation(view, "rome", cells, culture, false, 0);
            Assert.IsTrue(busy.AtWar);
            Assert.IsTrue(busy.HasTrade);

            // A country no marker touches has neither.
            view.World = new WorldFrame
            {
                Year = -200,
                Regions = new[]
                {
                    new RegionSummary { Id = "r000", OwnerCivId = "rome" },
                    new RegionSummary { Id = "r001", OwnerCivId = "carthage" },
                    new RegionSummary { Id = "r002", OwnerCivId = "third" },
                },
            };
            view.Markers = new[] { new Marker { Kind = MarkerKind.Army, FromRegionId = "r001", ToRegionId = "r000", CivId = "carthage" } };
            Assert.IsFalse(CountryNews.Situation(view, "third", cells, culture, false, 0).AtWar);
        }

        [Test]
        public void Situation_uses_the_stage_clock_inside_a_country_and_knows_the_south()
        {
            var cells = TestMaps.Boxes();
            var view = View();
            view.World = new WorldFrame { Year = 5, Regions = new[] { new RegionSummary { Id = "r000", OwnerCivId = "a" } } };
            var s = CountryNews.Situation(view, "a", cells, RegionViewTests.Culture(cells), true, 5.5);
            Assert.AreEqual(5.5, s.Year);
            Assert.AreEqual((long)(5.5 * StageClock.MinutesPerYear), s.ClockMinutes);
            Assert.IsFalse(s.Cells[0].Southern);
        }
    }
}
