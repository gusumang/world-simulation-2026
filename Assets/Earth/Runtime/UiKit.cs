using Earth.Chronicle;
using UnityEngine;
using UnityEngine.UIElements;

namespace Earth.Unity
{
    /// <summary>The shared look of the screens drawn in code (dark warm panel, gold edge and titles, in the style of Crusader Kings 3), taken from the country panel.</summary>
    public static class UiKit
    {
        public static readonly Color PanelColour = new Color32(0x18, 0x16, 0x14, 219);
        /// <summary>The panel colour nearly opaque (alpha 0.97), for tooltips, so text behind them does not show through.</summary>
        public static readonly Color TipColour = new Color32(0x18, 0x16, 0x14, 247);
        public static readonly Color Inner = new Color32(0x24, 0x1F, 0x1A, 230);
        public static readonly Color EdgeDark = new Color32(0x7A, 0x5F, 0x36, 255);
        public static readonly Color EdgeLight = new Color32(0xC9, 0xA3, 0x64, 255);
        public static readonly Color TitleGold = new Color32(0xE3, 0xC2, 0x7A, 255);
        public static readonly Color Parchment = new Color32(0xE8, 0xDC, 0xC4, 255);
        public static readonly Color Faded = new Color32(0xB8, 0xA8, 0x88, 255);
        public static readonly Color BarFill = new Color32(0xB8, 0x92, 0x4F, 255);
        public static readonly Color BarBack = new Color32(0x3A, 0x33, 0x2A, 255);
        public static readonly Color Danger = new Color32(0xD0, 0x50, 0x3C, 255);
        public static readonly Color Rival = new Color32(0xA0, 0x58, 0x3C, 255);
        public static readonly Color Up = new Color32(0x5A, 0xA0, 0x5A, 255);

        /// <summary>Nine-slice borders (px in the 2x picture) of each picture, as printed by tools/ui/cut_ck3_ui.py (divider, tab, diamond, crest and crest_round are not sliced).</summary>
        public static readonly (string Name, int Left, int Right, int Top, int Bottom)[] Slices =
        {
            ("frame", 72, 72, 72, 72),
            ("header", 8, 8, 8, 24),
            ("button", 40, 40, 16, 16),
            ("button_hover", 40, 40, 16, 16),
            ("banner", 517, 517, 107, 79),
        };

        /// <summary>How far (share of the crest size, each side) the square crest frame picture reaches past the crest: its mid-side points (12 px beyond the 276 px square in the reference).</summary>
        public const float CrestOverhang = 12f / 276f;

        private static FontDefinition? _titleFont;
        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> Images = new System.Collections.Generic.Dictionary<string, Texture2D>();

        /// <summary>A chronicle line as one text: "⚠ " for a threat, the year, <paramref name="separator"/>, the sentence.</summary>
        public static string ChronicleText(ChronicleLine line, string separator) => (line.Threat ? "⚠ " : "") + Narration.Year(line.Year) + separator + line.Text;

        public static Color ThreatColour(ChronicleLine line) => line.Threat ? Danger : Parchment;

        /// <summary>The one UI font, serif (Myeongjo, as in Crusader Kings 3), on <paramref name="e"/> and the tree under it: Noto Serif KR
        /// shipped in Resources/UI/Fonts (an OS font list is not used: text takes only its first family, and one it cannot load breaks
        /// the drawing of the whole panel). Malgun Gothic when missing.</summary>
        public static void SetFont(VisualElement e)
        {
            if (_titleFont == null)
            {
                var font = Resources.Load<Font>("UI/Fonts/NotoSerifKR-Regular");
                _titleFont = FontDefinition.FromFont(font != null ? font : Font.CreateDynamicFontFromOSFont("Malgun Gothic", 16));
            }
            e.style.unityFontDefinition = _titleFont.Value;
        }

        /// <summary>A UI picture from Resources/UI (cached); null when there is none.</summary>
        public static Texture2D Image(string name)
        {
            if (!Images.TryGetValue(name, out var image))
                Images[name] = image = Resources.Load<Texture2D>("UI/" + name);
            return image;
        }

        /// <summary>Puts the picture <paramref name="name"/> on <paramref name="s"/> as a nine-slice at half scale (pictures are drawn at 2x); false when the picture is missing.</summary>
        public static bool ApplySlice(IStyle s, string name)
        {
            var texture = Image(name);
            if (texture == null)
                return false;
            foreach (var slice in Slices)
            {
                if (slice.Name != name)
                    continue;
                s.backgroundImage = new StyleBackground(texture);
                s.unitySliceLeft = slice.Left;
                s.unitySliceRight = slice.Right;
                s.unitySliceTop = slice.Top;
                s.unitySliceBottom = slice.Bottom;
                s.unitySliceScale = 0.5f;
                return true;
            }
            return false;
        }

