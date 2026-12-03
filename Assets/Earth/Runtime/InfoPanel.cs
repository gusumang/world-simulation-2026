using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Earth.Contracts.Causality;
using Earth.Chronicle;
using Earth.Contracts.World;
using static Earth.Unity.UiKit;

namespace Earth.Unity
{
    /// <summary>
    /// The country panel on the right (crest, name and form, five icon bars, neighbour crests, news, buttons) and the big
    /// crest card on the left middle of the globe screen (design 5-2, 5-3).
    /// </summary>
    public sealed class InfoPanel
    {
        private const int NewsLines = 3;
        private const float NarrowScreen = 1600f;

        // The five icon bars of the panel: stat key (icon and term) and caption.
        private static readonly (string Key, string Caption)[] Bars =
        {
            ("population", "인구"), ("regions", "영토"), ("military", "군사"), ("literacy", "학문"), ("legitimacy", "안정"),
        };

        private VisualElement _card;
        private VisualElement _crest;
        private Label _name;
        private Label _sub;
        private readonly Label[] _barValues = new Label[Bars.Length];
        private readonly VisualElement[] _barFills = new VisualElement[Bars.Length];
        private VisualElement _neighbours;
        private VisualElement _big;
        private VisualElement _bigCrest;
        private Label _bigName;
        private Label _bigLine;
        private Label _bigOrigin;
        private CivInfo _info;
        private string _crestKey;
        private Button _exit;
        private Button _details;
        private Button _stageDetails;
        private bool _stageMode;
        private bool _stageOwned;
        private VisualElement _news;
        private readonly Label[] _newsLabels = new Label[NewsLines];
        private readonly CausalEvent[] _newsEvents = new CausalEvent[NewsLines];
        private VisualElement _fade;
        private VisualElement _bar;
        private VisualElement _barCrest;
        private Label _barPopulation;
        private Label _barCivs;
        private Label _barEra;
        private Label _barTime;
        private Label _barSpeed;
        private Label _debug;
        private string _barKey;
        private VisualElement _banner;
        private Label _bannerLabel;
        private Label _bannerLine;
        private float _bannerUntil = -1f;
        private bool _bannerPending;
        private bool _shown;
        private const float BannerSeconds = 3f;
        private const int EraStages = 6;
        private const int EraHeight = 76;
        private VisualElement _era;
        private VisualElement _eraFill;
        private VisualElement _eraMarks;
        private (string Id, string Name, int Stage, Color32 Colour, Texture2D Flag)? _eraLeader, _eraLaggard;
        private readonly VisualElement[] _eraDots = new VisualElement[EraStages];
        private bool _eraGlobe = true;
        private bool _eraCovered;

        /// <summary>The "들어가기" button under the panel was pressed.</summary>
        public event System.Action EnterClicked;

        /// <summary>The "상세정보" button was pressed.</summary>
        public event System.Action DetailsClicked;

        /// <summary>A news line was pressed: the last event of that line.</summary>
        public event System.Action<CausalEvent> NewsClicked;

        /// <summary>The "나가기" button of the region view was pressed.</summary>
        public event System.Action ExitClicked;

        /// <summary>The "세계 현황" button of the top bar was pressed.</summary>
        public event System.Action WorldClicked;

        /// <summary>The leader or laggard mark of the era bar was pressed: that country's id.</summary>
        public event Action<string> EraCivClicked;

        /// <summary>A neighbour crest was pressed: that country's id.</summary>
        public event Action<string> NeighbourClicked;

        /// <summary>The one tooltip of the screen; every window attaches to it.</summary>
        public Tooltip Tooltip { get; private set; }

        /// <summary>Last year's trait values, for the "지난 연도 대비" line of the bar tooltips (the owner shares one).</summary>
        public TraitMemory Memory { get; set; } = new TraitMemory();

        /// <summary>The overall score (military left out) of a country, for the era bar tooltips (the owner sets it).</summary>
        public Func<string, int> EraScore { get; set; } = id => 0;

        /// <summary>The named top inputs of an event, for the news line tooltips (the owner sets it).</summary>
        public Func<CausalEvent, IReadOnlyList<string>> CauseInputs { get; set; }

