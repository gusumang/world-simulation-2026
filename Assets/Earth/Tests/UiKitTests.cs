using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Earth.Unity.Tests
{
    public sealed class UiKitTests
    {
        [Test]
        public void Frame_without_image_draws_gold_lines_and_ignores_clicks()
        {
            var host = new VisualElement();
            var f = UiKit.Frame(host, "no_such_image");
            Assert.AreEqual(PickingMode.Ignore, f.pickingMode);
            Assert.IsNull(f.style.backgroundImage.value.texture);
            Assert.AreEqual(UiKit.EdgeDark, f.style.borderTopColor.value);
            Assert.AreEqual(Position.Absolute, f.style.position.value);
        }

        [Test]
        public void Every_slice_fits_inside_its_image()
        {
            foreach (var s in UiKit.Slices)
            {
                var t = UiKit.Image(s.Name);
                Assert.IsNotNull(t, s.Name);
                Assert.Less(s.Left + s.Right, t.width);
                Assert.Less(s.Top + s.Bottom, t.height);
            }
        }

        [Test]
        public void Frame_corners_fit_the_smallest_framed_window()
        {
            foreach (var s in UiKit.Slices)
            {
                if (s.Name != "frame")
                    continue;
                Assert.Less((s.Top + s.Bottom) * 0.5f, 76f); // era bar height, the lowest framed window
                Assert.Less((s.Left + s.Right) * 0.5f, 280f); // tooltip width
            }
        }

        [Test]
        public void Square_crest_frame_is_stretched_over_the_crest_with_its_points_reaching_past()
        {
            var crest = UiKit.Crest(40, false, null, Color.red, "가");
            var ring = crest.Q<VisualElement>("crest-ring");
            Assert.IsNotNull(ring);
            var over = 40 * UiKit.CrestOverhang;
            Assert.AreEqual(-over, ring.style.left.value.value, 1e-4);
            Assert.AreEqual(40 + 2 * over, ring.style.width.value.value, 1e-4);
            Assert.AreEqual(PickingMode.Ignore, ring.pickingMode);
        }

        [Test]
        public void Diamond_is_fixed_size_at_half_the_picture_and_divider_centres_it()
        {
            var d = UiKit.FixedImage("diamond");
            Assert.IsNotNull(d);
            var t = UiKit.Image("diamond");
            Assert.AreEqual(t.width / 2f, d.style.width.value.value, 1e-4);
            Assert.AreEqual(t.height / 2f, d.style.height.value.value, 1e-4);
            var row = UiKit.Divider(new VisualElement());
            Assert.AreEqual(2, row.childCount);
            Assert.AreEqual(Justify.Center, row.style.justifyContent.value);
            Assert.AreEqual(PickingMode.Ignore, row[1].pickingMode);
        }

        [Test]
        public void Frame_with_image_uses_nine_slice_at_half_scale()
        {
            var f = UiKit.Frame(new VisualElement());
            Assert.IsNotNull(f.style.backgroundImage.value.texture);
            Assert.AreEqual(0.5f, f.style.unitySliceScale.value, 1e-4);
        }

        [Test]
        public void Panel_keeps_translucent_background_and_adds_a_frame()
        {
            var w = new VisualElement();
            UiKit.Panel(w);
            Assert.Less(w.style.backgroundColor.value.a, 1f);
            Assert.Greater(w.style.backgroundColor.value.a, 0.8f);
            Assert.AreEqual(1, w.childCount);
        }

        [Test]
        public void Colours_have_no_teal_or_navy()
        {
            foreach (var c in new[] { UiKit.PanelColour, UiKit.Inner, UiKit.EdgeDark, UiKit.EdgeLight, UiKit.TitleGold })
                Assert.GreaterOrEqual(c.r, c.b);
        }

        [Test]
        public void IconBar_has_icon_bar_and_value()
        {
            var parent = new VisualElement();
            var value = UiKit.IconBar(parent, "population", "인구", out var fill);
            var row = parent[0];
            Assert.AreEqual("icon-bar", row.name);
            Assert.AreEqual(3, row.childCount);
            Assert.AreSame(value, row[2]);
            Assert.IsNotNull(fill);
        }

        [Test]
        public void IconBar_caption_fills_the_bar_and_is_centred()
        {
            var parent = new VisualElement();
            UiKit.IconBar(parent, "population", "인구", out _);
            var caption = parent[0][1].Q<Label>();

            Assert.AreEqual("인구", caption.text);
            Assert.AreEqual(Position.Absolute, caption.style.position.value);
            Assert.AreEqual(0f, caption.style.top.value.value);
            Assert.AreEqual(0f, caption.style.bottom.value.value);
            Assert.AreEqual(TextAnchor.MiddleLeft, caption.style.unityTextAlign.value);
        }

        [Test]
        public void StyleScroll_gives_dark_track_gold_thumb_and_no_arrows()
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            UiKit.StyleScroll(scroll);
            var bar = scroll.verticalScroller;

            Assert.AreEqual(DisplayStyle.None, bar.lowButton.style.display.value);
            Assert.AreEqual(DisplayStyle.None, bar.highButton.style.display.value);
            Assert.AreEqual(UiKit.BarBack, bar.slider.Q(className: BaseSlider<float>.trackerUssClassName).style.backgroundColor.value);
            var thumb = bar.slider.Q(className: BaseSlider<float>.draggerUssClassName);
            Assert.AreEqual(UiKit.BarFill, thumb.style.backgroundColor.value);
            Assert.AreEqual(UiKit.EdgeLight, thumb.style.borderTopColor.value);
        }

        [Test]
        public void Crest_without_flag_shows_letter()
        {
            var crest = UiKit.Crest(40, false, null, Color.red, "가");
            var letter = crest.Q<Label>();
            Assert.IsNotNull(letter);
            Assert.AreEqual("가", letter.text);
            Assert.AreEqual(Color.red, crest.style.backgroundColor.value);
        }

        [Test]
        public void Crest_flag_keeps_its_aspect_ratio()
        {
            var flag = new Texture2D(6, 4);
            var crest = UiKit.Crest(40, false, flag, Color.red, "가");
            Assert.AreEqual(BackgroundSizeType.Contain, crest.style.backgroundSize.value.sizeType);
            Assert.AreEqual(Color.red, crest.style.backgroundColor.value);
            Object.DestroyImmediate(flag);
        }

        [Test]
        public void Text_field_focus_counts_as_typing()
        {
            var field = new TextField();
            Assert.IsTrue(UiKit.IsTyping(field));
            Assert.IsTrue(UiKit.IsTyping(field.Q<VisualElement>(className: TextField.inputUssClassName)));
            Assert.IsFalse(UiKit.IsTyping(new Button()));
            Assert.IsFalse(UiKit.IsTyping(null));
        }

        [Test]
        public void Round_crest_is_round()
        {
            var crest = UiKit.Crest(40, true, null, Color.red, "가");
            Assert.AreEqual(new Length(50, LengthUnit.Percent), crest.style.borderTopLeftRadius.value);
        }

        [Test]
        public void SetTrend_up_down_none()
        {
            var trend = UiKit.Trend(new VisualElement());
            UiKit.SetTrend(trend, 1);
            Assert.AreEqual("▲", trend.text);
            Assert.AreEqual(UiKit.Up, trend.style.color.value);
            UiKit.SetTrend(trend, -1);
            Assert.AreEqual("▼", trend.text);
            Assert.AreEqual(UiKit.Danger, trend.style.color.value);
            UiKit.SetTrend(trend, 0);
            Assert.AreEqual("", trend.text);
        }

        [Test]
        public void Round_crest_ring_is_sized_to_the_crest()
        {
            var crest = UiKit.Crest(40, true, null, Color.red, "가");
            var ring = crest.Q<VisualElement>("crest-ring");
            Assert.IsNotNull(ring);
            Assert.AreEqual(40f, ring.style.width.value.value, 1e-4);
            Assert.AreEqual(40f, ring.style.height.value.value, 1e-4);
        }

        [Test]
        public void Crest_letter_is_never_below_12()
        {
            Assert.AreEqual(12f, UiKit.Crest(20, false, null, Color.red, "가").Q<Label>().style.fontSize.value.value, 1e-4);
        }
    }
}
