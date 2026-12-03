using System.Collections.Generic;
using System;
using System.Globalization;
using System.Linq;
using Earth.Chronicle;
using Earth.Contracts.World;
using UnityEngine;
using UnityEngine.UIElements;
using static Earth.Unity.UiKit;

namespace Earth.Unity
{
    /// <summary>What the people tab shows of a ruler (design 5-9). Nothing fills it yet: the historical people plan will.</summary>
    public sealed class RulerView
    {
        public string Name;
        public string Title;
        public int Age;
        public IReadOnlyList<(string Key, int Value)> Abilities;
        public IReadOnlyList<(string Name, string Relation)> Family;
    }

    /// <summary>
    /// The big country detail window (상세정보): flag and title, tabs 개요 / 나라 정보 / 인물 / 역사 / 민심 / 비교. The overview is the panel's content,
    /// 나라 정보 is a <see cref="CivDetailInfo"/> the owner hands in, the history is the chronicle, the people's feed shows
    /// <see cref="MoodFeed.Lines"/>. Their lines show their cause as a tooltip the owner words (<see cref="HistoryTip"/>, <see cref="FeedTip"/>).
    /// </summary>
    public sealed class CountryWindow
    {
        public const int MaxExpanded = 20;
        public static readonly string[] TabNames = { "개요", "나라 정보", "인물", "역사", "민심", "비교" };

        private const int OverviewTab = 0, InfoTab = 1, PeopleTab = 2, HistoryTab = 3, FeedTab = 4, CompareTab = 5;
        private const string RulerNote = "통치자와 인물은 역사 인물 계획이 끝나면 나옵니다";
        private const int FamilySlots = 5;

        // The four lines under the big crest of the overview: stat key (icon and term) and caption.
        private static readonly (string Key, string Caption)[] OverviewLines =
        {
            ("population", "인구"), ("regions", "영토"), ("stage", "단계"), ("score", "종합"),
        };

        // The nine lines of the compare tab (design 5-5): stat key (icon) and caption.
        private static readonly (string Key, string Caption)[] CompareLines =
        {
            ("population", "인구"), ("regions", "영토"), ("stage", "단계"), ("military", "군사"), ("legitimacy", "정통성"),
            ("commerce", "상업"), ("industry", "산업"), ("literacy", "문해율"), ("score", "종합"),
        };

        // The ability icons of the empty ruler frame: diplomacy, military, learning.
        private static readonly (string Key, int Value)[] FrameAbilities = { ("diplomacy", 0), ("military", 0), ("literacy", 0) };

        private VisualElement _window;
        private Tooltip _tooltip;
        private readonly List<VisualElement> _traitTips = new List<VisualElement>();
        private readonly List<VisualElement> _detailTips = new List<VisualElement>();
        private readonly List<VisualElement> _feedTips = new List<VisualElement>();
        private VisualElement _flag;
        private Label _flagLetter;
        private VisualElement _flagEmblem;
        private Label _title;
        private Label _origin;
        private readonly Button[] _tabs = new Button[TabNames.Length];
        private readonly VisualElement[] _tabLines = new VisualElement[TabNames.Length];
        private readonly VisualElement[] _pages = new VisualElement[TabNames.Length];
        private ScrollView _history;
        private ScrollView _feed;
        private VisualElement _overview;
        private VisualElement _overviewCrest;
        private readonly Label[] _overviewValues = new Label[OverviewLines.Length];
        private VisualElement _overviewNeighbours;
        private ScrollView _traits;
        private Texture2D _flagImage;
        private Color32 _colour;
        private RulerView _ruler;
        private ScrollView _details;
        private CivDetailInfo _detailDrawn;
        private CountryNews _news;
        private CivInfo _info;
        private int _tab;
        private FeedLine _expanded;

        private VisualElement _compareHead;
        private VisualElement _compareList;
        private TextField _compareSearch;
        private ScrollView _compareItems;
        private VisualElement _compareBody;
        private IReadOnlyList<(string Id, string Name, int Stage, int Score, Color32 Colour, Texture2D Flag)> _compareCivs;

        // History rows as drawn, newest first, with the chronicle they show and each line's event count when drawn.
        private readonly List<(ChronicleLine Line, Label Label, int Events)> _historyRows = new List<(ChronicleLine, Label, int)>();
        private object _historyOf;
        private bool _historyDrawn;

        /// <summary>The cause of a history line as a tooltip (the owner sets it; null = no tooltip).</summary>
        public Func<ChronicleLine, TooltipContent> HistoryTip { get; set; } = line => null;

        /// <summary>The cause of a feed line as a tooltip (the owner sets it; null = no tooltip).</summary>
        public Func<FeedLine, TooltipContent> FeedTip { get; set; } = line => null;

        /// <summary>The world average of each value by its caption (traits over civs that have them, land values over civs with land); the owner sets it when the year changes.</summary>
        public IReadOnlyDictionary<string, double> WorldAverages { get; set; } = new Dictionary<string, double>();

        /// <summary>The window was closed (by the cross or <see cref="Close"/>).</summary>
        public event System.Action Closed;

        /// <summary>The right country slot of the compare tab was pressed: the owner answers with <see cref="ShowCompareList"/>.</summary>
        public event System.Action CompareListNeeded;