        /// <summary>True when the screen point (pixels, y up) is on the visible panel, the crest card, the top bar or an open tooltip, so the click should not reach the globe.</summary>
        public bool Contains(Vector2 screenPosition)
        {
            var point = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            return (_card.resolvedStyle.display != DisplayStyle.None && _card.worldBound.Contains(point))
                || (_big.resolvedStyle.display != DisplayStyle.None && _big.worldBound.Contains(point))
                || (_era.resolvedStyle.display != DisplayStyle.None && _era.worldBound.Contains(point))
                || _bar.worldBound.Contains(point) || Tooltip.Contains(point);
        }

        public void Build(GameObject host)
        {
            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            // Unity's default runtime theme: scroll views, buttons and the document root take their base layout from it.
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("UI/EarthRuntimeTheme");
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = settings;

            var root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;

            // Without a theme style sheet the document root has no size of its own (height 0), so percent sizes and
            // bottom/right anchors inside it collapse: make it cover the whole screen.
            root.style.position = Position.Absolute;
            root.style.left = root.style.top = root.style.right = root.style.bottom = 0;
            SetFont(root);

            _card = new VisualElement();
            Panel(_card);
            var s = _card.style;
            s.position = Position.Absolute;
            s.right = 20;
            s.top = 64;
            s.width = 300;
            s.paddingTop = s.paddingBottom = 14;
            s.paddingLeft = s.paddingRight = 14;
            s.display = DisplayStyle.None;
            root.Add(_card);

            Tooltip = new Tooltip(root);
            BuildHeader();
            BuildBars();
            BuildNeighbours();

            BuildNews();

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.marginTop = 12;
            _card.Add(buttons);
            var enter = GoldButton("들어가기", () => EnterClicked?.Invoke());
            enter.style.flexGrow = 1;
            enter.style.marginRight = 6;
            buttons.Add(enter);
            _details = GoldButton("상세정보", () => DetailsClicked?.Invoke());
            _details.style.flexGrow = 1;
            buttons.Add(_details);

            BuildCrestCard(root);
            BuildTopBar(root);
            BuildBanner(root);
            BuildEraBar(root);

            _fade = new VisualElement { pickingMode = PickingMode.Ignore };
            _fade.style.position = Position.Absolute;
            _fade.style.left = _fade.style.top = _fade.style.right = _fade.style.bottom = 0;
            _fade.style.backgroundColor = Color.white;
            _fade.style.opacity = 0f;
            root.Add(_fade);

            _exit = GoldButton("← 나가기", () => ExitClicked?.Invoke());
            _exit.style.position = Position.Absolute;
            _exit.style.left = 12;
            _exit.style.top = 60;
            _exit.style.display = DisplayStyle.None;
            root.Add(_exit);

            _stageDetails = GoldButton("상세정보", () => DetailsClicked?.Invoke());
            _stageDetails.style.position = Position.Absolute;
            _stageDetails.style.left = 150;
            _stageDetails.style.top = 60;
            _stageDetails.style.display = DisplayStyle.None;
            root.Add(_stageDetails);
            Root = root;
        }

        /// <summary>Test hook: the country panel on the right.</summary>
        public VisualElement PanelElement => _card;

        /// <summary>Test hook: the era bar at the bottom.</summary>
        public VisualElement EraBarElement => _era;

        /// <summary>Test hook: the big crest card on the left.</summary>
        public VisualElement CrestCardElement => _big;

        // The big crest card (design 5-2): crest, name in serif 28, "form · stage", the origin line. Left middle of the screen.
        private void BuildCrestCard(VisualElement root)
        {
            _big = new VisualElement { name = "crest-card" };
            Panel(_big);
            var s = _big.style;
            s.position = Position.Absolute;
            s.left = 20;
            s.top = Length.Percent(50);
            s.translate = new Translate(0, Length.Percent(-50));
            s.width = 240;
            s.alignItems = Align.Center;
            s.paddingTop = s.paddingBottom = 16;
            s.paddingLeft = s.paddingRight = 14;
            s.display = DisplayStyle.None;
            root.Add(_big);

            _bigCrest = new VisualElement();
            _bigCrest.style.marginBottom = 10;
            _big.Add(_bigCrest);
            _bigName = Text(_big, 28, TitleGold, FontStyle.Bold);
            _bigLine = Text(_big, 15, Parchment, FontStyle.Normal);
            _bigOrigin = Text(_big, 13, Faded, FontStyle.Normal);
            foreach (var label in new[] { _bigName, _bigLine, _bigOrigin })
            {
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
            }
        }

