using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Earth.Chronicle;
using Earth.Contracts.World;
using UnityEngine;
using UnityEngine.UIElements;
using static Earth.Unity.UiKit;

namespace Earth.Unity
{
    /// <summary>What the world status window shows (design 5-6). Top = strongest first, at most 10.</summary>
    public sealed class WorldSummary
    {
        public double Population;
        public double? PopulationChange;
        public int Civs;
        public int TopStage;
        public double OwnedShare;
        public PopulationLog Log;
        public IReadOnlyList<int> CivsPerStage;
        public IReadOnlyList<(string Id, string Name, int Score, Color32 Colour, Texture2D Flag)> Top;
    }

    /// <summary>
    /// The world status window (세계 현황): four number cards, the total population line (log scale, era starts dotted),
    /// the civs per stage as a donut with its legend, and the ten strongest civs. Pressing a row raises <see cref="CivClicked"/> and closes the window.
    /// </summary>
    public sealed class WorldWindow
    {
        private const int StageCount = 6;
        private const int MaxTicks = 5;
        private const float DonutSize = 150f;
        private const float DonutThickness = 26f;
        private const float LegendWidth = 160f;

        private static readonly Color32[] StageColours =
        {
            new Color32(0x7D, 0x8A, 0x5A, 255), new Color32(0xB8, 0x92, 0x4F, 255), new Color32(0xA0, 0x58, 0x3C, 255),
            new Color32(0x5A, 0x8F, 0xA0, 255), new Color32(0x7A, 0x64, 0xA0, 255), new Color32(0x5A, 0xA0, 0x5A, 255),
        };

        private VisualElement _window;
        private Tooltip _tooltip;
        private readonly Label[] _cardValues = new Label[4];
        private Label _populationChange;
        private VisualElement _plot;
        private VisualElement _plotLabels;
        private VisualElement _donut;
        private readonly Label[] _legendName = new Label[StageCount];
        private readonly Label[] _legendCount = new Label[StageCount];
        private readonly Label[] _legendShare = new Label[StageCount];
        private ScrollView _top;
        private readonly List<VisualElement> _topRows = new List<VisualElement>();
        private readonly List<(VisualElement Fill, Label Value)> _topScores = new List<(VisualElement, Label)>();
        private List<(string Id, string Name, Color32 Colour, Texture2D Flag)> _topShown;

        // What the painters draw, copied in Show.
        private (int Year, double Population)[] _points = new (int, double)[0];
        private (int Year, int Stage)[] _eras = new (int, int)[0];
        private int _minYear;
        private int _maxYear;
        private double _lowExp;
        private double _highExp;
        private readonly List<double> _tickFractions = new List<double>();
        private int[] _stageCounts = new int[StageCount];

        /// <summary>A row of the top list was pressed (the civ's id); the window has closed itself.</summary>
        public event Action<string> CivClicked;

        public bool IsOpen => _window != null && _window.style.display == DisplayStyle.Flex;

        /// <summary>Test hook: the values of the four cards (population, civs, top stage, owned share).</summary>
        public IReadOnlyList<Label> CardValues => _cardValues;

        /// <summary>Test hook: the rows of the strongest list.</summary>
        public IReadOnlyList<VisualElement> TopRows => _topRows;

        /// <summary>Test hook: the donut legend, one row per stage.</summary>
        public IReadOnlyList<(string Name, string Count, string Share)> LegendRows =>
            Enumerable.Range(0, StageCount).Select(i => (_legendName[i].text, _legendCount[i].text, _legendShare[i].text)).ToList();

        /// <summary>True when the screen point (pixels, y up) is on the open window.</summary>
        public bool Contains(Vector2 screenPosition)
        {
            if (!IsOpen)
            {
                return false;
            }

            var point = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            return _window.worldBound.Contains(point);
        }

        public void Open() => _window.style.display = DisplayStyle.Flex;

        public void Close() => _window.style.display = DisplayStyle.None;