        /// <summary>A country of the compare list was chosen (its id): the owner answers with <see cref="ShowCompare"/>.</summary>
        public event System.Action<string> CompareChosen;

        /// <summary>The country info tab was chosen (by the user or <see cref="ShowTab"/>): the owner redraws it with a fresh detail.</summary>
        public event System.Action InfoSelected;

        /// <summary>The compare tab was chosen: the owner redraws it with the world as it is now (time may have run on another tab).</summary>
        public event System.Action CompareSelected;

        public bool IsOpen => _window != null && _window.style.display == DisplayStyle.Flex;

        /// <summary>Text of the title, for tests.</summary>
        public string Title => _title.text;

        public int ActiveTab => _tab;

        /// <summary>True while the country info page is the one shown (the owner builds the detail only then).</summary>
        public bool InfoShown => _tab == InfoTab;

        /// <summary>True while the compare page is the one shown (the owner redraws it when the year changes).</summary>
        public bool CompareShown => _tab == CompareTab;

        public IReadOnlyList<Button> Tabs => _tabs;

        /// <summary>Last year's trait values, for the overview's arrows (the owner shares one).</summary>
        public TraitMemory Memory { get; set; } = new TraitMemory();

        /// <summary>Test hook: the overview page content.</summary>
        public VisualElement Overview => _overview;

        /// <summary>Test hook: the people page.</summary>
        public VisualElement People => _pages[PeopleTab];

        /// <summary>Test hook: the compare page.</summary>
        public VisualElement Compare => _pages[CompareTab];

        /// <summary>The rows of the history page, newest first, for tests.</summary>
        public VisualElement HistoryRows => _history.contentContainer;

        /// <summary>True when the screen point (pixels, y up) is on the open window.</summary>
        public bool Contains(Vector2 screenPosition)
        {
            if (_window == null || _window.style.display != DisplayStyle.Flex)
            {
                return false;
            }

            var point = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            return _window.worldBound.Contains(point);
        }

        /// <summary>Builds the window under <paramref name="root"/>; the rows get their tooltips when <paramref name="tooltip"/> is given.</summary>
        public void Build(VisualElement root, Tooltip tooltip = null)
        {
            _tooltip = tooltip;
            _window = new VisualElement();
            Panel(_window);
            var s = _window.style;
            s.position = Position.Absolute;
            s.left = Length.Percent(20);
            s.top = Length.Percent(15);
            s.width = Length.Percent(60);
            s.height = Length.Percent(70);
            s.paddingTop = s.paddingBottom = 14;
            s.paddingLeft = s.paddingRight = 16;
            s.display = DisplayStyle.None;
            root.Add(_window);

            BuildHeader();
            BuildTabs();

            var body = new VisualElement();
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.marginTop = 8;
            body.style.minHeight = 0;
            _window.Add(body);
            for (var i = 0; i < _pages.Length; i++)
            {
                _pages[i] = new VisualElement();
                _pages[i].style.flexGrow = 1;
                _pages[i].style.flexShrink = 1;
                _pages[i].style.minHeight = 0;
                body.Add(_pages[i]);
            }

            BuildOverview(tooltip);
            BuildCompare();
            _details = new ScrollView(ScrollViewMode.Vertical);
            _details.style.flexGrow = 1;
            _details.style.flexShrink = 1;
            _details.style.minHeight = 0;
            StyleScroll(_details);
            _pages[InfoTab].Add(_details);
            ShowRuler(null);
            _history = NewScroll(_pages[HistoryTab]);
            _feed = NewScroll(_pages[FeedTab]);
            SetTab(OverviewTab);
        }

        public void Open(CountryNews news, CivInfo info, Texture2D flag, Color32 colour, IReadOnlyList<(string Id, string Name, Color32 Colour, Texture2D Flag)> neighbours)
        {
            _news = news;
            _expanded = null;
            _historyDrawn = false;
            _window.style.display = DisplayStyle.Flex;
            var emblem = UiEmblems.IsEmblem(flag);
            _flag.style.backgroundImage = flag == null || emblem ? new StyleBackground(StyleKeyword.None) : new StyleBackground(flag);
            _flag.style.backgroundColor = flag == null || emblem ? (Color)colour : BarBack;
            _flagEmblem.style.backgroundImage = emblem ? new StyleBackground(flag) : new StyleBackground(StyleKeyword.None);
            _flagEmblem.style.display = emblem ? DisplayStyle.Flex : DisplayStyle.None;
            _flagLetter.text = flag == null && info != null ? info.Name.Substring(0, 1) : "";
            _flagImage = flag;
            _colour = colour;
            _info = info;
            ShowRuler(_ruler);
            SetTab(OverviewTab);
            _details.Clear();
            _detailDrawn = null;
            _compareCivs = null;
            _compareList.style.display = DisplayStyle.None;
            Refresh(info, neighbours);
            ShowCompare(null, false);
        }

