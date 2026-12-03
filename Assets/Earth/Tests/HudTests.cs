using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Earth.Unity.Tests
{
    public sealed class HudTests
    {
        [Test]
        public void Top_bar_and_banner_never_take_clicks_except_buttons_and_sit_under_the_fade()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);
            p.SetTopCrest(null, Color.red, "고");
            var buttons = 0;
            foreach (var e in p.TopBarElement.Query<VisualElement>().ToList())
            {
                if (e is Button)
                {
                    buttons++;
                    Assert.AreEqual(PickingMode.Position, e.pickingMode);
                }
                else if (e.GetFirstAncestorOfType<Button>() == null)
                {
                    Assert.AreEqual(PickingMode.Ignore, e.pickingMode, e.name);
                }
            }
            Assert.AreEqual(1, buttons);
            Assert.AreEqual(PickingMode.Ignore, p.BannerElement.pickingMode);
            Assert.Less(p.Root.IndexOf(p.TopBarElement), p.Root.IndexOf(p.FadeElement));
            Assert.Less(p.Root.IndexOf(p.BannerElement), p.Root.IndexOf(p.FadeElement));
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Top_bar_skips_same_text()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);
            p.SetTopBar("12.4억", "52", "근현대", "서기 1444년 · 근현대", "정지");
            var population = p.TopBarElement.Q<Label>("top-population");
            Assert.AreEqual("12.4억", population.text);
            population.text = "x";
            p.SetTopBar("12.4억", "52", "근현대", "서기 1444년 · 근현대", "정지");
            Assert.AreEqual("x", population.text);
            p.SetTopBar("12.5억", "52", "근현대", "서기 1445년 · 근현대", "정지");
            Assert.AreEqual("12.5억", population.text);
            Assert.AreEqual("서기 1445년 · 근현대", p.TopBarElement.Q<Label>("top-time").text);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Debug_line_toggles()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);
            p.SetDebug("틱 3 · 틱당 1.2 ms · 중세");
            var line = p.TopBarElement.Q<Label>("top-debug");
            Assert.AreEqual("틱 3 · 틱당 1.2 ms · 중세", line.text);
            Assert.AreEqual(DisplayStyle.Flex, line.style.display.value);
            p.ToggleDebug();
            Assert.AreEqual(DisplayStyle.None, line.style.display.value);
            p.ToggleDebug();
            Assert.AreEqual(DisplayStyle.Flex, line.style.display.value);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Banner_hides_after_three_seconds()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);
            p.ShowBanner("중세");
            p.Tick(0f);
            Assert.AreEqual(DisplayStyle.Flex, p.BannerElement.style.display.value);
            p.Tick(3.1f);
            Assert.AreEqual(DisplayStyle.None, p.BannerElement.style.display.value);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Banner_era_name_is_big_with_outline_and_shadow_and_the_line_readable()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);
            p.ShowBanner("중세", "고려가 중세에 들어섰습니다");
            var labels = p.BannerElement.Query<Label>().ToList();
            var name = labels[0];
            var line = labels[1];
            Assert.GreaterOrEqual(name.style.fontSize.value.value, 44f);
            Assert.Greater(name.style.unityTextOutlineWidth.value, 0f);
            Assert.Greater(name.style.textShadow.value.color.a, 0.5f);
            Assert.GreaterOrEqual(line.style.fontSize.value.value, 16f);
            Assert.AreEqual(UiKit.Parchment, line.style.color.value);
            Assert.Greater(line.style.textShadow.value.color.a, 0.5f);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Banner_plate_keeps_the_picture_height_so_the_ends_never_stretch()
        {
            var go = new GameObject();
            var p = new InfoPanel();
            p.Build(go);
            var image = UiKit.Image("banner");
            Assert.AreEqual(image.height / 2f, p.BannerElement[0].style.height.value.value, 1e-4);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void People_format()
        {
            Assert.AreEqual("12.4억", WorldStats.People(1.24e9));
            Assert.AreEqual("5,300만", WorldStats.People(5.3e7));
            Assert.AreEqual("812", WorldStats.People(812));
            Assert.AreEqual("1억", WorldStats.People(1e8));
            Assert.AreEqual("1억", WorldStats.People(99995000));
            Assert.AreEqual("9,999만", WorldStats.People(99994000));
            Assert.AreEqual("1만", WorldStats.People(9999.6));
        }
    }
}
