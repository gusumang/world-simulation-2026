using Earth.Contracts.Render;
using Earth.Contracts.World;
using Earth.Core.Wars;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Earth.Unity.Tests
{
    public sealed class InfoPanelTests
    {
        private static readonly (string Id, string Name, Color32 Colour, Texture2D Flag)[] Two =
        {
            ("b", "나나라", new Color32(10, 20, 30, 255), null),
            ("c", "다나라", new Color32(40, 50, 60, 255), null),
        };

        private static CivInfo Info()
        {
            var world = new WorldFrame
            {
                Civs = new[]
                {
                    new CivFrame { Id = "a", DisplayName = "a", Stage = CivStage.Medieval },
                    new CivFrame { Id = "b", DisplayName = "b", Stage = CivStage.Prehistory },
                    new CivFrame { Id = "c", DisplayName = "c", Stage = CivStage.Prehistory },
                },
                Regions = new[]
                {
                    new RegionSummary { Id = "r000", OwnerCivId = "a", Population = 100 },
                    new RegionSummary { Id = "r001", OwnerCivId = "b", Population = 50 },
                    new RegionSummary { Id = "r002", OwnerCivId = "c", Population = 10 },
                },
            };
            var adjacency = WorldAdjacency.FromPairs(new[] { ("r000", "r001"), ("r000", "r002") });
            return CivInfo.For(world, "a", CivNames.Parse("{\"names\":{\"a\":\"가나라\"}}"), adjacency);
        }

        [Test]
        public void Panel_shows_five_icon_bars_and_neighbour_crests()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);

            p.Show(Info(), new Color32(200, 0, 0, 255), null, "r000", Two);

            Assert.AreEqual(5, p.PanelElement.Query<VisualElement>("icon-bar").ToList().Count);
            Assert.AreEqual(2, p.PanelElement.Query<VisualElement>("neighbour").ToList().Count);
            Assert.AreEqual(DisplayStyle.Flex, p.CrestCardElement.style.display.value);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Panel_sits_below_the_debug_line()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);

            Assert.AreEqual(64f, p.PanelElement.style.top.value.value, 1e-4);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Neighbour_click_raises_id()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);
            string clicked = null;
            p.NeighbourClicked += id => clicked = id;
            p.Show(Info(), new Color32(200, 0, 0, 255), null, "r000", Two);

            var crest = p.PanelElement.Query<VisualElement>("neighbour").AtIndex(1);
            using (var e = ClickEvent.GetPooled())
            {
                e.target = crest;
                crest.SendEvent(e);
            }

            Assert.AreEqual("c", clicked);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Era_bar_shows_on_the_globe_from_the_start()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);

            Assert.AreEqual(DisplayStyle.Flex, p.EraBarElement.style.display.value);
            Assert.AreEqual(6, p.EraBarElement.Query<VisualElement>("era-tick").ToList().Count);
            p.SetMode(DiveState.Diving);
            Assert.AreEqual(DisplayStyle.None, p.EraBarElement.style.display.value);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Card_hidden_on_free_land()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);
            p.Show(Info(), new Color32(200, 0, 0, 255), null, "r000", Two);

            p.Show(null, default, null, "r005", new (string, string, Color32, Texture2D)[0]);

            Assert.AreEqual(DisplayStyle.None, p.CrestCardElement.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, p.PanelElement.style.display.value);
            Object.DestroyImmediate(go);
        }

        private static (string Id, string Name, int Stage, Color32 Colour, Texture2D Flag) Mark(string id, string name, int stage)
        {
            return (id, name, stage, new Color32(10, 20, 30, 255), null);
        }

        [Test]
        public void Era_bar_marks_leader_and_laggard()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);

            p.SetEraBar(3, Mark("a", "가나라", 3), Mark("b", "나나라", 0));

            Assert.AreEqual(6, p.EraBarElement.Query<VisualElement>("era-tick").ToList().Count);
            var marks = p.EraBarElement.Query<VisualElement>("era-mark").ToList();
            Assert.AreEqual(2, marks.Count);
            StringAssert.Contains("가장 앞선: 가나라", string.Join("|", p.EraBarElement.Query<Label>().ToList().ConvertAll(l => l.text)));
            StringAssert.Contains("가장 뒤처진: 나나라", string.Join("|", p.EraBarElement.Query<Label>().ToList().ConvertAll(l => l.text)));
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Era_bar_same_civ_shows_once()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);

            p.SetEraBar(2, Mark("a", "가나라", 2), Mark("a", "가나라", 2));

            Assert.AreEqual(1, p.EraBarElement.Query<VisualElement>("era-mark").ToList().Count);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Era_bar_no_civs_shows_track_only()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);

            p.SetEraBar(-1, null, null);

            Assert.AreEqual(6, p.EraBarElement.Query<VisualElement>("era-tick").ToList().Count);
            Assert.AreEqual(0, p.EraBarElement.Query<VisualElement>("era-mark").ToList().Count);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Era_bar_click_raises_id()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);
            string clicked = null;
            p.EraCivClicked += id => clicked = id;
            p.SetEraBar(3, Mark("a", "가나라", 3), Mark("b", "나나라", 0));

            var mark = p.EraBarElement.Query<VisualElement>("era-mark").AtIndex(1);
            using (var e = ClickEvent.GetPooled())
            {
                e.target = mark;
                mark.SendEvent(e);
            }

            Assert.AreEqual("b", clicked);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Era_bar_same_content_keeps_marks()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);
            p.SetEraBar(3, Mark("a", "가나라", 3), Mark("b", "나나라", 0));
            var first = p.EraBarElement.Query<VisualElement>("era-mark").AtIndex(0);

            p.SetEraBar(3, Mark("a", "가나라", 3), Mark("b", "나나라", 0));
            Assert.AreSame(first, p.EraBarElement.Query<VisualElement>("era-mark").AtIndex(0));

            p.SetEraBar(3, Mark("a", "가나라", 3), Mark("b", "나나라", 1));
            Assert.AreNotSame(first, p.EraBarElement.Query<VisualElement>("era-mark").AtIndex(0));
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Era_bar_same_stage_marks_sit_side_by_side_in_a_row_inside_the_bar()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);

            p.SetEraBar(0, Mark("a", "가나라", 0), Mark("b", "나나라", 0));

            var bar = p.EraBarElement;
            var groups = bar.Query<VisualElement>("era-group").ToList();
            Assert.AreEqual(1, groups.Count);
            Assert.AreEqual(2, groups[0].Query<VisualElement>("era-mark").ToList().Count);
            Assert.AreEqual(FlexDirection.Row, groups[0].style.flexDirection.value);
            var row = groups[0].parent;
            Assert.AreSame(bar, row.parent);
            Assert.LessOrEqual(row.style.top.value.value + row.style.height.value.value, bar.style.height.value.value - 8);
            foreach (var label in bar.Query<Label>().ToList())
                Assert.GreaterOrEqual(label.style.fontSize.value.value, 12f, label.text);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Era_bar_different_stages_get_their_own_group()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);

            p.SetEraBar(3, Mark("a", "가나라", 3), Mark("b", "나나라", 0));

            Assert.AreEqual(2, p.EraBarElement.Query<VisualElement>("era-group").ToList().Count);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Era_mark_group_is_centred_under_its_tick_and_kept_inside_the_row()
        {
            Assert.AreEqual(2.5f / 6 * 1200 - 50, InfoPanel.EraMarkLeft(2, 100, 1200), 1e-3);
            Assert.AreEqual(0f, InfoPanel.EraMarkLeft(0, 270, 1200), 1e-3);
            Assert.AreEqual(1200f - 270, InfoPanel.EraMarkLeft(5, 270, 1200), 1e-3);
        }
    }
}