        /// <summary>Draws the overview, country info (only when <paramref name="detail"/> is a new object) or history again (only the page that is shown). The feed is drawn when a line is added (<see cref="RefreshFeed"/>) or its tab is chosen.</summary>
        public void Refresh(CivInfo info, IReadOnlyList<(string Id, string Name, Color32 Colour, Texture2D Flag)> neighbours, CivDetailInfo detail = null)
        {
            if (info == null)
            {
                return;
            }

            _info = info;
            _title.text = info.Name + " 상세정보";
            _origin.text = info.Origin ?? "";
            _origin.style.display = info.Origin == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (_tab == OverviewTab)
            {
                DrawOverview(neighbours);
            }
            else if (_tab == InfoTab)
            {
                DrawDetails(detail);
            }
            else if (_tab == HistoryTab)
            {
                DrawHistory();
            }
        }

        /// <summary>The feed got a new line: draws it when the feed page is shown.</summary>
        public void RefreshFeed()
        {
            if (IsOpen && _tab == FeedTab)
            {
                DrawFeed();
            }
        }

        /// <summary>Shows one of the tabs (after <see cref="Open"/>).</summary>
        public void ShowTab(int tab)
        {
            UserTab(Mathf.Clamp(tab, 0, _tabs.Length - 1));
        }

        private void UserTab(int tab)
        {
            SetTab(tab);
            if (tab == InfoTab)
            {
                InfoSelected?.Invoke();
            }
            else if (tab == CompareTab)
            {
                CompareSelected?.Invoke();
            }
        }

        public void Close()
        {
            if (_window == null || _window.style.display != DisplayStyle.Flex)
            {
                return;
            }

            _window.style.display = DisplayStyle.None;
            Closed?.Invoke();
        }

        private void BuildHeader()
        {
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            if (ApplySlice(header.style, "header"))
                header.style.paddingTop = header.style.paddingBottom = header.style.paddingLeft = header.style.paddingRight = 6;
            _window.Add(header);

            _flag = new VisualElement();
            Box(_flag.style, BarBack, EdgeLight, 2, 2);
            _flag.style.width = 84;
            _flag.style.height = 56;
            _flag.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            _flag.style.overflow = Overflow.Hidden;
            _flag.style.alignItems = Align.Center;
            _flag.style.justifyContent = Justify.Center;
            _flag.style.marginRight = 12;
            header.Add(_flag);
            _flagLetter = Text(_flag, 28, Parchment, FontStyle.Bold);
            _flagEmblem = new VisualElement { name = "header-emblem", pickingMode = PickingMode.Ignore };
            _flagEmblem.style.width = _flagEmblem.style.height = 56 * 0.7f;
            _flagEmblem.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            _flag.Add(_flagEmblem);

            var titles = new VisualElement();
            titles.style.flexGrow = 1;
            header.Add(titles);
            _title = Text(titles, 20, TitleGold, FontStyle.Bold);
            _origin = Text(titles, 12, Faded, FontStyle.Normal);
            header.Add(CloseButton(Close));
        }

        private void BuildTabs()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 10;
            row.style.flexShrink = 0;
            _window.Add(row);
            for (var i = 0; i < _tabs.Length; i++)
            {
                var index = i;
                var cell = TabButton(TabNames[i], () => UserTab(index), out _tabs[i], out _tabLines[i]);
                // The submitted build shows no people: the tab stays built but out of sight.
                cell.style.display = i == PeopleTab ? DisplayStyle.None : DisplayStyle.Flex;
                row.Add(cell);
            }
        }

        // A text-only tab (still a Button): serif 13 Faded; the chosen one is gold with a line under it (SetTab).
        // The line is the button's sibling in a holder: a button with a child is no longer sized to its text (width 0).
        private static VisualElement TabButton(string text, System.Action clicked, out Button tab, out VisualElement line)
        {
            var holder = new VisualElement();
            holder.style.flexShrink = 0;
            holder.style.marginRight = 14;
            tab = new Button(clicked) { text = text };
            holder.Add(tab);
            Box(tab.style, Color.clear, Color.clear, 0, 0);
            tab.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            tab.style.fontSize = 13;
            tab.style.unityFontStyleAndWeight = FontStyle.Bold;
            tab.style.marginLeft = tab.style.marginRight = 0;
            tab.style.paddingTop = 4;
            tab.style.paddingBottom = 8;
            tab.style.paddingLeft = tab.style.paddingRight = 4;
            line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.left = line.style.right = 0;
            line.style.bottom = 0;
            line.style.height = 2;
            var image = Image("tab");
            if (image != null)
                line.style.backgroundImage = new StyleBackground(image);
            else
                line.style.backgroundColor = EdgeLight;
            line.style.display = DisplayStyle.None;
            holder.Add(line);
            return holder;
        }

        private void SetTab(int tab)
        {
            _tab = tab;
            for (var i = 0; i < _tabs.Length; i++)
            {
                _pages[i].style.display = i == tab ? DisplayStyle.Flex : DisplayStyle.None;
                _tabs[i].style.color = i == tab ? TitleGold : Faded;
                _tabLines[i].style.display = i == tab ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (_info != null)
            {
                if (tab == HistoryTab)
                {
                    DrawHistory();
                }
                else if (tab == FeedTab)
                {
                    DrawFeed();
                }
            }
        }

        private static ScrollView NewScroll(VisualElement page)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.style.minHeight = 0;
            Box(scroll.style, Inner, Color.clear, 0, 2);
            scroll.style.paddingTop = scroll.style.paddingBottom = 6;
            scroll.style.paddingLeft = scroll.style.paddingRight = 10;
            StyleScroll(scroll);
            page.Add(scroll);
            return scroll;
        }

