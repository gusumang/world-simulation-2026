using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Earth.Unity.Tests
{
    public class WorldWindowTests
    {
        private static WorldSummary Summary(int topCount)
        {
            var log = new PopulationLog();
            log.Add(-1000, 5e6, 0);
            log.Add(-900, 8e6, 0);
            log.Add(-800, 2e7, 1);
            var top = new List<(string Id, string Name, int Score, Color32 Colour, Texture2D Flag)>();
            for (var i = 0; i < topCount; i++)
            {
                top.Add(("c" + i, "나라" + i, 90 - i * 5, new Color32(10, 20, 30, 255), null));
            }

            return new WorldSummary
            {
                Population = 2e7,
                PopulationChange = 0.5,
                Civs = 12,
                TopStage = 1,
                OwnedShare = 0.71,
                Log = log,
                CivsPerStage = new[] { 5, 4, 3, 0, 0, 0 },
                Top = top,
            };
        }

        private static void Click(VisualElement e)
        {
            using (var click = ClickEvent.GetPooled())
            {
                click.target = e;
                e.SendEvent(click);
            }
        }

        [Test]
        public void Shows_cards_and_top_rows()
        {
            var window = new WorldWindow();
            window.Build(new VisualElement());
            window.Open();

            window.Show(Summary(10));

            Assert.IsTrue(window.IsOpen);
            Assert.AreEqual(4, window.CardValues.Count);
            Assert.AreEqual("2,000만", window.CardValues[0].text);
            Assert.AreEqual("12", window.CardValues[1].text);
            Assert.AreEqual("중세", window.CardValues[2].text);
            Assert.AreEqual("71%", window.CardValues[3].text);
            Assert.AreEqual(10, window.TopRows.Count);
            window.Show(Summary(3));
            Assert.AreEqual(3, window.TopRows.Count);
        }

        [Test]
        public void Same_top_keeps_rows()
        {
            var window = new WorldWindow();
            window.Build(new VisualElement());
            window.Open();
            window.Show(Summary(4));
            var first = window.TopRows[0];

            window.Show(Summary(4));
            Assert.AreSame(first, window.TopRows[0]);

            window.Show(Summary(5));
            Assert.AreNotSame(first, window.TopRows[0]);
        }

        [Test]
        public void Score_change_keeps_rows_and_shows_new_score()
        {
            var window = new WorldWindow();
            window.Build(new VisualElement());
            window.Open();
            window.Show(Summary(4));
            var first = window.TopRows[0];
            var changed = Summary(4);
            var top = changed.Top.ToList();
            top[0] = (top[0].Id, top[0].Name, 95, top[0].Colour, top[0].Flag);
            changed.Top = top;

            window.Show(changed);

            Assert.AreSame(first, window.TopRows[0]);
            Assert.AreEqual("95", window.TopRows[0].Q<Label>("top-score").text);
        }

        [Test]
        public void Top_row_click_raises_id_and_closes()
        {
            var window = new WorldWindow();
            window.Build(new VisualElement());
            window.Open();
            window.Show(Summary(4));
            string clicked = null;
            window.CivClicked += id => clicked = id;

            Click(window.TopRows[2]);

            Assert.AreEqual("c2", clicked);
            Assert.IsFalse(window.IsOpen);
        }

        [Test]
        public void Donut_legend_has_six_stages()
        {
            var window = new WorldWindow();
            window.Build(new VisualElement());
            window.Open();

            window.Show(Summary(2));

            Assert.AreEqual(6, window.LegendRows.Count);
            Assert.AreEqual("선사", window.LegendRows[0].Name);
            Assert.AreEqual("5", window.LegendRows[0].Count);
            Assert.AreEqual("42%", window.LegendRows[0].Share);
            Assert.AreEqual("미래", window.LegendRows[5].Name);
            Assert.AreEqual("0%", window.LegendRows[5].Share);
        }

        [Test]
        public void Empty_world_has_no_rows_and_no_exception()
        {
            var window = new WorldWindow();
            window.Build(new VisualElement());
            window.Open();

            Assert.DoesNotThrow(() => window.Show(new WorldSummary
            {
                Log = new PopulationLog(),
                CivsPerStage = new[] { 0, 0, 0, 0, 0, 0 },
                Top = new List<(string, string, int, Color32, Texture2D)>(),
            }));

            Assert.AreEqual(0, window.TopRows.Count);
            Assert.AreEqual(6, window.LegendRows.Count);
            Assert.AreEqual("0%", window.LegendRows[0].Share);
        }

        [Test]
        public void Title_and_cards_keep_their_height_and_middle_and_top_share_the_rest()
        {
            var root = new VisualElement();
            new WorldWindow().Build(root);
            var sections = root[0].Children().Skip(1).ToList();

            Assert.AreEqual(4, sections.Count);
            Assert.AreEqual(0f, sections[0].style.flexShrink.value, "title row");
            Assert.AreEqual(0f, sections[1].style.flexShrink.value, "cards");
            Assert.Greater(sections[2].style.flexGrow.value, 0f);
            Assert.Greater(sections[2].style.minHeight.value.value, 0f);
            Assert.Greater(sections[3].style.flexGrow.value, 0f);
            Assert.IsNotNull(sections[3].Q<ScrollView>());
        }
    }
}