        /// <summary>Test hook: the top bar across the screen.</summary>
        public VisualElement TopBarElement => _bar;

        /// <summary>Test hook: the centred era banner.</summary>
        public VisualElement BannerElement => _banner;

        /// <summary>Test hook: the white cover.</summary>
        public VisualElement FadeElement => _fade;

        // The top bar (design 5-1): crest and three world numbers on the left, time, speed and the world button on the right,
        // the small debug line under its right end. Only the button takes clicks.
        private void BuildTopBar(VisualElement root)
        {
            _bar = new VisualElement { name = "top-bar" };
            var s = _bar.style;
            s.position = Position.Absolute;
            s.left = s.right = s.top = 0;
            s.height = 40;
            s.flexDirection = FlexDirection.Row;
            s.alignItems = Align.Center;
            s.paddingLeft = s.paddingRight = 12;
            s.backgroundColor = PanelColour;
            s.borderBottomWidth = 1;
            s.borderBottomColor = EdgeLight;
            root.Add(_bar);

            _barCrest = new VisualElement();
            _barCrest.style.marginRight = 14;
            _bar.Add(_barCrest);
            SetTopCrest(null, default, null);
            _barPopulation = Number("population", "world", "top-population");
            _barCivs = Number("civs", "civs", "top-civs");
            _barEra = Number("stage", "stage", "top-era");

            var gap = new VisualElement();
            gap.style.flexGrow = 1;
            _bar.Add(gap);
            _barTime = Text(_bar, 14, Parchment, FontStyle.Normal);
            _barTime.name = "top-time";
            _barTime.style.marginRight = 16;
            _barSpeed = Text(_bar, 14, TitleGold, FontStyle.Bold);
            _barSpeed.name = "top-speed";
            _barSpeed.style.marginRight = 16;
            var world = GoldButton("세계 현황", () => WorldClicked?.Invoke());
            world.style.fontSize = 13;
            world.style.paddingTop = world.style.paddingBottom = 3;
            world.style.paddingLeft = world.style.paddingRight = 10;
            _bar.Add(world);

            _debug = Text(_bar, 12, Faded, FontStyle.Normal);
            _debug.name = "top-debug";
            _debug.style.position = Position.Absolute;
            _debug.style.top = Length.Percent(100);
            _debug.style.right = 12;
            _debug.style.marginTop = 2;
            _debug.style.display = DisplayStyle.Flex;
            Ignore(_bar);
        }

        // Icon and number, with the term's tooltip on both.
        private Label Number(string icon, string term, string name)
        {
            var group = new VisualElement();
            group.style.flexDirection = FlexDirection.Row;
            group.style.alignItems = Align.Center;
            group.style.marginRight = 18;
            _bar.Add(group);
            group.Add(Icon(UiIcons.For(icon), 20));
            var label = Text(group, 14, Parchment, FontStyle.Bold);
            label.name = name;
            label.style.marginLeft = 6;
            Tooltip.Attach(group, () => TermBook.Term(term));
            return label;
        }

        // Makes the tree click-through, buttons (and what is inside them) left alone.
        private static void Ignore(VisualElement e)
        {
            if (e is Button)
                return;
            e.pickingMode = PickingMode.Ignore;
            foreach (var child in e.Children())
                Ignore(child);
        }