        // A page's rows are drawn again: the old rows' tooltips are dropped first, so they do not pile up.
        private void Forget(List<VisualElement> targets)
        {
            foreach (var target in targets)
            {
                _tooltip?.Detach(target);
            }

            targets.Clear();
        }

        private void Tip(List<VisualElement> targets, VisualElement target, Func<TooltipContent> content)
        {
            _tooltip?.Attach(target, content);
            targets.Add(target);
        }

        // "세계 평균보다 높음 / 낮음" under the value's caption; none when the average is not known.
        private TooltipContent AverageTip(string caption, double value)
        {
            return WorldAverages.TryGetValue(caption, out var average) ? new TooltipContent { Title = caption, Text = WorldStats.AgainstAverage(value, average) } : null;
        }

        // Overview (design 5-4): left column (about 30%) = big crest, four lines, neighbour crests; right = the trait rows, scrolling.
        private void BuildOverview(Tooltip tooltip)
        {
            _overview = new VisualElement();
            _overview.style.flexDirection = FlexDirection.Row;
            _overview.style.flexGrow = 1;
            _overview.style.flexShrink = 1;
            _overview.style.minHeight = 0;
            _pages[OverviewTab].Add(_overview);

            var left = InnerBox(_overview);
            left.style.width = Length.Percent(30);
            left.style.flexShrink = 0;
            left.style.marginRight = 10;
            _overviewCrest = new VisualElement();
            _overviewCrest.style.alignSelf = Align.Center;
            _overviewCrest.style.marginBottom = 6;
            left.Add(_overviewCrest);
            Divider(left);
            for (var i = 0; i < OverviewLines.Length; i++)
            {
                var key = OverviewLines[i].Key;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 6;
                left.Add(row);
                row.Add(Icon(UiIcons.For(key), 20));
                var caption = Text(row, 13, Faded, FontStyle.Normal);
                caption.text = OverviewLines[i].Caption;
                caption.style.marginLeft = 6;
                caption.style.flexGrow = 1;
                _overviewValues[i] = Text(row, 14, Parchment, FontStyle.Bold);
                tooltip?.Attach(row, () => OverviewTip(key));
            }

            SectionTitle(left, "이웃 나라");
            _overviewNeighbours = new VisualElement();
            _overviewNeighbours.style.flexDirection = FlexDirection.Row;
            _overviewNeighbours.style.flexWrap = Wrap.Wrap;
            left.Add(_overviewNeighbours);

            _traits = new ScrollView(ScrollViewMode.Vertical);
            _traits.style.flexGrow = 1;
            _traits.style.flexShrink = 1;
            _traits.style.minHeight = 0;
            Box(_traits.style, Inner, Color.clear, 0, 2);
            _traits.style.paddingTop = _traits.style.paddingBottom = 6;
            _traits.style.paddingLeft = _traits.style.paddingRight = 10;
            StyleScroll(_traits);
            _overview.Add(_traits);
        }

        // The overview score leaves military out (the top bar's score), the tooltip says so.
        private static TooltipContent OverviewTip(string key)
        {
            var term = TermBook.Term(key);
            return key != "score" ? term : new TooltipContent { Title = term.Title, Text = term.Text, Note = "여기 점수는 군사를 빼고 셉니다." };
        }

        private void DrawOverview(IReadOnlyList<(string Id, string Name, Color32 Colour, Texture2D Flag)> neighbours)
        {
            _overviewCrest.Clear();
            _overviewCrest.Add(Crest(140, false, _flagImage, _colour, _info.Name.Substring(0, 1)));
            _overviewValues[0].text = WorldStats.People(ShownPopulation.Screen.Shown(_info.Population));
            _overviewValues[1].text = _info.Regions + "칸";
            _overviewValues[2].text = _info.Stage;
            _overviewValues[3].text = _info.Score?.ToString() ?? "-";

            _overviewNeighbours.Clear();
            foreach (var next in neighbours)
            {
                var holder = new VisualElement();
                holder.style.alignItems = Align.Center;
                holder.style.marginRight = 8;
                holder.style.marginTop = 4;
                holder.Add(Crest(36, true, next.Flag, next.Colour, next.Name.Substring(0, 1)));
                Text(holder, 12, Parchment, FontStyle.Normal).text = next.Name;
                _overviewNeighbours.Add(holder);
            }

            if (neighbours.Count == 0)
            {
                Text(_overviewNeighbours, 13, Faded, FontStyle.Normal).text = "없음";
            }

            var offset = _traits.scrollOffset;
            Forget(_traitTips);
            _traits.Clear();
            if (_info.Traits.Count == 0)
            {
                Text(_traits, 14, Faded, FontStyle.Normal).text = "아직 성향이 정해지지 않았습니다";
                return;
            }

            foreach (var trait in _info.Traits)
            {
                var row = new VisualElement { name = "trait-row" };
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 6;
                _traits.Add(row);
                row.Add(Icon(UiIcons.For(trait.Key), 20));
                var caption = Text(row, 13, Parchment, FontStyle.Normal);
                caption.text = trait.Caption;
                caption.style.marginLeft = 8;
                caption.style.flexGrow = 1;
                Text(row, 14, Parchment, FontStyle.Bold).text = trait.Value.ToString("F2", CultureInfo.InvariantCulture);
                var trend = Trend(row);
                trend.style.width = 16;
                trend.style.marginLeft = 6;
                SetTrend(trend, WorldStats.Trend(Memory.Previous(_info.Id, trait.Key), trait.Value));
                var (traitCaption, value) = (trait.Caption, trait.Value);
                Tip(_traitTips, row, () => AverageTip(traitCaption, value));
            }

            _traits.scrollOffset = offset;
        }

