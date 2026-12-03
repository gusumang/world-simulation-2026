using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.Render;
using Earth.Contracts.World;
using Earth.Core.Wars;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Earth.Unity.Tests
{
    public class CountryWindowTests
    {
        [Test]
        public void Open_WithAnEmblem_ShowsItSmallOnTheCountryColourInTheHeader()
        {
            var names = CivNames.Parse("{\"names\":{\"a\":\"가나라\"}}");
            var world = new WorldFrame
            {
                Civs = new[] { new CivFrame { Id = "a", DisplayName = "a", Stage = CivStage.Medieval } },
                Regions = new[] { new RegionSummary { Id = "r000", OwnerCivId = "a", Population = 10 } },
            };
            var info = CivInfo.For(world, "a", names, WorldAdjacency.FromPairs(new (string, string)[0]));
            var root = new VisualElement();
            var window = new CountryWindow();
            window.Build(root);
            var emblem = UiEmblems.For("a", 1);
            var colour = new Color32(1, 2, 3, 255);

            window.Open(null, info, emblem, colour, new (string, string, Color32, Texture2D)[0]);

            var image = root.Q("header-emblem");
            Assert.AreSame(emblem, image.style.backgroundImage.value.texture);
            Assert.AreEqual(DisplayStyle.Flex, image.style.display.value);
            Assert.AreEqual((Color)colour, image.parent.style.backgroundColor.value);
            Assert.IsNull(image.parent.style.backgroundImage.value.texture);
        }

        [Test]
        public void Open_ShowsSixTabsAndTheTitle()
        {
            var names = CivNames.Parse("{\"names\":{\"a\":\"가나라\"}}");
            var world = new WorldFrame
            {
                Civs = new[] { new CivFrame { Id = "a", DisplayName = "a", Stage = CivStage.Medieval } },
                Regions = new[] { new RegionSummary { Id = "r000", OwnerCivId = "a", Population = 10 } },
            };
            var info = CivInfo.For(world, "a", names, WorldAdjacency.FromPairs(new (string, string)[0]));
            var root = new VisualElement();
            var window = new CountryWindow();
            window.Build(root);

            Assert.IsFalse(window.IsOpen);
            window.Open(null, info, null, new Color32(1, 2, 3, 255), new (string, string, Color32, Texture2D)[0]);

            Assert.IsTrue(window.IsOpen);
            Assert.AreEqual("가나라 상세정보", window.Title);
            Assert.AreEqual(6, window.Tabs.Count);
            Assert.AreEqual("개요", window.Tabs[0].text);
            Assert.AreEqual("나라 정보", window.Tabs[1].text);
            Assert.AreEqual("민심", window.Tabs[4].text);
            Assert.AreEqual("비교", window.Tabs[5].text);
            window.Close();
            Assert.IsFalse(window.IsOpen);
        }

        [Test]
        public void Selected_tab_is_marked_and_others_are_faded()
        {
            var names = CivNames.Parse("{\"names\":{\"a\":\"가나라\"}}");
            var world = new WorldFrame
            {
                Civs = new[] { new CivFrame { Id = "a", DisplayName = "a", Stage = CivStage.Medieval } },
                Regions = new[] { new RegionSummary { Id = "r000", OwnerCivId = "a", Population = 10 } },
            };
            var info = CivInfo.For(world, "a", names, WorldAdjacency.FromPairs(new (string, string)[0]));
            var window = new CountryWindow();
            window.Build(new VisualElement());
            window.Open(null, info, null, new Color32(1, 2, 3, 255), new (string, string, Color32, Texture2D)[0]);

            window.ShowTab(1);

            Assert.AreEqual(UiKit.TitleGold, window.Tabs[1].style.color.value);
            Assert.AreEqual(UiKit.Faded, window.Tabs[0].style.color.value);
        }

        [Test]
        public void History_PutsOnlyNewRowsOnTop()
        {
            var view = CountryNewsTests.View();
            view.Log.Add(CountryNewsTests.Ev("a", "war.declared", -218, "rome", "carthage"));
            view.Log.Add(CountryNewsTests.Ev("b", "war.ended", -201, "rome", "carthage"));
            var news = CountryNewsTests.NewNews();
            news.Select("rome", view);
            var info = CivInfo.For(view.World, "rome", CivNames.Parse("{\"names\":{\"rome\":\"로마\"}}"), WorldAdjacency.FromPairs(new (string, string)[0]));
            var window = new CountryWindow();
            window.Build(new VisualElement());
            window.Open(news, info, null, new Color32(1, 2, 3, 255), new (string, string, Color32, Texture2D)[0]);
            window.ShowTab(3);
            Assert.AreEqual(2, window.HistoryRows.childCount);
            var oldTop = window.HistoryRows[0];

            news.Absorb(new[] { CountryNewsTests.Ev("c", "war.declared", -150, "carthage", "rome") }, view);
            window.Refresh(info, new (string, string, Color32, Texture2D)[0]);

            Assert.AreEqual(3, window.HistoryRows.childCount);
            Assert.AreSame(oldTop, window.HistoryRows[1], "the old rows stay");
            StringAssert.Contains("기원전 150년", ((Label)window.HistoryRows[0]).text);

            window.Refresh(info, new (string, string, Color32, Texture2D)[0]);
            Assert.AreEqual(3, window.HistoryRows.childCount);
        }
    
        private static readonly TraitNames Forms = TraitNames.Parse(
            "{\"political\":[{\"id\":\"kingdom\",\"nameKo\":\"왕정\"}],\"military\":[]}", "{\"ideologies\":[]}", "{\"policies\":[]}");

        private static WorldFrame OneCiv()
        {
            return new WorldFrame
            {
                Civs = new[] { new CivFrame { Id = "a", DisplayName = "a", Stage = CivStage.Medieval } },
                Regions = new[] { new RegionSummary { Id = "r000", OwnerCivId = "a", Population = 10 } },
            };
        }

        [Test]
        public void Overview_has_traits_and_trends()
        {
            var names = CivNames.Parse("{\"names\":{\"a\":\"가나라\"}}");
            var state = new CivState { Id = "a" };
            state.PoliticalSystem.Form = "kingdom";
            state.PoliticalSystem.Legitimacy = 0.5;
            var window = new CountryWindow();
            window.Build(new VisualElement());
            window.Memory.Update("a", 1, WorldStats.Traits(state));
            state.PoliticalSystem.Legitimacy = 0.6;
            var info = CivInfo.For(OneCiv(), "a", names, WorldAdjacency.FromPairs(new (string, string)[0]), state, Forms);
            info.Score = 67;
            window.Memory.Update("a", 2, info.Traits);

            window.Open(null, info, null, new Color32(1, 2, 3, 255), new (string, string, Color32, Texture2D)[0]);

            Assert.AreEqual(19, window.Overview.Query<VisualElement>("trait-row").ToList().Count);
            var texts = window.Overview.Query<Label>().ToList().Select(l => l.text).ToList();
            CollectionAssert.Contains(texts, "0.60");
            CollectionAssert.Contains(texts, "67");
            Assert.AreEqual(1, texts.Count(t => t == "▲"));
            Assert.AreEqual(0, texts.Count(t => t == "▼"));
        }

        // Puts the mouse on target past the tooltip delay; the open tooltip's texts joined, null when none opened.
        private static string Hover(Tooltip tip, VisualElement root, VisualElement target)
        {
            var spot = new Rect(100, 100, 50, 20);
            tip.Alive = _ => true;
            tip.Bounds = e => e == target ? spot : e == root || e.ClassListContains(ScrollView.viewportUssClassName) ? new Rect(0, 0, 1000, 800) : default;
            tip.Tick(0f, spot.center);
            tip.Tick(1f, spot.center);
            return tip.OpenCount == 0 ? null : string.Join(" ", tip.Windows[0].Query<Label>().ToList().Select(l => l.text));
        }

        [Test]
        public void Overview_trait_row_tooltip_compares_with_the_world_average()
        {
            var root = new VisualElement();
            var tip = new Tooltip(root);
            var window = new CountryWindow();
            window.Build(root, tip);
            window.WorldAverages = new Dictionary<string, double> { ["정통성"] = 0.5 };

            window.Open(null, Civ("a", 0.4, 40), null, new Color32(1, 2, 3, 255), NoNeighbours);
            var row = window.Overview.Query<VisualElement>("trait-row").ToList().First(r => r.Q<Label>().text == "정통성");

            StringAssert.Contains("세계 평균보다 낮음", Hover(tip, root, row));
        }

        [Test]
        public void Info_land_row_tooltip_compares_with_the_world_average()
        {
            var root = new VisualElement();
            var tip = new Tooltip(root);
            var window = new CountryWindow();
            window.Build(root, tip);
            window.WorldAverages = new Dictionary<string, double> { ["식량"] = 0.5 };
            var info = Civ("a", 0.4, 40);
            window.Open(null, info, null, new Color32(1, 2, 3, 255), NoNeighbours);
            var cells = new List<(double, IReadOnlyDictionary<CoreVariable, double>)> { (10, new Dictionary<CoreVariable, double> { [CoreVariable.Food] = 0.7 }) };
            var detail = CivDetailInfo.Build("a", null, cells, new Marker[0], new CausalEvent[0], id => null, id => id, Forms);

            window.ShowTab(1);
            window.Refresh(info, NoNeighbours, detail);
            var row = root.Query<Label>().ToList().First(l => l.text == "식량").parent;

            StringAssert.Contains("세계 평균보다 높음", Hover(tip, root, row));
        }

        [Test]
        public void History_row_shows_its_cause_on_hover_and_takes_no_click()
        {
            var view = CountryNewsTests.View();
            view.Log.Add(CountryNewsTests.Ev("a", "war.declared", -218, "rome", "carthage"));
            var news = CountryNewsTests.NewNews();
            news.Select("rome", view);
            var info = CivInfo.For(view.World, "rome", CivNames.Parse("{\"names\":{\"rome\":\"로마\"}}"), WorldAdjacency.FromPairs(new (string, string)[0]));
            var root = new VisualElement();
            var tip = new Tooltip(root);
            var window = new CountryWindow();
            window.Build(root, tip);
            window.HistoryTip = line => new TooltipContent { Title = "원인", Text = line.Text };
            window.Open(news, info, null, new Color32(1, 2, 3, 255), NoNeighbours);

            window.ShowTab(3);

            StringAssert.Contains("원인", Hover(tip, root, window.HistoryRows[0]));
            Assert.IsNull(typeof(CountryWindow).GetEvent("HistoryClicked"));
            Assert.IsNull(typeof(CountryWindow).GetEvent("FeedClicked"));
        }

        [Test]
        public void Overview_without_traits_shows_note()
        {
            var names = CivNames.Parse("{\"names\":{\"a\":\"가나라\"}}");
            var info = CivInfo.For(OneCiv(), "a", names, WorldAdjacency.FromPairs(new (string, string)[0]));
            var window = new CountryWindow();
            window.Build(new VisualElement());

            window.Open(null, info, null, new Color32(1, 2, 3, 255), new (string, string, Color32, Texture2D)[0]);

            Assert.AreEqual(0, window.Overview.Query<VisualElement>("trait-row").ToList().Count);
            CollectionAssert.Contains(window.Overview.Query<Label>().ToList().Select(l => l.text).ToList(), "아직 성향이 정해지지 않았습니다");
        }

        [Test]
        public void People_tab_without_ruler_shows_note()
        {
            var window = new CountryWindow();
            window.Build(new VisualElement());

            window.ShowRuler(null);

            CollectionAssert.Contains(window.People.Query<Label>().ToList().Select(l => l.text).ToList(), "통치자와 인물은 역사 인물 계획이 끝나면 나옵니다");
        }

        private static readonly (string, string, Color32, Texture2D)[] NoNeighbours = new (string, string, Color32, Texture2D)[0];

        private static WorldFrame TwoCivs()
        {
            return new WorldFrame
            {
                Civs = new[]
                {
                    new CivFrame { Id = "a", DisplayName = "a", Stage = CivStage.Medieval },
                    new CivFrame { Id = "b", DisplayName = "b", Stage = CivStage.Modern },
                },
                Regions = new[]
                {
                    new RegionSummary { Id = "r000", OwnerCivId = "a", Population = 10 },
                    new RegionSummary { Id = "r001", OwnerCivId = "b", Population = 30 },
                    new RegionSummary { Id = "r002", OwnerCivId = "b", Population = 30 },
                },
            };
        }

        private static CivInfo Civ(string id, double legitimacy, int? score)
        {
            var names = CivNames.Parse("{\"names\":{\"a\":\"가나라\",\"b\":\"다라마\"}}");
            var state = new CivState { Id = id };
            state.PoliticalSystem.Form = "kingdom";
            state.PoliticalSystem.Legitimacy = legitimacy;
            var info = CivInfo.For(TwoCivs(), id, names, WorldAdjacency.FromPairs(new (string, string)[0]), state, Forms);
            info.Score = score;
            return info;
        }

        private static CountryWindow OpenOn(CivInfo info)
        {
            var window = new CountryWindow();
            window.Build(new VisualElement());
            window.Open(null, info, null, new Color32(1, 2, 3, 255), NoNeighbours);
            return window;
        }

        private static (string Id, string Name, int Stage, int Score, Color32 Colour, Texture2D Flag) Entry(string id, string name, int score)
        {
            return (id, name, 2, score, new Color32(9, 9, 9, 255), null);
        }

        [Test]
        public void Choosing_compare_tab_asks_for_redraw()
        {
            var window = OpenOn(Civ("a", 0.5, 40));
            var asked = 0;
            window.CompareSelected += () => asked++;

            window.ShowTab(5);

            Assert.AreEqual(1, asked);
        }

        [Test]
        public void Compare_tab_exists_and_starts_empty()
        {
            var window = OpenOn(Civ("a", 0.5, 40));

            window.ShowTab(5);

            Assert.AreEqual(5, window.ActiveTab);
            var texts = window.Compare.Query<Label>().ToList().Select(l => l.text).ToList();
            CollectionAssert.Contains(texts, "오른쪽 나라를 목록에서 고르세요");
            Assert.AreEqual(0, window.Compare.Query<VisualElement>("compare-row").ToList().Count);
        }

        [Test]
        public void Compare_list_filters_by_name()
        {
            var window = OpenOn(Civ("a", 0.5, 40));
            window.ShowCompareList(new[] { Entry("b", "Rome", 50), Entry("c", "Carthage", 40), Entry("d", "Roma Nova", 30) });
            Assert.AreEqual(3, window.Compare.Query<VisualElement>("compare-item").ToList().Count);

            window.FilterCompareList("ROM");

            var names = window.Compare.Query<VisualElement>("compare-item").ToList().Select(i => i.Q<Label>("compare-item-name").text).ToList();
            CollectionAssert.AreEqual(new[] { "Rome", "Roma Nova" }, names);
        }

        [Test]
        public void Compare_list_excludes_left_civ()
        {
            var window = OpenOn(Civ("a", 0.5, 40));

            window.ShowCompareList(new[] { Entry("a", "가나라", 40), Entry("b", "다라마", 30) });

            var names = window.Compare.Query<VisualElement>("compare-item").ToList().Select(i => i.Q<Label>("compare-item-name").text).ToList();
            CollectionAssert.AreEqual(new[] { "다라마" }, names);
        }

        [Test]
        public void Compare_rows_and_bigger_value_gold()
        {
            var window = OpenOn(Civ("a", 0.5, 40));
            window.ShowTab(5);

            window.ShowCompare(Civ("b", 0.8, 55), false);

            var rows = window.Compare.Query<VisualElement>("compare-row").ToList();
            Assert.AreEqual(9, rows.Count);
            var population = rows[0];
            Assert.AreEqual("10", population.Q<Label>("compare-left").text);
            Assert.AreEqual("60", population.Q<Label>("compare-right").text);
            Assert.AreEqual(UiKit.Faded, population.Q<Label>("compare-left").style.color.value);
            Assert.AreEqual(UiKit.TitleGold, population.Q<Label>("compare-right").style.color.value);
            var legitimacy = rows[4];
            Assert.AreEqual("0.50", legitimacy.Q<Label>("compare-left").text);
            Assert.AreEqual("0.80", legitimacy.Q<Label>("compare-right").text);
            Assert.AreEqual(UiKit.TitleGold, legitimacy.Q<Label>("compare-right").style.color.value);
            var score = rows[8];
            Assert.AreEqual("40", score.Q<Label>("compare-left").text);
            Assert.AreEqual("55", score.Q<Label>("compare-right").text);
        }

        [Test]
        public void Compare_right_civ_gone_shows_fallen()
        {
            var window = OpenOn(Civ("a", 0.5, 40));
            window.ShowTab(5);

            window.ShowCompare(null, true);

            var texts = window.Compare.Query<Label>().ToList().Select(l => l.text).ToList();
            CollectionAssert.Contains(texts, "멸망함");
            var rows = window.Compare.Query<VisualElement>("compare-row").ToList();
            Assert.AreEqual(9, rows.Count);
            Assert.AreEqual("-", rows[0].Q<Label>("compare-right").text);
            Assert.AreEqual("0.50", rows[4].Q<Label>("compare-left").text);
        }
    }
}