        private void BuildBanner(VisualElement root)
        {
            _banner = new VisualElement { pickingMode = PickingMode.Ignore };
            _banner.style.position = Position.Absolute;
            _banner.style.left = _banner.style.right = 0;
            _banner.style.top = Length.Percent(50);
            _banner.style.alignItems = Align.Center;
            _banner.style.display = DisplayStyle.None;
            // The ornate plate (banner.png cut from the reference: dragon ends fixed, the opaque plate stretching sideways; it
            // keeps the picture's height so the ends never stretch). Gold lines and a content-sized plate when it is missing.
            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.style.alignItems = Align.Center;
            plate.style.justifyContent = Justify.Center;
            var image = Image("banner");
            if (image != null)
            {
                _banner.style.marginTop = -image.height / 4f;
                plate.style.height = image.height / 2f;
                plate.style.width = Length.Percent(60);
                plate.style.minWidth = image.width / 2f + 16;
                // Text stays on the plate: past the dragon ends (sides) and inside the gold lines (top 53, bottom 40 at half scale).
                plate.style.paddingLeft = plate.style.paddingRight = 142;
                plate.style.paddingTop = 54;
                plate.style.paddingBottom = 40;
            }
            else
            {
                _banner.style.marginTop = -60;
                plate.style.paddingLeft = plate.style.paddingRight = 72;
                plate.style.paddingTop = 14;
                plate.style.paddingBottom = 22;
            }
            _banner.Add(plate);
            Frame(plate, "banner");
            var shadow = new TextShadow { color = new Color(0f, 0f, 0f, 0.9f), offset = new Vector2(2, 3), blurRadius = 4 };
            _bannerLabel = Text(plate, 52, TitleGold, FontStyle.Bold);
            _bannerLabel.pickingMode = PickingMode.Ignore;
            _bannerLabel.style.textShadow = shadow;
            _bannerLabel.style.unityTextOutlineWidth = 1f;
            _bannerLabel.style.unityTextOutlineColor = new Color(0.1f, 0.06f, 0.02f, 1f);
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.width = 240;
            plate.Add(line);
            Divider(line);
            _bannerLine = Text(plate, 17, Parchment, FontStyle.Normal);
            _bannerLine.pickingMode = PickingMode.Ignore;
            _bannerLine.style.textShadow = shadow;
            root.Add(_banner);
        }

        /// <summary>The top bar texts; the same five texts as last time are skipped.</summary>
        public void SetTopBar(string population, string civs, string era, string time, string speed)
        {
            var key = population + "\n" + civs + "\n" + era + "\n" + time + "\n" + speed;
            if (key == _barKey)
                return;
            _barKey = key;
            _barPopulation.text = population;
            _barCivs.text = civs;
            _barEra.text = era;
            _barTime.text = time;
            _barSpeed.text = speed;
        }

        /// <summary>The small crest at the left end of the top bar; <paramref name="letter"/> null = the globe icon (no country chosen).</summary>
        public void SetTopCrest(Texture2D flag, Color colour, string letter)
        {
            _barCrest.Clear();
            _barCrest.Add(letter == null ? Icon(UiIcons.For("world"), 28) : Crest(28, false, flag, colour, letter));
            Ignore(_barCrest);
        }

        /// <summary>The measurement line under the top bar (tick count, ms per tick, tick band).</summary>
        public void SetDebug(string line)
        {
            _debug.text = line;
        }