        // Compare (design 5-5): head with the two crests (the right one opens the list), the list with a name box, the nine lines.
        private void BuildCompare()
        {
            var page = _pages[CompareTab];
            _compareHead = new VisualElement();
            _compareHead.style.flexDirection = FlexDirection.Row;
            _compareHead.style.alignItems = Align.Center;
            _compareHead.style.marginBottom = 8;
            page.Add(_compareHead);

            _compareList = InnerBox(page);
            _compareList.style.marginBottom = 8;
            _compareList.style.display = DisplayStyle.None;
            _compareSearch = new TextField("이름 찾기");
            _compareSearch.labelElement.style.color = Faded;
            _compareSearch.labelElement.style.fontSize = 12;
            var input = _compareSearch.Q<VisualElement>(TextField.textInputUssName);
            input.style.color = Parchment;
            input.style.backgroundColor = BarBack;
            input.style.fontSize = 14;
            _compareSearch.RegisterValueChangedCallback(e => FilterCompareList(e.newValue));
            _compareList.Add(_compareSearch);
            _compareItems = new ScrollView(ScrollViewMode.Vertical);
            _compareItems.style.maxHeight = 180;
            _compareItems.style.marginTop = 6;
            StyleScroll(_compareItems);
            _compareList.Add(_compareItems);

            _compareBody = new VisualElement();
            page.Add(_compareBody);
        }

        /// <summary>Opens the list under the head: every country but the one the window shows (<paramref name="civs"/> sorted as it should show), with the name box emptied.</summary>
        public void ShowCompareList(IReadOnlyList<(string Id, string Name, int Stage, int Score, Color32 Colour, Texture2D Flag)> civs)
        {
            _compareCivs = civs;
            _compareSearch.SetValueWithoutNotify("");
            FilterCompareList("");
            _compareList.style.display = DisplayStyle.Flex;
        }

