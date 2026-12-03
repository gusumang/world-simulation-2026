using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Earth.Unity.Tests
{
    public sealed class TooltipTests
    {
        private static readonly Rect Screen = new Rect(0, 0, 1000, 800);

        private readonly HashSet<VisualElement> _gone = new HashSet<VisualElement>();
        private readonly Dictionary<VisualElement, Rect> _rects = new Dictionary<VisualElement, Rect>();

        private Tooltip Make(out VisualElement root)
        {
            root = new VisualElement();
            _rects.Clear();
            _gone.Clear();
            _rects[root] = Screen;
            return new Tooltip(root) { Alive = e => !_gone.Contains(e), Bounds = e => _rects.TryGetValue(e, out var r) ? r : default };
        }

        private VisualElement Target(Tooltip tip, VisualElement root, Rect rect, TooltipContent content)
        {
            var target = new VisualElement();
            root.Add(target);
            _rects[target] = rect;
            tip.Attach(target, () => content);
            return target;
        }

        private static readonly Vector2 Over = new Vector2(110, 110);
        private static readonly TooltipContent Plain = new TooltipContent { Title = "제목", Text = "본문" };

        [Test]
        public void Split_finds_underlined_terms()
        {
            var parts = TermBook.Split("A [legitimacy|정통성] B");
            Assert.AreEqual(3, parts.Count);
            Assert.AreEqual(("A ", (string)null), parts[0]);
            Assert.AreEqual(("정통성", "legitimacy"), parts[1]);
            Assert.AreEqual((" B", (string)null), parts[2]);
        }

        [Test]
        public void Unknown_key_is_plain_text()
        {
            Assert.IsNull(TermBook.Term("없음"));
            var tip = Make(out var root);
            Target(tip, root, new Rect(100, 100, 40, 20), new TooltipContent { Title = "t", Text = "가 [없음|모르는 말] 나 [legitimacy|정통성] 다" });
            tip.Tick(0f, Over);
            tip.Tick(0.4f, Over);
            Assert.AreEqual(1, tip.OpenCount);
            var terms = tip.Windows[0].Query<Label>(className: "tip-term").ToList();
            Assert.AreEqual(1, terms.Count);
            Assert.AreEqual("정통성", terms[0].text);
        }

        [Test]
        public void Every_term_key_in_icons_has_text()
        {
            foreach (var key in UiIcons.Keys)
            {
                var term = TermBook.Term(key);
                Assert.IsNotNull(term, key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(term.Title), key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(term.Text), key);
            }
        }

        [Test]
        public void Window_is_nearly_opaque()
        {
            var tip = Make(out var root);
            Target(tip, root, new Rect(100, 100, 40, 20), Plain);
            tip.Tick(0f, Over);
            tip.Tick(0.4f, Over);

            var colour = tip.Windows[0].style.backgroundColor.value;
            Assert.AreEqual(UiKit.TipColour, colour);
            Assert.GreaterOrEqual(colour.a, 0.95f);
            Assert.AreEqual(UiKit.PanelColour.r, colour.r, 1e-3);
        }

        [Test]
        public void Opens_after_delay()
        {
            var tip = Make(out var root);
            Target(tip, root, new Rect(100, 100, 40, 20), Plain);
            tip.Tick(0f, Over);
            tip.Tick(0.3f, Over);
            Assert.AreEqual(0, tip.OpenCount);
            tip.Tick(0.36f, Over);
            Assert.AreEqual(1, tip.OpenCount);
        }

        [Test]
        public void Row_scrolled_out_of_its_scroll_view_opens_nothing()
        {
            var tip = Make(out var root);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            root.Add(scroll);
            var row = new VisualElement();
            scroll.Add(row);
            _rects[row] = new Rect(100, 100, 40, 20);
            tip.Attach(row, () => Plain);

            _rects[scroll.contentViewport] = new Rect(0, 0, 100, 50);
            tip.Tick(0f, Over);
            tip.Tick(1f, Over);
            Assert.AreEqual(0, tip.OpenCount);

            _rects[scroll.contentViewport] = Screen;
            tip.Tick(2f, Over);
            tip.Tick(3f, Over);
            Assert.AreEqual(1, tip.OpenCount);
        }

        // Opens window 0 on a target, then a term in each window in turn (the window rects are read back from the tooltip).
        private void OpenNested(Tooltip tip, int depth)
        {
            tip.Tick(0f, Over);
            tip.Tick(0.4f, Over);
            for (var i = 0; i < depth; i++)
            {
                var term = tip.Windows[i].Query<Label>(className: "tip-term").First();
                _rects[term] = new Rect(tip.WindowRect(i).x + 10, tip.WindowRect(i).y + 10, 40, 16);
                var at = _rects[term].center;
                tip.Tick(1f + i, at);
                tip.Tick(1.4f + i, at);
            }
        }

        private static readonly TooltipContent Linked = new TooltipContent { Title = "t", Text = "[legitimacy|정통성] [centralization|중앙집권]" };

        [Test]
        public void Nests_at_most_three()
        {
            var tip = Make(out var root);
            Target(tip, root, new Rect(100, 100, 40, 20), Linked);
            OpenNested(tip, 2);
            Assert.AreEqual(3, tip.OpenCount);
            // The third window holds terms too, but there is no fourth.
            var term = tip.Windows[2].Query<Label>(className: "tip-term").First();
            _rects[term] = new Rect(tip.WindowRect(2).x + 10, tip.WindowRect(2).y + 10, 40, 16);
            tip.Tick(5f, _rects[term].center);
            tip.Tick(6f, _rects[term].center);
            Assert.AreEqual(3, tip.OpenCount);
        }

        [Test]
        public void Closes_all_after_mouse_leaves()
        {
            var tip = Make(out var root);
            Target(tip, root, new Rect(100, 100, 40, 20), Plain);
            tip.Tick(0f, Over);
            tip.Tick(0.4f, Over);
            Assert.AreEqual(1, tip.OpenCount);
            var away = new Vector2(900, 700);
            tip.Tick(2f, away);
            Assert.AreEqual(1, tip.OpenCount);
            tip.Tick(2.2f, away);
            Assert.AreEqual(0, tip.OpenCount);
        }

        [Test]
        public void Mouse_on_second_closes_only_the_third()
        {
            var tip = Make(out var root);
            Target(tip, root, new Rect(100, 100, 40, 20), Linked);
            OpenNested(tip, 2);
            Assert.AreEqual(3, tip.OpenCount);
            var onSecond = tip.WindowRect(1).center;
            // Away from the term that owns the third window, still inside the second window.
            onSecond = new Vector2(tip.WindowRect(1).xMax - 5, tip.WindowRect(1).yMax - 5);
            tip.Tick(5f, onSecond);
            tip.Tick(5.25f, onSecond);
            Assert.AreEqual(2, tip.OpenCount);
        }

        [Test]
        public void Stays_inside_screen()
        {
            var tip = Make(out var root);
            Target(tip, root, new Rect(950, 770, 40, 20), Plain);
            var mouse = new Vector2(960, 780);
            tip.Tick(0f, mouse);
            tip.Tick(0.4f, mouse);
            Assert.AreEqual(1, tip.OpenCount);
            var r = tip.WindowRect(0);
            Assert.GreaterOrEqual(r.xMin, Screen.xMin);
            Assert.GreaterOrEqual(r.yMin, Screen.yMin);
            Assert.LessOrEqual(r.xMax, Screen.xMax);
            Assert.LessOrEqual(r.yMax, Screen.yMax);
        }

        [Test]
        public void Detached_and_removed_targets_do_not_open()
        {
            var tip = Make(out var root);
            var a = Target(tip, root, new Rect(100, 100, 40, 20), Plain);
            tip.Detach(a);
            tip.Tick(0f, Over);
            tip.Tick(0.4f, Over);
            Assert.AreEqual(0, tip.OpenCount);

            var b = Target(tip, root, new Rect(100, 100, 40, 20), Plain);
            _gone.Add(b);
            tip.Tick(1f, Over);
            tip.Tick(1.4f, Over);
            Assert.AreEqual(0, tip.OpenCount);
        }

        [Test]
        public void Every_text_wraps_inside_the_window()
        {
            var tip = Make(out var root);
            var long_ = "한쪽 나라의 땅이 모두 넘어가서 미타이족과 네네족의 전쟁이 끝났다 그리고 아주 긴 문장이 이어진다";
            Target(tip, root, new Rect(100, 100, 40, 20), new TooltipContent
            {
                Title = "원인 " + long_,
                Text = "본문",
                Lines = new[] { (1.0, "아주 긴 이름 " + long_) },
                Note = "크게 기여한 것: " + long_ + "\n▸ " + long_,
            });
            tip.Tick(0f, Over);
            tip.Tick(0.4f, Over);

            var labels = tip.Windows[0].Query<Label>().ToList();
            Assert.Greater(labels.Count, 3);
            foreach (var label in labels)
            {
                Assert.AreEqual(WhiteSpace.Normal, label.style.whiteSpace.value, label.text);
                Assert.AreEqual(Length.Percent(100), label.style.maxWidth.value, label.text);
            }

            var name = labels.Find(l => l.text.StartsWith("아주 긴 이름"));
            Assert.AreEqual(1f, name.style.flexShrink.value);
        }

        [Test]
        public void Null_content_shows_nothing()
        {
            var tip = Make(out var root);
            var t = new VisualElement();
            root.Add(t);
            _rects[t] = new Rect(100, 100, 40, 20);
            tip.Attach(t, () => null);
            tip.Tick(0f, Over);
            tip.Tick(0.4f, Over);
            Assert.AreEqual(0, tip.OpenCount);
        }
    }
}