        /// <summary>Builds the window under <paramref name="root"/>; the cards and rows get tooltips when <paramref name="tooltip"/> is given.</summary>
        public void Build(VisualElement root, Tooltip tooltip = null)
        {
            _tooltip = tooltip;
            _window = new VisualElement();
            Panel(_window);
            var s = _window.style;
            s.position = Position.Absolute;
            s.left = Length.Percent(15);
            s.top = Length.Percent(12.5f);
            s.width = Length.Percent(70);
            s.height = Length.Percent(75);
            s.paddingTop = s.paddingBottom = 18;
            s.paddingLeft = s.paddingRight = 18;
            s.display = DisplayStyle.None;
            root.Add(_window);

            // Title row and cards keep their height; the graph row and the top list share what is left (the list scrolls when short).
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.flexShrink = 0;
            _window.Add(header);
            var title = Text(header, 20, TitleGold, FontStyle.Bold);
            title.text = "세계 현황";
            title.style.flexGrow = 1;
            header.Add(CloseButton(Close));

            BuildCards();
            BuildMiddle();
            BuildTop();
        }

        /// <summary>Draws the summary: cards, graph, donut and the top list.</summary>
        public void Show(WorldSummary summary)
        {
            _cardValues[0].text = WorldStats.People(summary.Population);
            var change = summary.PopulationChange;
            _populationChange.text = change == null ? "" : (change.Value >= 0 ? "+" : "") + (change.Value * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
            _populationChange.style.color = change < 0 ? Danger : Up;
            _cardValues[1].text = summary.Civs.ToString(CultureInfo.InvariantCulture);
            _cardValues[2].text = DailyTalk.StageName((CivStage)Mathf.Clamp(summary.TopStage, 0, StageCount - 1));
            _cardValues[3].text = Mathf.RoundToInt((float)(summary.OwnedShare * 100)).ToString(CultureInfo.InvariantCulture) + "%";

            ShowGraph(summary.Log);
            ShowDonut(summary.CivsPerStage);
            ShowTop(summary.Top);
        }

        private void BuildCards()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 8;
            row.style.flexShrink = 0;
            _window.Add(row);
            var cards = new[]
            {
                ("population", "총인구", "world"), ("civs", "나라 수", "civs"), ("stage", "가장 앞선 시대", "stage"), ("world", "주인 있는 땅", null),
            };
            for (var i = 0; i < cards.Length; i++)
            {
                var (key, caption, term) = cards[i];
                var card = InnerBox(row);
                card.style.flexGrow = 1;
                card.style.flexBasis = 0;
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.marginRight = i < cards.Length - 1 ? 8 : 0;
                var icon = Icon(UiIcons.For(key), 28);
                icon.style.marginRight = 8;
                card.Add(icon);
                var texts = new VisualElement { pickingMode = PickingMode.Ignore };
                card.Add(texts);
                Text(texts, 12, Faded, FontStyle.Normal).text = caption;
                var value = new VisualElement { pickingMode = PickingMode.Ignore };
                value.style.flexDirection = FlexDirection.Row;
                value.style.alignItems = Align.FlexEnd;
                texts.Add(value);
                _cardValues[i] = Text(value, 20, Parchment, FontStyle.Bold);
                if (i == 0)
                {
                    _populationChange = Text(value, 13, Up, FontStyle.Bold);
                    _populationChange.style.marginLeft = 6;
                }

                _tooltip?.Attach(card, () => term != null
                    ? TermBook.Term(term)
                    : new TooltipContent { Title = "주인 있는 땅", Text = "세계의 모든 지역 가운데 어느 나라가 차지한 지역의 비율입니다." });
            }
        }

        private void BuildMiddle()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexGrow = 1;
            row.style.flexShrink = 1;
            row.style.flexBasis = 0;
            row.style.minHeight = DonutSize + 60;
            row.style.marginTop = 8;
            _window.Add(row);

            var graph = InnerBox(row);
            graph.style.flexGrow = 2;
            graph.style.flexBasis = 0;
            graph.style.marginRight = 8;
            graph.style.overflow = Overflow.Hidden;
            SectionTitle(graph, "총인구 변화");
            var holder = new VisualElement();
            holder.style.flexGrow = 1;
            holder.style.minHeight = 0;
            graph.Add(holder);
            _plot = new VisualElement { pickingMode = PickingMode.Ignore };
            _plot.style.position = Position.Absolute;
            _plot.style.left = 64;
            _plot.style.right = 16;
            _plot.style.top = 22;
            _plot.style.bottom = 26;
            _plot.generateVisualContent += PaintGraph;
            holder.Add(_plot);
            _plotLabels = new VisualElement { pickingMode = PickingMode.Ignore };
            _plotLabels.style.position = Position.Absolute;
            _plotLabels.style.left = _plotLabels.style.top = _plotLabels.style.right = _plotLabels.style.bottom = 0;
            _plot.Add(_plotLabels);

