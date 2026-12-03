using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Earth.Unity
{
    /// <summary>What a tooltip shows: a title, a text (may hold [key|shown text] links to other terms), optional signed lines and a one-line note.</summary>
    public sealed class TooltipContent
    {
        public string Title = "";
        public string Text = "";
        public IReadOnlyList<(double Value, string Name)> Lines = Array.Empty<(double, string)>();
        public string Note;
    }

    /// <summary>The term book (Resources/UI/terms.json, read once): plain-language explanations of the numbers on the screens.</summary>
    public static class TermBook
    {
        private static readonly Regex Link = new Regex(@"\[([^|\]]+)\|([^\]]*)\]");
        private static Dictionary<string, TooltipContent> _terms;

        /// <summary>The explanation of <paramref name="key"/>; null when the book has none.</summary>
        public static TooltipContent Term(string key)
        {
            if (_terms == null)
            {
                _terms = new Dictionary<string, TooltipContent>();
                var file = Resources.Load<TextAsset>("UI/terms");
                if (file != null)
                    foreach (var pair in JObject.Parse(file.text))
                        _terms[pair.Key] = new TooltipContent { Title = (string)pair.Value["title"], Text = (string)pair.Value["text"] };
            }
            return key != null && _terms.TryGetValue(key, out var term) ? term : null;
        }

        /// <summary>Cuts "A [key|shown] B" into pieces; a piece that is not a link has Key null.</summary>
        public static IReadOnlyList<(string Text, string Key)> Split(string text)
        {
            var parts = new List<(string, string)>();
            var at = 0;
            foreach (Match m in Link.Matches(text))
            {
                if (m.Index > at)
                    parts.Add((text.Substring(at, m.Index - at), null));
                parts.Add((m.Groups[2].Value, m.Groups[1].Value));
                at = m.Index + m.Length;
            }
            if (at < text.Length)
                parts.Add((text.Substring(at), null));
            return parts;
        }
    }

    /// <summary>Hover tooltips with nesting: a word underlined in a tooltip opens its own term tooltip over it (down to <see cref="MaxDepth"/>).
    /// Time only moves in <see cref="Tick"/>; the hovered element is found by comparing the mouse with element bounds.</summary>
    public sealed class Tooltip
    {
        public const float Delay = 0.35f;
        public const float CloseDelay = 0.2f;
        public const int MaxDepth = 3;
        private const float Width = 280;
        private const float GuessHeight = 100;

        private sealed class Open
        {
            public VisualElement Window;
            public VisualElement Owner;
            public Vector2 At;
        }

        private readonly VisualElement _root;
        private readonly List<(VisualElement Target, Func<TooltipContent> Content)> _targets = new List<(VisualElement, Func<TooltipContent>)>();
        private readonly List<Open> _open = new List<Open>();
        private VisualElement _pendingOwner;
        private Func<TooltipContent> _pendingContent;
        private float _pendingSince;
        private float _closeSince = -1;

        /// <summary>Where an element is on the panel; tests replace it because EditMode tests have no layout.</summary>
        public Func<VisualElement, Rect> Bounds = e => e.worldBound;

        /// <summary>Whether a target is still on screen (in a panel); tests replace it because their elements have no panel.</summary>
        public Func<VisualElement, bool> Alive = e => e.panel != null;

        public Tooltip(VisualElement root) => _root = root;

        public int OpenCount => _open.Count;

        /// <summary>The open tooltip windows, outermost first.</summary>
        public IReadOnlyList<VisualElement> Windows
        {
            get
            {
                var list = new List<VisualElement>();
                foreach (var o in _open)
                    list.Add(o.Window);
                return list;
            }
        }

        public void Attach(VisualElement target, Func<TooltipContent> content) => _targets.Add((target, content));

        /// <summary>Forgets <paramref name="target"/> (a rebuilt row).</summary>
        public void Detach(VisualElement target) => _targets.RemoveAll(t => t.Target == target);

        /// <summary>The screen rectangle of window <paramref name="index"/> (its real height once laid out, else a guess).</summary>
        public Rect WindowRect(int index)
        {
            var o = _open[index];
            var h = o.Window.layout.height;
            return new Rect(o.At.x, o.At.y, Width, h > 0 ? h : GuessHeight);
        }

        public bool Contains(Vector2 screen)
        {
            for (var i = 0; i < _open.Count; i++)
                if (WindowRect(i).Contains(screen))
                    return true;
            return false;
        }

        public void Tick(float now, Vector2 mouse)
        {
            _targets.RemoveAll(t => !Alive(t.Target));
            for (var i = 0; i < _open.Count; i++)
                Place(i);
            var inside = -1;
            for (var i = 0; i < _open.Count; i++)
                if (WindowRect(i).Contains(mouse))
                    inside = i;

            // How many windows stay: all up to the one under the mouse, plus the one opened by the term the mouse is on.
            var keep = 0;
            if (inside >= 0)
            {
                keep = inside + 1;
                if (_open.Count > keep && Bounds(_open[keep].Owner).Contains(mouse))
                    keep++;
            }
            else if (_open.Count > 0 && Bounds(_open[0].Owner).Contains(mouse))
                keep = 1;

            if (_open.Count > keep)
            {
                if (_closeSince < 0)
                    _closeSince = now;
                if (now - _closeSince >= CloseDelay)
                    CloseTo(keep);
            }
            else
                _closeSince = -1;

            VisualElement owner = null;
            Func<TooltipContent> content = null;
            var depth = 0;
            if (inside >= 0)
            {
                depth = inside + 1;
                if (depth < MaxDepth)
                    foreach (var term in _open[inside].Window.Query<Label>(className: "tip-term").ToList())
                        if (Bounds(term).Contains(mouse))
                        {
                            var key = (string)term.userData;
                            owner = term;
                            content = () => TermBook.Term(key);
                            break;
                        }
            }
            else
                foreach (var (target, targetContent) in _targets)
                    if (Bounds(target).Contains(mouse) && InView(target, mouse))
                    {
                        owner = target;
                        content = targetContent;
                        break;
                    }

            if (owner == null || (depth < _open.Count && _open[depth].Owner == owner))
            {
                _pendingOwner = null;
                return;
            }
            if (_pendingOwner != owner)
            {
                _pendingOwner = owner;
                _pendingContent = content;
                _pendingSince = now;
            }
            if (now - _pendingSince >= Delay)
            {
                CloseTo(depth);
                var shown = _pendingContent();
                if (shown != null)
                    Show(owner, shown);
                _pendingOwner = null;
            }
        }

        // A row scrolled out of its scroll view keeps bounds outside it: it counts only where its scroll view shows it.
        private bool InView(VisualElement target, Vector2 mouse)
        {
            var scroll = target.GetFirstAncestorOfType<ScrollView>();
            return scroll == null || Bounds(scroll.contentViewport).Contains(mouse);
        }

        private void CloseTo(int count)
        {
            while (_open.Count > count)
            {
                _open[_open.Count - 1].Window.RemoveFromHierarchy();
                _open.RemoveAt(_open.Count - 1);
            }
            _closeSince = -1;
        }

        private void Show(VisualElement owner, TooltipContent content)
        {
            var window = Build(content);
            _root.Add(window);
            _open.Add(new Open { Window = window, Owner = owner });
            Place(_open.Count - 1);
        }

        /// <summary>Puts window <paramref name="index"/> right below its owner (nested ones shifted right to overlap), pushed back inside the screen.</summary>
        private void Place(int index)
        {
            var o = _open[index];
            var owner = Bounds(o.Owner);
            var screen = Bounds(_root);
            var size = WindowRect(index);
            var x = owner.xMin + (index > 0 ? 16 : 0);
            var y = owner.yMax + 4;
            o.At = new Vector2(Mathf.Max(screen.xMin, Mathf.Min(x, screen.xMax - size.width)), Mathf.Max(screen.yMin, Mathf.Min(y, screen.yMax - size.height)));
            o.Window.style.left = o.At.x - screen.xMin;
            o.Window.style.top = o.At.y - screen.yMin;
        }

        private static VisualElement Build(TooltipContent content)
        {
            var window = UiKit.Panel(new VisualElement { name = "tooltip", pickingMode = PickingMode.Ignore });
            window.style.backgroundColor = UiKit.TipColour;
            window.style.position = Position.Absolute;
            window.style.width = Width;
            window.style.paddingTop = window.style.paddingBottom = 10;
            window.style.paddingLeft = window.style.paddingRight = 12;
            UiKit.SetFont(window);

            WrapText(UiKit.Text(window, 20, UiKit.TitleGold, FontStyle.Bold)).text = content.Title;

            var body = new VisualElement { pickingMode = PickingMode.Ignore };
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexWrap = Wrap.Wrap;
            body.style.marginTop = 4;
            window.Add(body);
            Label last = null;
            foreach (var (text, key) in TermBook.Split(content.Text))
            {
                if (key != null && TermBook.Term(key) != null)
                {
                    last = Word(body, text, UiKit.TitleGold);
                    last.AddToClassList("tip-term");
                    last.userData = key;
                    last.style.borderBottomWidth = 1;
                    last.style.borderBottomColor = UiKit.TitleGold;
                    continue;
                }
                // Plain text goes word by word so it wraps; a piece that starts without a space sticks to the word before it.
                var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                for (var i = 0; i < words.Length; i++)
                {
                    if (i == 0 && last != null && !char.IsWhiteSpace(text[0]))
                        last.style.marginRight = 0;
                    last = Word(body, words[i], UiKit.Parchment);
                }
            }

            if (content.Lines.Count > 0)
            {
                Ignore(UiKit.Divider(window));
                foreach (var (value, name) in content.Lines)
                {
                    var row = new VisualElement { pickingMode = PickingMode.Ignore };
                    row.style.flexDirection = FlexDirection.Row;
                    window.Add(row);
                    var number = WrapText(UiKit.Text(row, 13, value > 0 ? UiKit.Up : value < 0 ? UiKit.Danger : UiKit.Parchment, FontStyle.Bold));
                    number.text = value.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
                    number.style.width = 52;
                    var label = WrapText(UiKit.Text(row, 13, UiKit.Faded, FontStyle.Normal));
                    label.text = name;
                    label.style.flexShrink = 1;
                }
            }
            if (!string.IsNullOrEmpty(content.Note))
            {
                var note = WrapText(UiKit.Text(window, 12, UiKit.Faded, FontStyle.Italic));
                note.text = content.Note;
                note.style.marginTop = 4;
            }
            return window;
        }

        private static Label Word(VisualElement body, string text, Color colour)
        {
            var label = WrapText(UiKit.Text(body, 13, colour, FontStyle.Normal));
            label.text = text;
            label.style.marginRight = 4;
            return label;
        }

        private static T Ignore<T>(T e) where T : VisualElement
        {
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        // Every text of a window wraps inside it: it never grows past the window's width.
        private static Label WrapText(Label label)
        {
            Ignore(label);
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.maxWidth = Length.Percent(100);
            return label;
        }
    }
}