        /// <summary>The window's dark translucent back plus a gold frame layer on top of it (<paramref name="frameImage"/> null = plain gold lines); returns the window.</summary>
        public static VisualElement Panel(VisualElement window, string frameImage = "frame")
        {
            window.style.backgroundColor = PanelColour;
            window.style.borderTopLeftRadius = window.style.borderTopRightRadius = window.style.borderBottomLeftRadius = window.style.borderBottomRightRadius = 2;
            Frame(window, frameImage);
            return window;
        }

        /// <summary>A full-size, click-through frame layer on <paramref name="host"/>: the picture <paramref name="image"/> as a nine-slice, or two gold lines drawn in code when it is null or missing.</summary>
        public static VisualElement Frame(VisualElement host, string image = "frame")
        {
            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.style.position = Position.Absolute;
            frame.style.left = frame.style.top = frame.style.right = frame.style.bottom = 0;
            host.Add(frame);
            if (image != null && ApplySlice(frame.style, image))
                return frame;
            Box(frame.style, Color.clear, EdgeDark, 2, 0);
            var inner = new VisualElement { pickingMode = PickingMode.Ignore };
            Box(inner.style, Color.clear, EdgeLight, 1, 0);
            inner.style.position = Position.Absolute;
            inner.style.left = inner.style.top = inner.style.right = inner.style.bottom = 0;
            frame.Add(inner);
            return frame;
        }

        /// <summary>A fixed-size (never stretched) picture element at half scale (pictures are drawn at 2x); null when the picture is missing.</summary>
        public static VisualElement FixedImage(string name)
        {
            var texture = Image(name);
            if (texture == null)
                return null;
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.backgroundImage = new StyleBackground(texture);
            e.style.width = texture.width / 2;
            e.style.height = texture.height / 2;
            e.style.flexShrink = 0;
            return e;
        }

        /// <summary>A gold icon from Resources/UI/Icons at <paramref name="size"/> px square, click-through; an empty box of the same size when the picture is missing.</summary>
        public static VisualElement Icon(string name, float size)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.width = size;
            e.style.height = size;
            e.style.flexShrink = 0;
            var texture = Image("Icons/" + name);
            if (texture != null)
                e.style.backgroundImage = new StyleBackground(texture);
            return e;
        }