            var donut = InnerBox(row);
            donut.style.flexGrow = 1;
            donut.style.flexBasis = 0;
            donut.style.minWidth = DonutSize + LegendWidth + 30;
            donut.style.overflow = Overflow.Hidden;
            SectionTitle(donut, "나라 분포 (단계별)");
            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.alignItems = Align.Center;
            body.style.justifyContent = Justify.SpaceAround;
            body.style.flexGrow = 1;
            donut.Add(body);
            _donut = new VisualElement { pickingMode = PickingMode.Ignore };
            _donut.style.width = _donut.style.height = DonutSize;
            _donut.style.flexShrink = 0;
            _donut.generateVisualContent += PaintDonut;
            body.Add(_donut);
            var legend = new VisualElement();
            legend.style.width = LegendWidth;
            legend.style.flexShrink = 0;
            body.Add(legend);
            for (var i = 0; i < StageCount; i++)
            {
                var line = new VisualElement();
                line.style.flexDirection = FlexDirection.Row;
                line.style.alignItems = Align.Center;
                line.style.marginBottom = 3;
                legend.Add(line);
                var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
                Box(swatch.style, StageColours[i], Color.clear, 0, 2);
                swatch.style.width = swatch.style.height = 12;
                swatch.style.marginRight = 6;
                line.Add(swatch);
                _legendName[i] = Text(line, 13, Parchment, FontStyle.Normal);
                _legendName[i].text = DailyTalk.StageName((CivStage)i);
                _legendName[i].style.width = 52;
                _legendCount[i] = Text(line, 13, Parchment, FontStyle.Bold);
                _legendCount[i].style.width = 34;
                _legendCount[i].style.unityTextAlign = TextAnchor.MiddleRight;
                _legendShare[i] = Text(line, 12, Faded, FontStyle.Normal);
                _legendShare[i].style.width = 44;
                _legendShare[i].style.unityTextAlign = TextAnchor.MiddleRight;
            }
        }

        private void BuildTop()
        {
            var box = InnerBox(_window);
            box.style.marginTop = 8;
            box.style.flexGrow = 1;
            box.style.flexShrink = 1;
            box.style.flexBasis = 0;
            box.style.minHeight = 0;
            SectionTitle(box, "강한 나라 10위 (종합 점수)");
            _top = new ScrollView(ScrollViewMode.Vertical);
            _top.style.flexGrow = 1;
            _top.style.flexShrink = 1;
            _top.style.minHeight = 0;
            StyleScroll(_top);
            box.Add(_top);
        }

        // Log scale (the term text says so): people grow from thousands to billions.
        private void ShowGraph(PopulationLog log)
        {
            _points = log.Points.ToArray();
            _eras = log.EraStarts.ToArray();
            _plotLabels.Clear();
            _tickFractions.Clear();
            if (_points.Length == 0)
            {
                _plot.MarkDirtyRepaint();
                return;
            }

            _minYear = _points[0].Year;
            _maxYear = _points[_points.Length - 1].Year;
            _lowExp = Math.Floor(_points.Min(p => Math.Log10(Math.Max(p.Population, 1))));
            _highExp = Math.Ceiling(_points.Max(p => Math.Log10(Math.Max(p.Population, 1))));
            if (_highExp <= _lowExp)
            {
                _highExp = _lowExp + 1;
            }

            var step = Math.Max(1, (int)Math.Ceiling((_highExp - _lowExp) / (MaxTicks - 1)));
            for (var exp = _lowExp; exp <= _highExp; exp += step)
            {
                var fraction = (exp - _lowExp) / (_highExp - _lowExp);
                _tickFractions.Add(fraction);
                var label = PlotLabel(WorldStats.People(Math.Pow(10, exp)), 0, (float)(100 * (1 - fraction)));
                label.style.left = StyleKeyword.Auto;
                label.style.right = Length.Percent(100);
                label.style.marginRight = 6;
                label.style.translate = new Translate(0, Length.Percent(-50));
            }

            const int xTicks = 4;
            for (var i = 0; i < xTicks; i++)
            {
                var fraction = _maxYear == _minYear ? 0 : i / (double)(xTicks - 1);
                var label = PlotLabel(Narration.Year(_minYear + fraction * (_maxYear - _minYear)), (float)(100 * fraction), 100);
                label.style.marginTop = 4;
                label.style.translate = new Translate(Length.Percent((float)(-100 * fraction)), 0);
                if (_maxYear == _minYear)
                {
                    break;
                }
            }

            foreach (var (year, stage) in _eras)
            {
                var label = PlotLabel(DailyTalk.StageName((CivStage)Mathf.Clamp(stage, 0, StageCount - 1)), (float)(100 * XFraction(year)), 0);
                label.style.marginTop = -20;
                label.style.marginLeft = 3;
                label.style.color = TitleGold;
            }

            _plot.MarkDirtyRepaint();
        }