        /// <summary>Lists only the countries with <paramref name="text"/> in their name (upper or lower case alike).</summary>
        public void FilterCompareList(string text)
        {
            _compareItems.Clear();
            var shown = 0;
            foreach (var civ in _compareCivs)
            {
                if (civ.Id == _info.Id || civ.Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                shown++;
                var id = civ.Id;
                var row = new VisualElement { name = "compare-item" };
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 4;
                RowLine(row);
                row.Add(Crest(28, true, civ.Flag, civ.Colour, civ.Name.Substring(0, 1)));
                var name = Text(row, 14, Parchment, FontStyle.Bold);
                name.name = "compare-item-name";
                name.text = civ.Name;
                name.style.flexGrow = 1;
                name.style.marginLeft = 8;
                Text(row, 13, Faded, FontStyle.Normal).text = DailyTalk.StageName((CivStage)civ.Stage);
                var score = Text(row, 14, TitleGold, FontStyle.Bold);
                score.text = civ.Score.ToString();
                score.style.width = 40;
                score.style.unityTextAlign = TextAnchor.MiddleRight;
                row.RegisterCallback<ClickEvent>(_ =>
                {
                    _compareList.style.display = DisplayStyle.None;
                    CompareChosen?.Invoke(id);
                });
                _compareItems.Add(row);
            }

            if (shown == 0)
            {
                Text(_compareItems, 13, Faded, FontStyle.Normal).text = "찾는 나라가 없습니다";
            }
        }

        /// <summary>Draws the compare tab: the country the window shows (<paramref name="left"/> when given, so its score is worked out like the right one's) against <paramref name="right"/>.
        /// <paramref name="right"/> null = none picked yet, or (<paramref name="fallen"/>) the picked country is gone.</summary>
        public void ShowCompare(CivInfo right, bool fallen, CivInfo left = null)
        {
            left = left ?? _info;
            DrawCompareHead(left, right, fallen);
            _compareBody.Clear();
            if (right == null && !fallen)
            {
                Text(_compareBody, 15, Faded, FontStyle.Normal).text = "오른쪽 나라를 목록에서 고르세요";
                return;
            }

            foreach (var (key, caption) in CompareLines)
            {
                var l = CompareValue(key, left);
                var r = right == null ? null : CompareValue(key, right);
                var scale = key == "population" || key == "regions" ? Math.Max(l ?? 0, r ?? 0) : key == "stage" ? 5 : key == "score" ? 100 : 1;
                var both = l != null && r != null;
                var row = new VisualElement { name = "compare-row" };
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 8;
                _compareBody.Add(row);

                var leftSide = CompareSide(row);
                CompareValueLabel(leftSide, "compare-left", left, key, l, both && l > r, TextAnchor.MiddleRight);
                CompareTrack(leftSide, BarFill, l, scale, Justify.FlexEnd);
                var middle = CompareSide(row);
                middle.style.flexGrow = 0;
                middle.style.flexBasis = 100;
                middle.style.justifyContent = Justify.Center;
                middle.Add(Icon(UiIcons.For(key), 20));
                var name = Text(middle, 13, Parchment, FontStyle.Normal);
                name.text = caption;
                name.style.marginLeft = 4;
                var rightSide = CompareSide(row);
                CompareTrack(rightSide, Rival, r, scale, Justify.FlexStart);
                CompareValueLabel(rightSide, "compare-right", right, key, r, both && r > l, TextAnchor.MiddleLeft);
            }
        }

        // Left crest and name, "VS", and the right slot (crest, name, arrow) that opens the list; drawn again with every compare.
        private void DrawCompareHead(CivInfo left, CivInfo right, bool fallen)
        {
            _compareHead.Clear();
            var leftSlot = CompareSide(_compareHead);
            leftSlot.Add(Crest(48, false, _flagImage, _colour, left.Name.Substring(0, 1)));
            var leftName = Text(leftSlot, 16, TitleGold, FontStyle.Bold);
            leftName.text = left.Name;
            leftName.style.marginLeft = 8;

            Text(_compareHead, 14, Faded, FontStyle.Bold).text = "VS";

            var slot = CompareSide(_compareHead);
            slot.name = "compare-right-slot";
            slot.style.justifyContent = Justify.FlexEnd;
            slot.RegisterCallback<ClickEvent>(_ =>
            {
                if (_compareList.style.display == DisplayStyle.Flex)
                {
                    _compareList.style.display = DisplayStyle.None;
                }
                else
                {
                    CompareListNeeded?.Invoke();
                }
            });
            var picked = right == null ? default : _compareCivs?.FirstOrDefault(c => c.Id == right.Id) ?? default;
            var name = Text(slot, 16, right == null ? Faded : TitleGold, FontStyle.Bold);
            name.text = (right?.Name ?? (fallen ? "멸망함" : "(고르세요)")) + " ▾";
            name.style.marginRight = 8;
            slot.Add(Crest(48, false, picked.Flag, right == null ? BarBack : (Color)picked.Colour, right == null ? "?" : right.Name.Substring(0, 1)));
        }

        // A horizontal slot of the compare tab; the left and right ones grow equally around the middle one.
        private static VisualElement CompareSide(VisualElement parent)
        {
            var side = new VisualElement();
            side.style.flexDirection = FlexDirection.Row;
            side.style.alignItems = Align.Center;
            side.style.flexGrow = 1;
            side.style.flexBasis = 0;
            parent.Add(side);
            return side;
        }

        // The value written beside a bar: gold when it is the bigger of the two, faded otherwise ("-" when the country has none).
        private static void CompareValueLabel(VisualElement side, string name, CivInfo civ, string key, double? value, bool bigger, TextAnchor align)
        {
            var label = Text(side, 14, bigger ? TitleGold : Faded, FontStyle.Bold);
            label.name = name;
            label.text = civ == null ? "-" : CompareText(key, civ, value);
            label.style.width = 80;
            label.style.flexShrink = 0;
            label.style.unityTextAlign = align;
            label.style.marginLeft = label.style.marginRight = 6;
        }

        // The bar of one side, growing from the middle outwards; its length is the value against the scale (the bigger of the two, or 1 / 5 / 100).
        private static void CompareTrack(VisualElement side, Color colour, double? value, double scale, Justify anchor)
        {
            var back = new VisualElement();
            Box(back.style, BarBack, Color.clear, 0, 2);
            back.style.flexGrow = 1;
            back.style.height = 10;
            back.style.flexDirection = FlexDirection.Row;
            back.style.justifyContent = anchor;
            var fill = new VisualElement();
            fill.style.height = 10;
            fill.style.backgroundColor = colour;
            fill.style.width = Length.Percent(value == null || scale <= 0 ? 0f : Mathf.Clamp01((float)(value.Value / scale)) * 100f);
            back.Add(fill);
            side.Add(back);
        }

        private static double? CompareValue(string key, CivInfo civ)
        {
            switch (key)
            {
                case "population": return civ.Population;
                case "regions": return civ.Regions;
                case "stage": return civ.StageIndex;
                case "military": return civ.Military;
                case "legitimacy": return civ.Legitimacy;
                case "literacy": return civ.Literacy;
                case "score": return civ.Score;
                default:
                    foreach (var trait in civ.Traits)
                    {
                        if (trait.Key == key)
                        {
                            return trait.Value;
                        }
                    }

                    return null;
            }
        }

        private static string CompareText(string key, CivInfo civ, double? value)
        {
            if (value == null)
            {
                return "-";
            }

            switch (key)
            {
                case "population": return WorldStats.People(ShownPopulation.Screen.Shown(civ.Population));
                case "regions": return civ.Regions + "칸";
                case "stage": return civ.Stage;
                case "score": return civ.Score.ToString();
                default: return value.Value.ToString("F2", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>The people tab (design 5-9): arch portrait with the country crest, name, title, age, abilities and five family seats.
        /// <paramref name="view"/> null = the frame faded, with a note that people come with the historical people plan.</summary>
        public void ShowRuler(RulerView view)
        {
            _ruler = view;
            var page = _pages[PeopleTab];
            page.Clear();
            if (view == null)
            {
                var note = Text(page, 15, Faded, FontStyle.Normal);
                note.text = RulerNote;
                note.style.marginBottom = 10;
            }

            var frame = new VisualElement();
            frame.style.flexDirection = FlexDirection.Row;
            frame.style.opacity = view == null ? 0.4f : 1f;
            page.Add(frame);

            var portrait = new VisualElement();
            Box(portrait.style, Inner, EdgeLight, 2, 0);
            portrait.style.width = 160;
            portrait.style.height = 220;
            portrait.style.borderTopLeftRadius = portrait.style.borderTopRightRadius = 80;
            portrait.style.alignItems = Align.Center;
            portrait.style.justifyContent = Justify.Center;
            portrait.style.marginRight = 16;
            portrait.style.flexShrink = 0;
            if (_info != null)
            {
                portrait.Add(Crest(96, false, _flagImage, _colour, _info.Name.Substring(0, 1)));
            }

            frame.Add(portrait);

            var side = new VisualElement();
            side.style.flexGrow = 1;
            frame.Add(side);
            Text(side, 28, TitleGold, FontStyle.Bold).text = view?.Name ?? "—";
            Text(side, 15, Parchment, FontStyle.Normal).text = view?.Title ?? "—";
            Text(side, 14, Faded, FontStyle.Normal).text = view == null ? "나이 —" : "나이 " + view.Age + "세";

            SectionTitle(side, "능력");
            var abilities = new VisualElement();
            abilities.style.flexDirection = FlexDirection.Row;
            abilities.style.marginBottom = 10;
            side.Add(abilities);
            foreach (var (key, value) in view?.Abilities ?? FrameAbilities)
            {
                var cell = new VisualElement();
                cell.style.flexDirection = FlexDirection.Row;
                cell.style.alignItems = Align.Center;
                cell.style.marginRight = 16;
                abilities.Add(cell);
                cell.Add(Icon(UiIcons.For(key), 24));
                var number = Text(cell, 16, Parchment, FontStyle.Bold);
                number.text = view == null ? "—" : value.ToString();
                number.style.marginLeft = 4;
            }

            SectionTitle(side, "가족");
            var family = new VisualElement();
            family.style.flexDirection = FlexDirection.Row;
            side.Add(family);
            for (var i = 0; i < FamilySlots; i++)
            {
                var member = view?.Family != null && i < view.Family.Count ? view.Family[i] : default;
                var seat = new VisualElement();
                seat.style.alignItems = Align.Center;
                seat.style.marginRight = 12;
                family.Add(seat);
                var circle = new VisualElement();
                Box(circle.style, BarBack, EdgeLight, 1, 24);
                circle.style.width = circle.style.height = 48;
                seat.Add(circle);
                Text(seat, 12, Parchment, FontStyle.Normal).text = member.Name ?? "";
                Text(seat, 12, Faded, FontStyle.Normal).text = member.Relation ?? "";
            }
        }

        // Land numbers, war and trade partners and the traits, under the headline numbers; the scroll position is kept.
        private void DrawDetails(CivDetailInfo detail)
        {
            if (detail == null || ReferenceEquals(detail, _detailDrawn))
            {
                return;
            }

            _detailDrawn = detail;
            var offset = _details.scrollOffset;
            Forget(_detailTips);
            _details.Clear();

            var land = DetailBox("땅 수치 (인구 가중 평균)");
            foreach (var v in detail.Land)
            {
                var colour = v.Level == CivDetailInfo.Level.High ? EdgeLight : v.Level == CivDetailInfo.Level.Low ? TitleGold : Faded;
                var mark = v.Level == CivDetailInfo.Level.High ? " 높음" : v.Level == CivDetailInfo.Level.Low ? " 낮음" : "";
                var value = Bar(land, v.Caption, colour, out var fill);
                value.text = CivDetailInfo.Number(v.Value) + mark;
                fill.style.width = Length.Percent(Mathf.Clamp01((float)v.Value) * 100f);
                AverageTips(value, fill, v.Caption, v.Value);
            }

            var relations = DetailBox("관계");
            ListLine(relations, "전쟁 중", detail.Wars);
            ListLine(relations, "무역 상대", detail.Trade);

            foreach (var group in detail.Traits)
            {
                var box = DetailBox(group.Title);
                foreach (var row in group.Rows)
                {
                    if (row.Value == null)
                    {
                        ListLine(box, row.Caption, new[] { row.Text });
                        continue;
                    }

                    var value = Bar(box, row.Caption, BarFill, out var fill);
                    value.text = row.Text;
                    fill.style.width = Length.Percent(Mathf.Clamp01((float)row.Value.Value) * 100f);
                    AverageTips(value, fill, row.Caption, row.Value.Value);
                }
            }

            _details.scrollOffset = offset;
        }

        // A detail bar's caption line and its bar both show the world average line.
        private void AverageTips(Label value, VisualElement fill, string caption, double number)
        {
            Tip(_detailTips, value.parent, () => AverageTip(caption, number));
            Tip(_detailTips, fill.parent, () => AverageTip(caption, number));
        }

        private VisualElement DetailBox(string title)
        {
            var box = InnerBox(_details);
            box.style.marginBottom = 8;
            SectionTitle(box, title);
            return box;
        }

        private static void ListLine(VisualElement parent, string caption, IReadOnlyList<string> names)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.marginBottom = 6;
            parent.Add(row);
            Text(row, 12, Faded, FontStyle.Normal).text = caption;
            var value = Text(row, 13, Parchment, FontStyle.Bold);
            value.text = names.Count == 0 ? "없음" : string.Join(", ", names);
            value.style.whiteSpace = WhiteSpace.Normal;
            value.style.flexShrink = 1;
        }

        // A chronicle only ever puts lines in front, and only its newest line takes more events (a folded line): new rows are put
        // on top and that one row's text is updated. Anything else (another country, a reopened window) draws every row again.
        private void DrawHistory()
        {
            var chronicle = _news?.Chronicle;
            var lines = chronicle?.Lines;
            var count = lines?.Count ?? 0;
            var added = count - _historyRows.Count;
            var keep = _historyDrawn && chronicle == _historyOf && added >= 0
                && (_historyRows.Count == 0 ? count == 0 : lines[added] == _historyRows[0].Line);
            if (!keep)
            {
                _historyDrawn = true;
                _historyOf = chronicle;
                foreach (var row in _historyRows)
                {
                    _tooltip?.Detach(row.Label);
                }

                _historyRows.Clear();
                _history.Clear();
                added = count;
                if (count == 0)
                {
                    Text(_history, 14, Faded, FontStyle.Normal).text = "아직 기록이 없습니다";
                    return;
                }
            }
            else if (_historyRows.Count > 0 && _historyRows[0].Line.Events.Count != _historyRows[0].Events)
            {
                var top = _historyRows[0];
                top.Label.text = ChronicleText(top.Line, " · ");
                top.Label.style.color = ThreatColour(top.Line);
                _historyRows[0] = (top.Line, top.Label, top.Line.Events.Count);
            }

            for (var i = added - 1; i >= 0; i--)
            {
                var line = lines[i];
                var label = new Label(ChronicleText(line, " · "));
                label.style.fontSize = 14;
                label.style.color = ThreatColour(line);
                label.style.unityFontStyleAndWeight = FontStyle.Normal;
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.marginBottom = 4;
                RowLine(label);
                _tooltip?.Attach(label, () => HistoryTip(line));
                _history.Insert(0, label);
                _historyRows.Insert(0, (line, label, line.Events.Count));
            }
        }

        // The 1px faint gold line under a history or feed row, with room above it.
        private static void RowLine(VisualElement row)
        {
            row.style.paddingBottom = 4;
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new Color(EdgeLight.r, EdgeLight.g, EdgeLight.b, 0.2f);
        }

        private static string Marker(FeedKind kind)
        {
            switch (kind)
            {
                case FeedKind.Event: return "●";
                case FeedKind.Mood: return "○";
                case FeedKind.Recall: return "◆";
                default: return "·";
            }
        }

        private void DrawFeed()
        {
            var offset = _feed.scrollOffset;
            Forget(_feedTips);
            _feed.Clear();
            var lines = _news?.Feed.Lines;
            if (lines == null || lines.Count == 0)
            {
                Text(_feed, 14, Faded, FontStyle.Normal).text = "아직 들리는 이야기가 없습니다";
                return;
            }

            foreach (var line in lines)
            {
                var captured = line;
                var row = FeedRow(Marker(line.Kind), line.Speaker, line.Text, 0);
                Tip(_feedTips, row, () => FeedTip(captured));
                if (line.Events.Count > 1 && line.Kind == FeedKind.Event)
                {
                    row.RegisterCallback<ClickEvent>(_ => Expand(captured));
                }

                _feed.Add(row);
                if (line == _expanded)
                {
                    var from = Mathf.Max(0, line.Events.Count - MaxExpanded);
                    for (var i = line.Events.Count - 1; i >= from; i--)
                    {
                        var e = line.Events[i];
                        var sentence = _news?.EventSentence(e) ?? line.Text;
                        var single = new FeedLine
                        {
                            Kind = line.Kind,
                            Speaker = line.Speaker,
                            Text = sentence,
                            Events = new List<Earth.Contracts.Causality.CausalEvent> { e },
                            RegionId = e.RegionId ?? line.RegionId,
                        };
                        var child = FeedRow("▸", Narration.Year(e.Time), sentence + (e.RegionId == null ? "" : " (칸 " + e.RegionId + ")"), 24);
                        Tip(_feedTips, child, () => FeedTip(single));
                        _feed.Add(child);
                    }
                }
            }

            _feed.scrollOffset = offset;
        }

        private static VisualElement FeedRow(string marker, string speaker, string text, float indent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginBottom = 5;
            row.style.marginLeft = indent;
            RowLine(row);
            Text(row, 14, TitleGold, FontStyle.Normal).text = marker + " ";
            var who = Text(row, 14, TitleGold, FontStyle.Bold);
            who.text = speaker + "  ";
            who.style.flexShrink = 0;
            var said = Text(row, 14, Parchment, FontStyle.Normal);
            said.text = text;
            said.style.whiteSpace = WhiteSpace.Normal;
            said.style.flexShrink = 1;
            return row;
        }

        // A group opens its events under itself (a second press folds it).
        private void Expand(FeedLine line)
        {
            _expanded = _expanded == line ? null : line;
            DrawFeed();
        }
    }
}