        /// <summary>A gold line under a heading: a stretching fading line picture with a fixed-size diamond centred on it (a plain faint line when the pictures are missing).</summary>
        public static VisualElement Divider(VisualElement parent)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.marginTop = 2;
            row.style.marginBottom = 4;
            var lineImage = Image("divider");
            var diamond = FixedImage("diamond");
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            if (lineImage != null && diamond != null)
            {
                row.style.height = 8;
                row.style.alignItems = Align.Center;
                row.style.justifyContent = Justify.Center;
                line.style.backgroundImage = new StyleBackground(lineImage);
                line.style.height = lineImage.height / 2;
                line.style.position = Position.Absolute;
                line.style.left = line.style.right = 0;
                line.style.top = (8 - lineImage.height / 2) / 2;
                row.Add(line);
                row.Add(diamond);
            }
            else
            {
                row.style.height = 1;
                row.style.backgroundColor = new Color(EdgeLight.r, EdgeLight.g, EdgeLight.b, 0.35f);
            }
            parent.Add(row);
            return row;
        }

        public static Label SectionTitle(VisualElement parent, string text)
        {
            var label = Text(parent, 13, TitleGold, FontStyle.Bold);
            label.text = text;
            Divider(parent);
            return label;
        }

        /// <summary>An inner card (darker back, padding 8/10) added to <paramref name="parent"/>; margins are the caller's.</summary>
        public static VisualElement InnerBox(VisualElement parent)
        {
            var box = new VisualElement();
            Box(box.style, Inner, Color.clear, 0, 2);
            box.style.paddingTop = box.style.paddingBottom = 8;
            box.style.paddingLeft = box.style.paddingRight = 10;
            parent.Add(box);
            return box;
        }

        /// <summary>The small "✕" close button of a window header.</summary>
        public static Button CloseButton(System.Action close)
        {
            var button = GoldButton("✕", close);
            button.style.fontSize = 13;
            button.style.paddingTop = button.style.paddingBottom = 2;
            button.style.paddingLeft = button.style.paddingRight = 14;
            return button;
        }

        public static Button GoldButton(string text, System.Action clicked)
        {
            var button = new Button(clicked) { text = text };
            if (ApplySlice(button.style, "button"))
            {
                Box(button.style, Color.clear, Color.clear, 0, 0);
                var normal = Image("button");
                var hover = Image("button_hover");
                if (hover != null)
                {
                    button.RegisterCallback<PointerEnterEvent>(_ => button.style.backgroundImage = new StyleBackground(hover));
                    button.RegisterCallback<PointerLeaveEvent>(_ => button.style.backgroundImage = new StyleBackground(normal));
                }
            }
            else
                Box(button.style, Inner, EdgeLight, 1, 2);
            button.style.color = TitleGold;
            button.style.fontSize = 15;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.style.paddingTop = button.style.paddingBottom = 6;
            button.style.paddingLeft = button.style.paddingRight = 14;
            return button;
        }

        /// <summary>A caption with its value on the right, and a thin bar under them; returns the value label.</summary>
        public static Label Bar(VisualElement parent, string caption, Color colour, out VisualElement fill)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            parent.Add(row);
            Text(row, 12, Faded, FontStyle.Normal).text = caption;
            var value = Text(row, 13, Parchment, FontStyle.Bold);

            var back = new VisualElement();
            Box(back.style, BarBack, Color.clear, 0, 2);
            back.style.height = 6;
            back.style.marginTop = 3;
            back.style.marginBottom = 8;
            parent.Add(back);
            fill = new VisualElement();
            fill.style.height = 6;
            fill.style.backgroundColor = colour;
            fill.style.borderTopLeftRadius = fill.style.borderTopRightRadius = fill.style.borderBottomLeftRadius = fill.style.borderBottomRightRadius = 2;
            back.Add(fill);
            return value;
        }

        /// <summary>A row of icon (20), a bar with <paramref name="caption"/> written inside it over the fill, and the value on the right; returns the value label. The caller sets the fill width.</summary>
        public static Label IconBar(VisualElement parent, string key, string caption, out VisualElement fill)
        {
            var row = new VisualElement { name = "icon-bar" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 8;
            parent.Add(row);
            row.Add(Icon(UiIcons.For(key), 20));

            var back = new VisualElement();
            Box(back.style, BarBack, Color.clear, 0, 2);
            back.style.flexGrow = 1;
            back.style.height = 20;
            back.style.marginLeft = back.style.marginRight = 6;
            row.Add(back);
            fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.style.position = Position.Absolute;
            fill.style.left = fill.style.top = fill.style.bottom = 0;
            fill.style.backgroundColor = BarFill;
            fill.style.borderTopLeftRadius = fill.style.borderTopRightRadius = fill.style.borderBottomLeftRadius = fill.style.borderBottomRightRadius = 2;
            back.Add(fill);
            // The caption covers the bar and centres itself in it (in the flow it sat on the bar's bottom edge).
            var text = Text(back, 12, Parchment, FontStyle.Normal);
            text.text = caption;
            text.pickingMode = PickingMode.Ignore;
            text.style.position = Position.Absolute;
            text.style.left = 6;
            text.style.top = text.style.bottom = 0;
            text.style.right = 0;
            text.style.marginTop = text.style.marginBottom = text.style.paddingTop = text.style.paddingBottom = 0;
            text.style.unityTextAlign = TextAnchor.MiddleLeft;
            var value = Text(row, 13, Parchment, FontStyle.Bold);
            value.style.unityTextAlign = TextAnchor.MiddleRight;
            return value;
        }

        /// <summary>The vertical scroll bar in the panel colours: a thin dark track, a gold thumb with a light gold edge, no arrow buttons.</summary>
        public static void StyleScroll(ScrollView scroll)
        {
            var bar = scroll.verticalScroller;
            bar.style.width = 8;
            Box(bar.style, Color.clear, Color.clear, 0, 0);
            bar.lowButton.style.display = DisplayStyle.None;
            bar.highButton.style.display = DisplayStyle.None;
            var slider = bar.slider;
            slider.style.marginTop = slider.style.marginBottom = slider.style.marginLeft = slider.style.marginRight = 0;
            var track = slider.Q(className: BaseSlider<float>.trackerUssClassName);
            Box(track.style, BarBack, Color.clear, 0, 4);
            track.style.left = track.style.right = 0;
            track.style.width = StyleKeyword.Auto;
            var thumb = slider.Q(className: BaseSlider<float>.draggerUssClassName);
            Box(thumb.style, BarFill, EdgeLight, 1, 4);
            thumb.style.left = 0;
            thumb.style.width = 8;
            thumb.style.marginLeft = thumb.style.marginRight = 0;
            slider.Q(className: BaseSlider<float>.draggerBorderUssClassName).style.display = DisplayStyle.None;
        }

        /// <summary>A square (or round) emblem of <paramref name="size"/> px: the flag picture when there is one, else the era emblem (<see cref="UiEmblems"/>, small, gold, on the country colour), else the country colour with its first letter in serif; framed by the crest (crest_round) picture stretched over it (a 1px gold line when it is missing).</summary>
        public static VisualElement Crest(float size, bool round, Texture2D flag, Color colour, string letter)
        {
            var crest = new VisualElement();
            crest.style.width = crest.style.height = size;
            crest.style.flexShrink = 0;
            crest.style.alignItems = Align.Center;
            crest.style.justifyContent = Justify.Center;
            Box(crest.style, colour, Color.clear, 0, 0);
            if (round)
                crest.style.borderTopLeftRadius = crest.style.borderTopRightRadius = crest.style.borderBottomLeftRadius = crest.style.borderBottomRightRadius = new Length(50, LengthUnit.Percent);
            if (UiEmblems.IsEmblem(flag))
            {
                var emblem = new VisualElement { name = "crest-emblem", pickingMode = PickingMode.Ignore };
                emblem.style.width = emblem.style.height = size * 0.7f;
                emblem.style.backgroundImage = new StyleBackground(flag);
                emblem.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                crest.Add(emblem);
            }
            else if (flag != null)
            {
                crest.style.backgroundImage = new StyleBackground(flag);
                crest.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            else
            {
                var text = Text(crest, Mathf.Max(12, Mathf.RoundToInt(size * 0.45f)), Parchment, FontStyle.Bold);
                text.text = letter;
                text.pickingMode = PickingMode.Ignore;
                SetFont(text);
            }
            // The frame picture is stretched over the whole crest (not sliced), so its ornament keeps its shape at every size.
            var ringImage = Image(round ? "crest_round" : "crest");
            if (ringImage != null)
            {
                var over = round ? 0f : size * CrestOverhang;
                var ring = new VisualElement { name = "crest-ring", pickingMode = PickingMode.Ignore };
                ring.style.position = Position.Absolute;
                ring.style.left = ring.style.top = -over;
                ring.style.width = ring.style.height = size + 2 * over;
                ring.style.backgroundImage = new StyleBackground(ringImage);
                ring.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                crest.Add(ring);
            }
            else
            {
                crest.style.borderTopWidth = crest.style.borderRightWidth = crest.style.borderBottomWidth = crest.style.borderLeftWidth = 1;
                crest.style.borderTopColor = crest.style.borderRightColor = crest.style.borderBottomColor = crest.style.borderLeftColor = EdgeLight;
            }
            return crest;
        }

        /// <summary>True when <paramref name="focused"/> is a text field or inside one (keyboard shortcuts wait while the user types).</summary>
        public static bool IsTyping(Focusable focused)
        {
            return focused is VisualElement e && (e is TextField || e.GetFirstAncestorOfType<TextField>() != null);
        }

        /// <summary>The small trend arrow beside a value; set it with <see cref="SetTrend"/>.</summary>
        public static Label Trend(VisualElement parent)
        {
            var label = Text(parent, 13, Parchment, FontStyle.Bold);
            label.text = "";
            return label;
        }

        /// <summary>▲ green for <paramref name="direction"/> above 0, ▼ red below 0, empty at 0.</summary>
        public static void SetTrend(Label trend, int direction)
        {
            trend.text = direction > 0 ? "▲" : direction < 0 ? "▼" : "";
            trend.style.color = direction < 0 ? Danger : Up;
        }

        public static Label Pair(VisualElement parent, string caption, Color valueColour)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.paddingLeft = row.style.paddingRight = 10;
            parent.Add(row);
            Text(row, 12, Faded, FontStyle.Normal).text = "◆ " + caption;
            return Text(row, 13, valueColour, FontStyle.Bold);
        }

        public static void Box(IStyle s, Color background, Color edge, float edgeWidth, float radius)
        {
            s.backgroundColor = background;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = radius;
            s.borderTopWidth = s.borderRightWidth = s.borderBottomWidth = s.borderLeftWidth = edgeWidth;
            s.borderTopColor = s.borderRightColor = s.borderBottomColor = s.borderLeftColor = edge;
        }

        public static Label Text(VisualElement parent, int size, Color colour, FontStyle fontStyle)
        {
            var label = new Label();
            label.style.fontSize = size;
            label.style.color = colour;
            label.style.unityFontStyleAndWeight = fontStyle;
            parent.Add(label);
            return label;
        }
    }
}