        private Label PlotLabel(string text, float leftPercent, float topPercent)
        {
            var label = Text(_plotLabels, 12, Faded, FontStyle.Normal);
            label.text = text;
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            label.style.left = Length.Percent(leftPercent);
            label.style.top = Length.Percent(topPercent);
            return label;
        }

        private double XFraction(int year) => _maxYear == _minYear ? 0 : (year - _minYear) / (double)(_maxYear - _minYear);

        private double YFraction(double population) => (Math.Log10(Math.Max(population, 1)) - _lowExp) / (_highExp - _lowExp);

        private void PaintGraph(MeshGenerationContext ctx)
        {
            var size = ctx.visualElement.contentRect.size;
            if (_points.Length == 0 || size.x <= 0 || size.y <= 0)
            {
                return;
            }

            var p = ctx.painter2D;
            p.lineWidth = 1;
            p.strokeColor = BarBack;
            foreach (var fraction in _tickFractions)
            {
                var y = (float)((1 - fraction) * size.y);
                p.BeginPath();
                p.MoveTo(new Vector2(0, y));
                p.LineTo(new Vector2(size.x, y));
                p.Stroke();
            }

            p.strokeColor = new Color(Faded.r, Faded.g, Faded.b, 0.6f);
            foreach (var (year, _) in _eras)
            {
                var x = (float)(XFraction(year) * size.x);
                for (var y = 0f; y < size.y; y += 8)
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, y));
                    p.LineTo(new Vector2(x, Mathf.Min(y + 4, size.y)));
                    p.Stroke();
                }
            }

            p.strokeColor = EdgeDark;
            p.BeginPath();
            p.MoveTo(Vector2.zero);
            p.LineTo(new Vector2(0, size.y));
            p.LineTo(new Vector2(size.x, size.y));
            p.Stroke();

            p.lineWidth = 2;
            p.lineJoin = LineJoin.Round;
            p.strokeColor = TitleGold;
            p.BeginPath();
            for (var i = 0; i < _points.Length; i++)
            {
                var at = new Vector2((float)(XFraction(_points[i].Year) * size.x), (float)((1 - YFraction(_points[i].Population)) * size.y));
                if (i == 0)
                {
                    p.MoveTo(at);
                }
                else
                {
                    p.LineTo(at);
                }
            }

            p.Stroke();
        }

        private void ShowDonut(IReadOnlyList<int> counts)
        {
            _stageCounts = Enumerable.Range(0, StageCount).Select(i => i < counts.Count ? counts[i] : 0).ToArray();
            var total = _stageCounts.Sum();
            for (var i = 0; i < StageCount; i++)
            {
                _legendCount[i].text = _stageCounts[i].ToString(CultureInfo.InvariantCulture);
                _legendShare[i].text = (total == 0 ? 0 : (int)Math.Round(100.0 * _stageCounts[i] / total, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture) + "%";
            }

            _donut.MarkDirtyRepaint();
        }

        private void PaintDonut(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var centre = new Vector2(DonutSize / 2, DonutSize / 2);
            var radius = (DonutSize - DonutThickness) / 2;
            p.lineWidth = DonutThickness;
            var total = _stageCounts.Sum();
            if (total == 0)
            {
                p.strokeColor = BarBack;
                p.BeginPath();
                p.Arc(centre, radius, Angle.Degrees(0), Angle.Degrees(360));
                p.Stroke();
                return;
            }

            var start = -90f;
            for (var i = 0; i < StageCount; i++)
            {
                if (_stageCounts[i] == 0)
                {
                    continue;
                }

                var end = start + 360f * _stageCounts[i] / total;
                p.strokeColor = StageColours[i];
                p.BeginPath();
                p.Arc(centre, radius, Angle.Degrees(start), Angle.Degrees(end));
                p.Stroke();
                start = end;
            }
        }

        // The rows are rebuilt only when the countries in them change (scores change most years and are set in place),
        // so a row stays under the pointer long enough for a click or its tooltip.
        private void ShowTop(IReadOnlyList<(string Id, string Name, int Score, Color32 Colour, Texture2D Flag)> top)
        {
            var best = top.Count == 0 ? 1 : Math.Max(1, top[0].Score);
            var shown = top.Select(t => (t.Id, t.Name, t.Colour, t.Flag)).ToList();
            if (_topShown != null && _topShown.SequenceEqual(shown))
            {
                for (var i = 0; i < top.Count; i++)
                {
                    SetTopScore(i, top[i].Score, best);
                }

                return;
            }

            _topShown = shown;
            foreach (var old in _topRows)
            {
                _tooltip?.Detach(old);
            }

            _topRows.Clear();
            _topScores.Clear();
            _top.Clear();
            for (var i = 0; i < top.Count; i++)
            {
                var (id, name, score, colour, flag) = top[i];
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.paddingTop = row.style.paddingBottom = 1;
                row.style.borderTopLeftRadius = row.style.borderTopRightRadius = row.style.borderBottomLeftRadius = row.style.borderBottomRightRadius = 2;
                row.RegisterCallback<PointerEnterEvent>(_ => row.style.backgroundColor = new Color(EdgeLight.r, EdgeLight.g, EdgeLight.b, 0.15f));
                row.RegisterCallback<PointerLeaveEvent>(_ => row.style.backgroundColor = Color.clear);
                row.RegisterCallback<ClickEvent>(_ =>
                {
                    CivClicked?.Invoke(id);
                    Close();
                });
                _top.Add(row);
                _topRows.Add(row);

                var rank = Text(row, 13, Faded, FontStyle.Bold);
                rank.text = (i + 1).ToString(CultureInfo.InvariantCulture) + ".";
                rank.style.width = 30;
                rank.pickingMode = PickingMode.Ignore;
                var crest = Crest(22, false, flag, colour, name.Substring(0, 1));
                crest.pickingMode = PickingMode.Ignore;
                crest.style.marginRight = 8;
                row.Add(crest);
                var label = Text(row, 14, Parchment, FontStyle.Normal);
                label.text = name;
                label.style.width = 150;
                label.pickingMode = PickingMode.Ignore;

                var back = new VisualElement { pickingMode = PickingMode.Ignore };
                Box(back.style, BarBack, Color.clear, 0, 2);
                back.style.flexGrow = 1;
                back.style.height = 10;
                back.style.marginLeft = back.style.marginRight = 8;
                row.Add(back);
                var fill = new VisualElement { pickingMode = PickingMode.Ignore };
                fill.style.height = 10;
                fill.style.backgroundColor = BarFill;
                fill.style.borderTopLeftRadius = fill.style.borderTopRightRadius = fill.style.borderBottomLeftRadius = fill.style.borderBottomRightRadius = 2;
                back.Add(fill);

                var value = Text(row, 13, Parchment, FontStyle.Bold);
                value.name = "top-score";
                value.style.width = 36;
                value.style.unityTextAlign = TextAnchor.MiddleRight;
                value.pickingMode = PickingMode.Ignore;
                _topScores.Add((fill, value));
                SetTopScore(i, score, best);
                _tooltip?.Attach(row, () => TermBook.Term("score"));
            }
        }

        private void SetTopScore(int row, int score, int best)
        {
            _topScores[row].Fill.style.width = Length.Percent(100f * score / best);
            _topScores[row].Value.text = score.ToString(CultureInfo.InvariantCulture);
        }
    }
}