        /// <summary>F3: shows or hides the measurement line.</summary>
        public void ToggleDebug()
        {
            _debug.style.display = _debug.style.display.value == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Shows the era banner (big <paramref name="text"/>, <paramref name="line"/> under the divider) for BannerSeconds (counted from the next <see cref="Tick"/>).</summary>
        public void ShowBanner(string text, string line = "")
        {
            _bannerLabel.text = text;
            _bannerLine.text = line;
            _bannerPending = true;
            _banner.style.display = DisplayStyle.Flex;
        }

        /// <summary>Hides the banner at once.</summary>
        public void HideBanner()
        {
            _bannerPending = false;
            _bannerUntil = -1f;
            _banner.style.display = DisplayStyle.None;
        }

        /// <summary>Per frame: starts the banner timer on the first tick after <see cref="ShowBanner"/> and hides it when over.</summary>
        public void Tick(float now)
        {
            if (_bannerPending)
            {
                _bannerPending = false;
                _bannerUntil = now + BannerSeconds;
            }
            if (_bannerUntil >= 0f && now >= _bannerUntil)
                HideBanner();
        }

        /// <summary>The UI root, for screens that live beside the panel (the detail window).</summary>
        public VisualElement Root { get; private set; }

        /// <summary>White cover over the whole screen for the switch between globe and region stage; 0 = none.</summary>
        public void SetFade(float alpha)
        {
            _fade.style.opacity = alpha;
        }

        /// <summary>The panel and the crest card show only on the globe, the exit button only in the region view (not while flying).</summary>
        public void SetMode(DiveState mode)
        {
            _card.style.display = mode == DiveState.Globe && _shown ? DisplayStyle.Flex : DisplayStyle.None;
            _big.style.display = mode == DiveState.Globe && _shown && _info != null ? DisplayStyle.Flex : DisplayStyle.None;
            _exit.style.display = mode == DiveState.Region ? DisplayStyle.Flex : DisplayStyle.None;
            _eraGlobe = mode == DiveState.Globe;
            UpdateEraBar();
            _stageMode = mode == DiveState.Region;
            UpdateStageDetails();
        }

        /// <summary>Inside a country: the "상세정보" button shows only while the entered cell has an owner.</summary>
        public void SetStageOwned(bool owned)
        {
            _stageOwned = owned;
            UpdateStageDetails();
        }

        /// <summary>The era bar hides while another window (the world status window) covers the globe.</summary>
        public void SetEraBarCovered(bool covered)
        {
            _eraCovered = covered;
            UpdateEraBar();
        }

        private void UpdateEraBar()
        {
            _era.style.display = _eraGlobe && !_eraCovered ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Design 5-7: bottom middle, 60% wide; a six-step track with the stages up to the world's top one in gold
        // and, in a row inside the frame under it, the leader and laggard marks centred under their stage.
        private void BuildEraBar(VisualElement root)
        {
            _era = new VisualElement { name = "era-bar" };
            Panel(_era);
            var s = _era.style;
            s.position = Position.Absolute;
            s.bottom = 12;
            s.left = Length.Percent(20);
            s.width = Length.Percent(60);
            s.height = EraHeight;
            s.display = DisplayStyle.None;
            root.Add(_era);

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.position = Position.Absolute;
            track.style.left = track.style.right = 24;
            track.style.top = 8;
            track.style.height = 28;
            _era.Add(track);

            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.left = line.style.right = 0;
            line.style.top = 4;
            line.style.height = 2;
            line.style.backgroundColor = BarBack;
            track.Add(line);
            _eraFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _eraFill.style.position = Position.Absolute;
            _eraFill.style.left = 0;
            _eraFill.style.top = 4;
            _eraFill.style.height = 2;
            _eraFill.style.backgroundColor = BarFill;
            track.Add(_eraFill);

            for (var i = 0; i < EraStages; i++)
            {
                var tick = new VisualElement { name = "era-tick", pickingMode = PickingMode.Ignore };
                tick.style.position = Position.Absolute;
                tick.style.left = Length.Percent((i + 0.5f) / EraStages * 100f);
                tick.style.width = 80;
                tick.style.marginLeft = -40;
                tick.style.alignItems = Align.Center;
                _eraDots[i] = new VisualElement { pickingMode = PickingMode.Ignore };
                _eraDots[i].style.width = _eraDots[i].style.height = 10;
                tick.Add(_eraDots[i]);
                var name = Text(tick, 12, Faded, FontStyle.Normal);
                name.text = DailyTalk.StageName((CivStage)i);
                name.pickingMode = PickingMode.Ignore;
                track.Add(tick);
            }

            _eraMarks = new VisualElement { name = "era-marks", pickingMode = PickingMode.Ignore };
            _eraMarks.style.position = Position.Absolute;
            _eraMarks.style.left = _eraMarks.style.right = 24;
            _eraMarks.style.top = 44;
            _eraMarks.style.height = 24;
            _eraMarks.RegisterCallback<GeometryChangedEvent>(_ => PlaceEraGroups());
            _era.Add(_eraMarks);
            SetEraBar(-1, null, null);
        }

        /// <summary>The era bar: stages up to <paramref name="topStage"/> in gold (-1 = none), the most advanced and the most behind country under their stage (one mark when they are the same country).</summary>
        public void SetEraBar(int topStage, (string Id, string Name, int Stage, Color32 Colour, Texture2D Flag)? leader, (string Id, string Name, int Stage, Color32 Colour, Texture2D Flag)? laggard)
        {
            _eraFill.style.width = Length.Percent(topStage < 0 ? 0f : (topStage + 0.5f) / EraStages * 100f);
            for (var i = 0; i < EraStages; i++)
                Box(_eraDots[i].style, i <= topStage ? TitleGold : BarBack, i <= topStage ? EdgeLight : EdgeDark, 1, 5);

            // The marks are rebuilt only when what they show changed, so they stay under the pointer for a click or the tooltip.
            if (leader.Equals(_eraLeader) && laggard.Equals(_eraLaggard))
                return;
            _eraLeader = leader;
            _eraLaggard = laggard;
            foreach (var mark in _eraMarks.Query<VisualElement>("era-mark").ToList())
                Tooltip.Detach(mark);
            _eraMarks.Clear();
            var both = leader != null && laggard != null && laggard.Value.Id != leader.Value.Id;
            if (leader != null)
                AddEraMark("가장 앞선: ", leader.Value);
            if (laggard != null && (leader == null || both))
                AddEraMark("가장 뒤처진: ", laggard.Value);
        }

        /// <summary>The left edge (px) of a mark group <paramref name="width"/> wide, centred under stage <paramref name="stage"/>'s tick on a row <paramref name="rowWidth"/> wide and kept inside it.</summary>
        public static float EraMarkLeft(int stage, float width, float rowWidth)
        {
            return Mathf.Max(0, Mathf.Min((stage + 0.5f) / EraStages * rowWidth - width / 2, rowWidth - width));
        }

        private void PlaceEraGroups()
        {
            foreach (var group in _eraMarks.Children())
            {
                var left = EraMarkLeft((int)group.userData, group.layout.width, _eraMarks.layout.width);
                if (!float.IsNaN(left) && Mathf.Abs(group.layout.x - left) > 0.5f)
                    group.style.left = left;
            }
        }

        // One group per stage: a mark joins the group of its stage (side by side when both countries share it).
        private void AddEraMark(string caption, (string Id, string Name, int Stage, Color32 Colour, Texture2D Flag) civ)
        {
            var group = _eraMarks.Children().FirstOrDefault(g => (int)g.userData == civ.Stage);
            if (group == null)
            {
                group = new VisualElement { name = "era-group", userData = civ.Stage, pickingMode = PickingMode.Ignore };
                group.style.position = Position.Absolute;
                group.style.top = group.style.bottom = 0;
                group.style.left = Length.Percent((civ.Stage + 0.5f) / EraStages * 100f);
                group.style.flexDirection = FlexDirection.Row;
                group.style.alignItems = Align.Center;
                group.RegisterCallback<GeometryChangedEvent>(_ => PlaceEraGroups());
                _eraMarks.Add(group);
            }

            var mark = new VisualElement { name = "era-mark" };
            if (group.childCount > 0)
                mark.style.marginLeft = 16;
            mark.style.flexDirection = FlexDirection.Row;
            mark.style.alignItems = Align.Center;
            var crest = Crest(18, false, civ.Flag, civ.Colour, civ.Name.Substring(0, 1));
            Ignore(crest);
            mark.Add(crest);
            var label = Text(mark, 12, Parchment, FontStyle.Normal);
            label.text = caption + civ.Name;
            label.style.marginLeft = 4;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.pickingMode = PickingMode.Ignore;
            var id = civ.Id;
            mark.RegisterCallback<ClickEvent>(_ => EraCivClicked?.Invoke(id));
            group.Add(mark);
            Tooltip.Attach(mark, () => new TooltipContent
            {
                Title = civ.Name,
                Text = DailyTalk.StageName((CivStage)civ.Stage) + " 단계 · 종합 점수 " + EraScore(id),
                Note = "군사 제외",
            });
        }

        private void UpdateStageDetails()
        {
            _stageDetails.style.display = _stageMode && _stageOwned ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Shows a country; <paramref name="info"/> null = free land (no crest card). Crests and neighbours are rebuilt only when they changed.</summary>
        public void Show(CivInfo info, Color32 colour, Texture2D flag, string regionId, IReadOnlyList<(string Id, string Name, Color32 Colour, Texture2D Flag)> neighbours)
        {
            _shown = true;
            _info = info;
            _card.style.display = DisplayStyle.Flex;
            _big.style.display = _news.style.display = _details.style.display = info == null ? DisplayStyle.None : DisplayStyle.Flex;
            var bigSize = Screen.width < NarrowScreen ? 112 : 160;
            var key = info == null ? "\n" + regionId
                : info.Id + "\n" + (flag == null ? 0 : flag.GetInstanceID()) + "\n" + colour + "\n" + bigSize + "\n" + string.Join(",", neighbours.Select(n => n.Id));
            if (key != _crestKey)
            {
                _crestKey = key;
                DrawCrests(info, colour, flag, bigSize, neighbours);
            }

            if (info == null)
            {
                _name.text = "주인 없음";
                _sub.text = "칸 " + regionId;
                _sub.style.display = DisplayStyle.Flex;
                for (var i = 0; i < Bars.Length; i++)
                {
                    SetBar(i, "-", 0);
                }

                return;
            }

            _name.text = _bigName.text = info.Name;
            _sub.text = info.Form;
            _sub.style.display = info.Form == "" ? DisplayStyle.None : DisplayStyle.Flex;
            _bigLine.text = info.Form == "" ? info.Stage : info.Form + " · " + info.Stage;
            _bigOrigin.text = info.Origin ?? "";
            _bigOrigin.style.display = info.Origin == null ? DisplayStyle.None : DisplayStyle.Flex;
            SetBar(0, ShownPopulation.Screen.Shown(info.Population).ToString("N0"), Mathf.Max(0.03f, info.PopulationShare));
            SetBar(1, info.Regions + "칸", Mathf.Max(0.03f, info.RegionsShare));
            SetRatio(2, info.Military);
            SetRatio(3, info.Literacy);
            SetRatio(4, info.Legitimacy);
        }

        public void Hide()
        {
            _shown = false;
            _card.style.display = DisplayStyle.None;
            _big.style.display = DisplayStyle.None;
        }

        private void SetBar(int index, string value, float share)
        {
            _barValues[index].text = value;
            _barFills[index].style.width = Length.Percent(share * 100f);
        }

        // A 0..1 value as a percent; "-" while the civ's traits are not set.
        private void SetRatio(int index, double? value)
        {
            SetBar(index, value == null ? "-" : Math.Round(value.Value * 100) + "%", (float)(value ?? 0));
        }

        // The header crest (72), the big card crest and the round neighbour crests (the old crests' tooltips are dropped).
        private void DrawCrests(CivInfo info, Color32 colour, Texture2D flag, int bigSize, IReadOnlyList<(string Id, string Name, Color32 Colour, Texture2D Flag)> neighbours)
        {
            _crest.Clear();
            _bigCrest.Clear();
            foreach (var old in _neighbours.Children())
            {
                Tooltip.Detach(old);
            }

            _neighbours.Clear();
            if (info == null)
            {
                _crest.Add(Crest(72, false, null, BarBack, "?"));
                return;
            }

            var letter = info.Name.Substring(0, 1);
            _crest.Add(Crest(72, false, flag, colour, letter));
            _bigCrest.Add(Crest(bigSize, false, flag, colour, letter));
            foreach (var next in neighbours)
            {
                var crest = Crest(40, true, next.Flag, next.Colour, next.Name.Substring(0, 1));
                crest.name = "neighbour";
                crest.style.marginRight = 10;
                var id = next.Id;
                var name = next.Name;
                crest.RegisterCallback<ClickEvent>(_ => NeighbourClicked?.Invoke(id));
                _neighbours.Add(crest);
                Tooltip.Attach(crest, () => new TooltipContent { Title = name });
            }

            if (neighbours.Count == 0)
            {
                Text(_neighbours, 13, Faded, FontStyle.Normal).text = "없음";
            }
        }

        // Header (design 5-3): crest 72, name in serif 24, the political form. The ruler line stays out until people are linked.
        private void BuildHeader()
        {
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.marginBottom = 12;
            _card.Add(header);

            _crest = new VisualElement();
            _crest.style.marginRight = 12;
            header.Add(_crest);

            var titles = new VisualElement();
            titles.style.flexGrow = 1;
            titles.style.flexShrink = 1;
            header.Add(titles);
            _name = Text(titles, 24, TitleGold, FontStyle.Bold);
            _name.style.whiteSpace = WhiteSpace.Normal;
            _sub = Text(titles, 13, Faded, FontStyle.Normal);
            _sub.style.whiteSpace = WhiteSpace.Normal;
        }

        // "수치": five icon bars; each row's tooltip is the term and the change since last year.
        private void BuildBars()
        {
            SectionTitle(_card, "수치");
            var box = InnerBox(_card);
            box.style.marginTop = 4;
            box.style.marginBottom = 8;
            for (var i = 0; i < Bars.Length; i++)
            {
                var key = Bars[i].Key;
                _barValues[i] = IconBar(box, key, Bars[i].Caption, out _barFills[i]);
                Tooltip.Attach(_barValues[i].parent, () => BarTip(key));
            }
        }

        private TooltipContent BarTip(string key)
        {
            var term = TermBook.Term(key);
            var tip = new TooltipContent { Title = term.Title, Text = term.Text };
            var change = Change(key);
            if (change != null)
            {
                tip.Lines = new[] { (change.Value, "지난 연도 대비") };
            }

            return tip;
        }

        // Now minus last year's value of a bar (military = mobilization x professionalism); null without a last year or a value.
        private double? Change(string key)
        {
            if (_info == null)
            {
                return null;
            }

            switch (key)
            {
                case "military":
                    return _info.Military - Memory.Previous(_info.Id, "mobilization") * Memory.Previous(_info.Id, "professionalism");
                case "literacy":
                    return _info.Literacy - Memory.Previous(_info.Id, key);
                case "legitimacy":
                    return _info.Legitimacy - Memory.Previous(_info.Id, key);
                default:
                    return null;
            }
        }

        private void BuildNews()
        {
            _news = new VisualElement();
            _news.style.marginTop = 8;
            _card.Add(_news);
            SectionTitle(_news, "최근 소식");
            var newsRows = new VisualElement();
            newsRows.style.marginTop = 4;
            _news.Add(newsRows);
            for (var i = 0; i < NewsLines; i++)
            {
                var index = i;
                var label = Text(newsRows, 13, Parchment, FontStyle.Normal);
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.marginBottom = 3;
                label.RegisterCallback<ClickEvent>(_ =>
                {
                    if (_newsEvents[index] != null)
                    {
                        NewsClicked?.Invoke(_newsEvents[index]);
                    }
                });
                Tooltip.Attach(label, () => NewsTip(index));
                _newsLabels[i] = label;
            }
        }

        // The cause contributions of the line's event (named like the cause window does); none for an empty line.
        private TooltipContent NewsTip(int index)
        {
            var e = _newsEvents[index];
            if (e == null)
            {
                return null;
            }

            var inputs = CauseInputs(e);
            return new TooltipContent { Title = "원인 기여", Text = inputs.Count == 0 ? "기록된 원인 기여가 없습니다" : string.Join(" · ", inputs) };
        }

        /// <summary>The newest three lines of the country's chronicle ("기원전 218년 카르타고에 전쟁을 선포"); none = a note.</summary>
        public void ShowNews(IReadOnlyList<ChronicleLine> newestFirst)
        {
            for (var i = 0; i < NewsLines; i++)
            {
                var label = _newsLabels[i];
                if (i < newestFirst.Count)
                {
                    var line = newestFirst[i];
                    label.text = ChronicleText(line, " ");
                    label.style.color = ThreatColour(line);
                    _newsEvents[i] = line.Events.Count == 0 ? null : line.Events[line.Events.Count - 1];
                }
                else
                {
                    label.text = i == 0 ? "아직 기록이 없습니다" : "";
                    label.style.color = Faded;
                    _newsEvents[i] = null;
                }
            }
        }

        // "이웃 나라": up to four round crests (DrawCrests), the name in their tooltip.
        private void BuildNeighbours()
        {
            SectionTitle(_card, "이웃 나라");
            _neighbours = new VisualElement();
            _neighbours.style.flexDirection = FlexDirection.Row;
            _neighbours.style.flexWrap = Wrap.Wrap;
            _neighbours.style.marginTop = 6;
            _card.Add(_neighbours);
        }
    }
}
