using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.Render;
using Earth.Contracts.World;
using Earth.Core.Wars;
using Earth.Chronicle;
using Earth.Geo;
using Earth.Stage;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Earth.Unity
{
    /// <summary>
    /// The only object in the Globe scene: builds the simulation host, the globe and the camera, runs the simulation
    /// and shows temporary on-screen text. Space = pause/play, 1/2/3 = 2 ticks a second / 20 / as many as fit.
    /// On a region stage the world waits: the held cell runs on the stage clock (<see cref="StageClock"/>, 1/2/3 =
    /// 1 / 10 / 60 game minutes a real second), one sotick per game hour.
    /// </summary>
    public sealed class GlobeBootstrap : MonoBehaviour
    {
        private const double FrameBudgetMs = 8;
        private const float PanelRefreshSeconds = 0.25f;
        private const float DetailRefreshSeconds = 1f;
        private static readonly float[] TicksPerSecond = { 2f, 20f, float.PositiveInfinity };
        private static readonly string[] SpeedNames = { "2틱/초", "20틱/초", "무제한" };

        public long seed = 1;

        [Tooltip("확인·테스트용. 0보다 크면 틱 하나가 이만큼의 년(예: 10). 0이면 실제 시뮬레이션의 하루 틱 표.")]
        public double testTickYears;

        private CellMap _cells;
        private CivNames _civNames;
        private TraitNames _traitNames;
        private CivDetailInfo _detail;
        private string _detailCiv;
        private float _detailAt;
        private CivFlags _flags;
        private GlobeView _globe;
        private Camera _camera;
        private bool _playing = true;

        // The details window pauses the game while it is open; true = it was running when the window paused it.
        private bool _pausedByWindow;
        private bool _resumeAfterWindow;
        private int _speed = 1;
        private float _ticksDue;
        private double _stageYears;
        private string _selected;
        private InfoPanel _panel;
        private CountryNews _news;
        private Func<FeedSituation> _situationOf;
        private CountryWindow _window;
        private CauseWindow _cause;
        private WorldWindow _world;
        private ScenarioWindow _scenario;
        private OrbitCamera _orbit;
        private StageCulture _culture;
        private string _windowCiv;
        private string _compareRight;
        private double _feedSeconds;
        private Action _askScenario;
        private float _nextWindowRefresh;
        private bool _panelOpen;
        private float _nextPanelRefresh;
        private string _shownOwner;
        private Texture2D _shownFlag;
        private bool _highlightStale = true;
        private WorldAdjacency _adjacency;
        private RegionDive _dive;
        private RegionView _view;
        private int _topStage = -1;
        private string _hudKey;
        private double _hudYears;
        private int _hudYear;
        private int _hudSpeed;
        private long _hudTicks;
        private int _hudTenth;
        private string _hudBand;

        // World numbers of the last world year the screen saw (design 7-1: worked out only when the year changes, without
        // CivDetail, military left out). The era bar reads the same leader.
        private int _statsYear = int.MinValue;
        private IReadOnlyList<(string Id, int Score)> _scores = new List<(string, int)>();

        // The world year of the details window's world averages.
        private int _averagesYear = int.MinValue;

        // Last year's trait values of the countries on screen (panel and details window), for the arrows and tooltips.
        private readonly TraitMemory _memory = new TraitMemory();

        // Total population per world year seen by the screen (design 7-3); filled whenever the year changes, the world window only reads it.
        private readonly PopulationLog _populationLog = new PopulationLog();
        private (string Leader, string Laggard) _leaders;
        private string _barPopulation = "";
        private string _barCivs = "";
        private string _barEra = "";

        public SimHost Host { get; private set; }

        public void Build()
        {
            _cells = EarthData.LoadCells();
            _civNames = EarthData.LoadCivNames();
            _traitNames = EarthData.LoadTraitNames();
            _flags = EarthData.LoadFlags();
            var rail = EarthData.LoadRail();
            Host = new SimHost(_cells, EarthData.LoadAdjacencyJson(), rail, seed, testTickYears);
            var (templates, residents, chronicleNames) = EarthData.LoadChronicle(_civNames, rail);
            _news = new CountryNews(templates, residents, chronicleNames, seed);
            _situationOf = WindowSituation;

            _globe = new GameObject("Globe").AddComponent<GlobeView>();
            _adjacency = WorldAdjacency.FromJson(EarthData.LoadAdjacencyJson(), "adjacency.json");
            var biomes = EarthData.LoadBiomes();
            _globe.Build(_cells, biomes, _adjacency);
            _globe.Apply(Host.View);

            _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.fieldOfView = 40f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color32(0x0B, 0x10, 0x20, 255);
            _camera.nearClipPlane = 0.005f; // the region view looks at the slab from 0.35
            _camera.farClipPlane = 200f;
            var orbit = _camera.gameObject.AddComponent<OrbitCamera>();
            orbit.SetView(30, 20, 3f);
            orbit.Clicked += Select;
            _orbit = orbit;

            _panel = new InfoPanel();
            _panel.Build(gameObject);
            _panel.Memory = _memory;
            _panel.CauseInputs = e => CauseWindow.InputTexts(e, templates);
            _panel.NeighbourClicked += SelectCiv;
            _panel.EraCivClicked += SelectCiv;
            _panel.EraScore = id => _scores.FirstOrDefault(s => s.Id == id).Score;
            _window = new CountryWindow();
            _window.Build(_panel.Root, _panel.Tooltip);
            _window.Memory = _memory;
            _window.Closed += OnWindowClosed;
            _window.InfoSelected += OnInfoSelected;
            _window.CompareListNeeded += OnCompareListNeeded;
            _window.CompareChosen += OnCompareChosen;
            _window.CompareSelected += OnCompareSelected;
            _cause = new CauseWindow(templates, chronicleNames, () => Host.View);
            _cause.Build(_panel.Root);
            _cause.RegionRequested += LookAtRegion;
            _cause.CivClicked += SelectCivOfCause;
            _cause.Closed += OnCauseClosed;
            _world = new WorldWindow();
            _world.Build(_panel.Root, _panel.Tooltip);
            _world.CivClicked += SelectCiv;
            _panel.WorldClicked += OpenWorld;
            _scenario = new ScenarioWindow();
            _scenario.Build(_panel.Root);
            Host.AskAbout.UnionWith(_scenario.EventIds);
            var eventNames = rail.Events.ToDictionary(e => e.Id, e => e.NameKo);
            _askScenario = () => _scenario.Open(Host.Waiting, eventNames[Host.Waiting], Host.Answer);
            _window.FeedTip = _cause.Tip;
            _window.HistoryTip = line => line.Events.Count == 0 ? null : _cause.Tip(line.Events[line.Events.Count - 1]);
            _panel.NewsClicked += e => _cause.ShowEvent(e);
            Func<Vector2, bool> overWindow = p => _scenario.IsOpen || _window.Contains(p) || _cause.Contains(p) || _world.Contains(p);
            orbit.Blocked = overWindow;

            _dive = gameObject.AddComponent<RegionDive>();
            _view = new GameObject("RegionView").AddComponent<RegionView>();
            _culture = EarthData.LoadCulture(_cells);
            _view.Init(EarthData.LoadManifest(), EarthData.LoadNature(), biomes, _culture,
                _view.gameObject.AddComponent<BuildingLoader>());
            _dive.Init(_camera, orbit, _view, _globe.gameObject, _cells, _globe.Material, _panel.SetFade);
            _panel.EnterClicked += () => _dive.Enter(_selected, RegionSlab.Territory(Host.View.World, _cells, _selected), Host.View);
            _dive.Blocked = overWindow;
            _dive.EscapeHandled = CloseWindowOnEscape;
            _panel.ExitClicked += _dive.Exit;
            _panel.DetailsClicked += OpenWindow;
            _dive.StateChanged += _panel.SetMode;
            _dive.StateChanged += OnDiveState;
        }

        // Both ways out (the panel button and Esc) pass through Rising.
        private void OnDiveState(DiveState state)
        {
            if (state == DiveState.Diving || state == DiveState.Rising)
            {
                _cause.Close();
                _window.Close();
                _world.Close();
            }

            if (state == DiveState.Diving)
            {
                Host.Hold(_view.RegionId);
                _stageYears = Host.NowYears;
            }
            else if (state == DiveState.Rising)
            {
                Host.Release(_view.RegionId);
                _globe.Apply(Host.View);
            }
        }

        private void Start()
        {
            ShownPopulation.Screen = new ShownPopulation();
            Build();
        }

        private void Update()
        {
            Tick();

            // Once a frame, right after the steps of this frame: the chronicle keeps up with every event, and an open
            // panel is drawn again a few times a second (not every frame, the speed has no limit).
            _news.Absorb(Host.TakeNewEvents(), Host.View);
            if (_panelOpen && _dive.State == DiveState.Globe && Time.unscaledTime >= _nextPanelRefresh)
            {
                _nextPanelRefresh = Time.unscaledTime + PanelRefreshSeconds;
                ShowSelected();
            }

            UpdateWindow();
            UpdateHud();

            // The tooltip compares the mouse with panel bounds (pixels, y down).
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var at = mouse.position.ReadValue();
                _panel.Tooltip.Tick(Time.unscaledTime, new Vector2(at.x, Screen.height - at.y));
            }
        }

        private bool CloseWindowOnEscape()
        {
            // The scenario question has to be answered; Esc does nothing behind it.
            if (_scenario.IsOpen)
            {
                return true;
            }

            if (_cause.IsOpen)
            {
                _cause.Close();
                return true;
            }

            if (_world.IsOpen)
            {
                _world.Close();
                return true;
            }

            if (!_window.IsOpen)
            {
                return false;
            }

            _window.Close();
            return true;
        }

        // The top bar's button: opens the world status window on the globe (time keeps running), or closes it.
        private void OpenWorld()
        {
            if (_world.IsOpen)
            {
                _world.Close();
                return;
            }

            if (_dive.State != DiveState.Globe)
            {
                return;
            }

            _world.Open();
            ShowWorld(Host.View.World);
        }

        // The window's numbers with military in the score (CivDetail per civ): worked out only while it is open, when the year changes and on open.
        private void ShowWorld(WorldFrame world)
        {
            var totals = Totals(world, true, out var population);
            var scores = WorldStats.Scores(totals);
            var perStage = new int[6];
            foreach (var civ in world.Civs)
            {
                perStage[(int)civ.Stage]++;
            }

            var top = new List<(string Id, string Name, int Score, Color32 Colour, Texture2D Flag)>();
            foreach (var (id, score) in scores.Take(10))
            {
                var civ = world.Civs.First(c => c.Id == id);
                top.Add((id, _civNames.Display(id, civ.DisplayName), score, _globe.ColourOf(id), _flags.For(id, (int)civ.Stage)));
            }

            _world.Show(new WorldSummary
            {
                Population = ShownPopulation.Screen.Shown(population),
                PopulationChange = _populationLog.LastChange,
                Civs = world.Civs.Count,
                TopStage = totals.Count == 0 ? 0 : totals.Max(c => c.Stage),
                OwnedShare = world.Regions.Count == 0 ? 0 : world.Regions.Count(r => r.OwnerCivId != null) / (double)world.Regions.Count,
                Log = _populationLog,
                CivsPerStage = perStage,
                Top = top,
            });
        }

        // The owner of the cell the player looks at: the entered cell inside a country, the selected cell on the globe.
        private string WindowOwner()
        {
            var cell = _dive.State == DiveState.Region ? _view.RegionId : _dive.State == DiveState.Globe ? _selected : null;
            return cell == null ? null : Find(Host.View.World, cell)?.OwnerCivId;
        }

        private void OpenWindow()
        {
            _cause.Close();
            var civ = WindowOwner();
            if (civ == null)
            {
                return;
            }

            if (!_window.IsOpen && !_pausedByWindow)
            {
                _pausedByWindow = true;
                _resumeAfterWindow = _playing;
                _playing = false;
            }

            _news.Select(civ, Host.View);
            _windowCiv = civ;
            _news.OpenFeed(_situationOf());
            ShowWindow(civ);
        }

        // Both windows gone: the game runs again if the details window paused it while running (and Space has not started it since).
        private void ResumeAfterWindow()
        {
            if (!_pausedByWindow || _window.IsOpen || _cause.IsOpen)
            {
                return;
            }

            _pausedByWindow = false;
            if (_resumeAfterWindow)
            {
                _playing = true;
            }
        }

        // Draws the details window for the country without touching its feed.
        private void ShowWindow(string civ)
        {
            var info = DescribeCiv(civ, out var colour, out var flag, out var neighbours);
            if (info == null)
            {
                _window.Close();
                _news.CloseFeed();
                ResumeAfterWindow();
                return;
            }

            _compareRight = null;
            UpdateAverages();
            _window.Open(_news, info, flag, colour, neighbours);
            _nextWindowRefresh = Time.unscaledTime + PanelRefreshSeconds;
        }

        // What the feed needs now; built only when the feed is about to make a line (it reads every owned cell's frame).
        private FeedSituation WindowSituation()
        {
            return _news.SituationNow(Host.View, _cells, _culture, _dive.State == DiveState.Region, _stageYears);
        }

        private void OnWindowClosed()
        {
            _news.CloseFeed();
            ResumeAfterWindow();
        }

        // The cause window (opened from the panel's news) closed: a details window still open keeps its feed.
        private void OnCauseClosed()
        {
            if (!_window.IsOpen)
            {
                _news.CloseFeed();
            }

            ResumeAfterWindow();
        }

        // The camera goes to the cell: the globe turns it to the middle, a country stage moves its focus (a cell off the stage: nothing).
        private void LookAtRegion(string regionId)
        {
            if (_dive.State == DiveState.Region)
            {
                _dive.LookAt(regionId);
            }
            else if (_dive.State == DiveState.Globe)
            {
                foreach (var cell in _cells.Cells)
                {
                    if (cell.Id == regionId)
                    {
                        _orbit.SetView(cell.Lat, cell.Lon, _orbit.Distance);
                        return;
                    }
                }
            }
        }

        // A country chip of the cause window: selects that country's biggest cell (on the globe only). The details window does not come back for the old country.
        private void SelectCivOfCause(string civId)
        {
            var region = _dive.State == DiveState.Globe ? CauseWindow.BiggestRegion(Host.View.World, civId) : null;
            if (region != null)
            {
                SelectCell(region);
            }
        }

        // A neighbour crest of the panel: that country's most populous cell becomes the selection, as a globe click would (the camera stays).
        private void SelectCiv(string civId)
        {
            var region = CauseWindow.BiggestRegion(Host.View.World, civId);
            if (region != null)
            {
                SelectCell(region);
            }
        }

        // While the window is open: the feed makes a line now and then (its clock stops with the pause), the pages are drawn again a few times a second.
        private void UpdateWindow()
        {
            var refresh = Time.unscaledTime >= _nextWindowRefresh;
            if (refresh)
            {
                _nextWindowRefresh = Time.unscaledTime + PanelRefreshSeconds;
            }

            if (_dive.State == DiveState.Region && refresh)
            {
                _panel.SetStageOwned(WindowOwner() != null);
            }

            if (!_window.IsOpen)
            {
                return;
            }

            var civ = WindowOwner();
            if (civ == null)
            {
                _window.Close();
                return;
            }

            if (civ != _windowCiv)
            {
                OpenWindow();
                return;
            }

            if (_playing)
            {
                _feedSeconds += Time.unscaledDeltaTime;
            }

            if (refresh)
            {
                RefreshWindow(civ, false);
            }

            if (_playing && _news.Feed.Next(_feedSeconds, _situationOf) != null)
            {
                _window.RefreshFeed();
            }
        }

        private void OnInfoSelected()
        {
            var civ = _windowCiv;
            if (civ != null && _window.IsOpen)
            {
                RefreshWindow(civ, true);
            }
        }

        // Draws the window's pages again; the country info detail is built only while that page is shown.
        private void RefreshWindow(string civ, bool detailNow)
        {
            var info = DescribeCiv(civ, out _, out _, out var neighbours);
            if (info == null)
            {
                _window.Close();
                return;
            }

            UpdateAverages();
            _window.Refresh(info, neighbours, _window.InfoShown ? DetailOf(civ, detailNow) : null);
        }

        // The world averages behind the details window's "세계 평균보다" tooltips, worked out once per world year and only
        // while the window is open (it pauses time): traits over the civs that have them, land values over the civs with land.
        private void UpdateAverages()
        {
            var view = Host.View;
            var year = Mathf.FloorToInt((float)view.World.Year);
            if (year == _averagesYear)
            {
                return;
            }

            _averagesYear = year;
            var cells = new Dictionary<string, List<(double, IReadOnlyDictionary<CoreVariable, double>)>>();
            foreach (var region in view.World.Regions)
            {
                var frame = region.OwnerCivId == null ? null : view.Region(region.Id);
                if (frame == null)
                {
                    continue;
                }

                if (!cells.TryGetValue(region.OwnerCivId, out var own))
                {
                    cells[region.OwnerCivId] = own = new List<(double, IReadOnlyDictionary<CoreVariable, double>)>();
                }

                own.Add((region.Population, frame.State.Variables));
            }

            var values = new List<IEnumerable<(string, double)>>();
            foreach (var civ in view.World.Civs)
            {
                var state = view.CivDetail(civ.Id);
                if (state != null)
                {
                    values.Add(WorldStats.Traits(state).Select(t => (t.Caption, t.Value)));
                }

                if (cells.TryGetValue(civ.Id, out var own))
                {
                    values.Add(CivDetailInfo.LandValues(own).Select(v => (v.Caption, v.Value)));
                }
            }

            _window.WorldAverages = WorldStats.Averages(values);
        }

        // The compare tab's list: every country by its full score (military in it), best first.
        private void OnCompareListNeeded()
        {
            var world = Host.View.World;
            var scores = FullScores(world);
            var list = new List<(string Id, string Name, int Stage, int Score, Color32 Colour, Texture2D Flag)>();
            foreach (var civ in world.Civs)
            {
                list.Add((civ.Id, _civNames.Display(civ.Id, civ.DisplayName), (int)civ.Stage, scores[civ.Id], _globe.ColourOf(civ.Id), _flags.For(civ.Id, (int)civ.Stage)));
            }

            list.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : string.CompareOrdinal(a.Name, b.Name));
            _window.ShowCompareList(list);
        }

        private void OnCompareChosen(string civ)
        {
            _compareRight = civ;
            DrawCompare();
        }

        // Time may have run while another tab was shown: the compare numbers are redrawn when the tab is chosen.
        private void OnCompareSelected()
        {
            if (_compareRight != null)
            {
                DrawCompare();
            }
        }

        // Both sides of the compare tab with the same (full) score; the right country gone from the world is shown as fallen.
        private void DrawCompare()
        {
            var left = DescribeCiv(_windowCiv, out _, out _, out _);
            if (left == null)
            {
                _window.Close();
                return;
            }

            var scores = FullScores(Host.View.World);
            left.Score = scores[left.Id];
            var right = _compareRight == null ? null : DescribeCiv(_compareRight, out _, out _, out _);
            if (right != null)
            {
                right.Score = scores[right.Id];
            }

            _window.ShowCompare(right, _compareRight != null && right == null, left);
        }

        // The country info detail costs deep copies (CivDetail, one Region per own cell): built at most once a second, at once on open / tab choice.
        private CivDetailInfo DetailOf(string civ, bool now)
        {
            if (now || _detail == null || civ != _detailCiv || Time.unscaledTime - _detailAt >= DetailRefreshSeconds)
            {
                _detail = DescribeDetail(civ);
                _detailCiv = civ;
                _detailAt = Time.unscaledTime;
            }

            return _detail;
        }

        private CivDetailInfo DescribeDetail(string civ)
        {
            var view = Host.View;
            var cells = new List<(double, IReadOnlyDictionary<CoreVariable, double>)>();
            foreach (var region in view.World.Regions)
            {
                if (region.OwnerCivId != civ)
                {
                    continue;
                }

                var frame = view.Region(region.Id);
                if (frame != null)
                {
                    cells.Add((region.Population, frame.State.Variables));
                }
            }

            var owners = CountryNews.Owners(view);
            return CivDetailInfo.Build(civ, view.CivDetail(civ), cells, view.Markers, _news.Chronicle.Lines.SelectMany(l => l.Events),
                id => owners.TryGetValue(id, out var owner) ? owner : null, id => _civNames.Display(id, id), _traitNames);
        }

        // The country with its traits (CivDetail), the top bar's score and the neighbours' names, colours and flags.
        private CivInfo DescribeCiv(string civ, out Color32 colour, out Texture2D flag, out List<(string Id, string Name, Color32 Colour, Texture2D Flag)> neighbours)
        {
            var world = Host.View.World;
            var info = CivInfo.For(world, civ, _civNames, _adjacency, Host.View.CivDetail(civ), _traitNames);
            neighbours = new List<(string, string, Color32, Texture2D)>();
            colour = default;
            flag = null;
            if (info == null)
            {
                return null;
            }

            foreach (var (id, score) in _scores)
            {
                if (id == civ)
                {
                    info.Score = score;
                }
            }

            foreach (var id in info.NeighbourIds)
            {
                var frame = world.Civs.FirstOrDefault(c => c.Id == id);
                neighbours.Add((id, _civNames.Display(id, id), _globe.ColourOf(id), frame == null ? null : _flags.For(id, (int)frame.Stage)));
            }

            colour = _globe.ColourOf(civ);
            flag = _flags.For(civ, info.StageIndex);
            return info;
        }

        private void Tick()
        {
            // A scenario event stops the world until its window is closed.
            if (_scenario.IsOpen)
            {
                return;
            }

            if (Host.Waiting != null)
            {
                _askScenario();
                return;
            }

            // No shortcuts while the user types in a text field (the compare search box).
            var keyboard = Keyboard.current;
            if (keyboard != null && !UiKit.IsTyping(_panel.Root.panel?.focusController?.focusedElement))
            {
                if (keyboard.spaceKey.wasPressedThisFrame)
                {
                    _playing = !_playing;
                }

                if (keyboard.digit1Key.wasPressedThisFrame)
                {
                    _speed = 0;
                }
                else if (keyboard.digit2Key.wasPressedThisFrame)
                {
                    _speed = 1;
                }
                else if (keyboard.digit3Key.wasPressedThisFrame)
                {
                    _speed = 2;
                }

                if (keyboard.f3Key.wasPressedThisFrame)
                {
                    _panel.ToggleDebug();
                }
            }

            if (!_playing || Host.Finished)
            {
                return;
            }

            if (_dive.State == DiveState.Region)
            {
                // The shown time runs smoothly; the world follows one sotick at a time once a whole one fits.
                _stageYears += StageClock.MinutesPerSecond[_speed] * Time.deltaTime / StageClock.MinutesPerYear;
                var stepped = false;
                while (!Host.Finished && Host.NowYears + Host.SoTickYears <= _stageYears)
                {
                    if (Host.Step(1, FrameBudgetMs) == 0)
                    {
                        break;
                    }

                    stepped = true;
                }

                if (stepped)
                {
                    _view.Refresh(Host.View);
                }

                return;
            }

            if (_dive.State != DiveState.Globe)
            {
                return;
            }

            var ticks = int.MaxValue;
            if (!float.IsPositiveInfinity(TicksPerSecond[_speed]))
            {
                _ticksDue += TicksPerSecond[_speed] * Time.deltaTime;
                ticks = (int)_ticksDue;
                _ticksDue -= ticks;
            }

            if (ticks > 0 && Host.Step(ticks, FrameBudgetMs) > 0)
            {
                _globe.Apply(Host.View);
            }
        }

        private void Select(Vector2 screenPosition)
        {
            if (_panel.Contains(screenPosition))
            {
                return;
            }

            SelectCell(GlobePicker.Pick(_camera.ScreenPointToRay(screenPosition), _globe.transform, 1f, _cells));
        }

        private void SelectCell(string regionId)
        {
            _selected = regionId;
            _highlightStale = true;
            _panelOpen = Find(Host.View.World, _selected) != null;
            if (_panelOpen)
            {
                _nextPanelRefresh = Time.unscaledTime + PanelRefreshSeconds;
                ShowSelected();
            }
            else
            {
                _globe.Highlight(null);
                _news.Clear();
                _panel.Hide();
                _panel.SetTopCrest(null, default, null);
            }
        }

        // Draws the panel for the selected cell with the world as it is now. The cell's owner may have changed since the click.
        private void ShowSelected()
        {
            var region = Find(Host.View.World, _selected);
            var owner = region?.OwnerCivId;
            var ownerChanged = _highlightStale || owner != _shownOwner;
            if (ownerChanged)
            {
                _globe.Highlight(owner);
                _shownOwner = owner;
                _highlightStale = false;
            }

            if (region == null)
            {
                _panelOpen = false;
                _panel.Hide();
                _panel.SetTopCrest(null, default, null);
                return;
            }

            CivInfo info = null;
            var colour = default(Color32);
            Texture2D flag = null;
            var neighbours = new List<(string Id, string Name, Color32 Colour, Texture2D Flag)>();
            if (owner != null)
            {
                info = DescribeCiv(owner, out colour, out flag, out neighbours);
            }

            _panel.Show(info, colour, flag, region.Id, neighbours);
            // Flags are per stage, so the top crest follows the flag as well as the owner.
            if (ownerChanged || flag != _shownFlag)
            {
                _shownFlag = flag;
                _panel.SetTopCrest(flag, colour, info == null ? null : info.Name.Substring(0, 1));
            }
            if (info != null)
            {
                _news.Select(owner, Host.View);
                _panel.ShowNews(_news.Chronicle.Lines);
            }
            else
            {
                _news.Clear();
            }
        }

        // Fills the top bar and starts the era banner when the most advanced civ reaches a new stage (not at the start).
        // The world numbers are worked out when the world year changes; the texts are only made when a shown value changed.
        // Inside a country the bar shows the stage clock and keeps the last world numbers.
        private void UpdateHud()
        {
            var speed = _playing ? _speed : -1;
            if (_dive.State != DiveState.Globe)
            {
                _panel.HideBanner();
                if (_hudKey != "stage" || _stageYears != _hudYears || speed != _hudSpeed)
                {
                    _hudKey = "stage";
                    _hudYears = _stageYears;
                    _hudSpeed = speed;
                    _panel.SetTopBar(_barPopulation, _barCivs, _barEra, StageClock.Format(_stageYears),
                        _playing ? "▶ " + StageClock.SpeedNames[_speed] : "정지");
                }
                return;
            }

            _panel.SetEraBarCovered(_world.IsOpen);
            var world = Host.View.World;
            var year = Mathf.FloorToInt((float)world.Year);
            if (year != _statsYear)
            {
                _statsYear = year;
                UpdateWorldStats(world);
                RememberTraits(year);
                if (_world.IsOpen)
                {
                    ShowWorld(world);
                }

                if (_window.IsOpen && _window.CompareShown && _compareRight != null)
                {
                    DrawCompare();
                }
            }

            if (_hudKey != "globe" || year != _hudYear || speed != _hudSpeed)
            {
                _hudKey = "globe";
                _hudYear = year;
                _hudSpeed = speed;
                _panel.SetTopBar(_barPopulation, _barCivs, _barEra, Narration.Year(year) + " · " + _barEra,
                    _playing ? "▶ " + SpeedNames[_speed] : "정지");
            }

            var band = Host.BandName;
            var tenth = Mathf.RoundToInt((float)Host.LastTickMs * 10f);
            if (Host.Ticks != _hudTicks || tenth != _hudTenth || band != _hudBand)
            {
                _hudTicks = Host.Ticks;
                _hudTenth = tenth;
                _hudBand = band;
                _panel.SetDebug("틱 " + Host.Ticks + " · 틱당 " + Host.LastTickMs.ToString("F1") + " ms" + (string.IsNullOrEmpty(band) ? "" : " · " + band));
            }

            _panel.Tick(Time.time);
        }

        // Scores without CivDetail (military 0), the leader and laggard by the design 7-2 rule, and the top bar's world
        // numbers; the leader reaching a higher stage opens the era banner.
        private void UpdateWorldStats(WorldFrame world)
        {
            var totals = Totals(world, false, out var population);
            ShownPopulation.Screen.Update(world.Year, population);
            population = ShownPopulation.Screen.Shown(population);
            _scores = WorldStats.Scores(totals);
            _leaders = WorldStats.Leaders(totals, _scores);
            var leader = world.Civs.FirstOrDefault(c => c.Id == _leaders.Leader);
            _barPopulation = WorldStats.People(population);
            _barCivs = world.Civs.Count.ToString();
            _barEra = leader == null ? "-" : DailyTalk.StageName(leader.Stage);

            var top = leader == null ? -1 : (int)leader.Stage;
            _panel.SetEraBar(top, EraMark(world, _leaders.Leader), EraMark(world, _leaders.Laggard));
            _populationLog.Add(_statsYear, population, Mathf.Max(top, 0));
            if (top > _topStage)
            {
                if (_topStage >= 0)
                {
                    _panel.ShowBanner(_barEra, Josa.Attach(_civNames.Display(leader.Id, leader.DisplayName), "가") + " " + _barEra + " 시대에 진입했습니다");
                }
                _topStage = top;
            }
        }

        // A civ of the era bar: id, name, stage, colour and flag; null when the id is empty or not in the world.
        private (string Id, string Name, int Stage, Color32 Colour, Texture2D Flag)? EraMark(WorldFrame world, string id)
        {
            var civ = world.Civs.FirstOrDefault(c => c.Id == id);
            if (civ == null)
            {
                return null;
            }

            return (id, _civNames.Display(id, civ.DisplayName), (int)civ.Stage, _globe.ColourOf(id), _flags.For(id, (int)civ.Stage));
        }

        // Each civ's population, regions and stage (and military, from CivDetail, when asked for) and the world's population.
        private List<CivTotals> Totals(WorldFrame world, bool withMilitary, out double population)
        {
            var owned = new Dictionary<string, (double Population, int Regions)>();
            population = 0.0;
            foreach (var region in world.Regions)
            {
                if (region.OwnerCivId == null)
                {
                    continue;
                }

                owned.TryGetValue(region.OwnerCivId, out var sum);
                owned[region.OwnerCivId] = (sum.Population + region.Population, sum.Regions + 1);
                population += region.Population;
            }

            var totals = new List<CivTotals>(world.Civs.Count);
            foreach (var civ in world.Civs)
            {
                owned.TryGetValue(civ.Id, out var sum);
                var state = withMilitary ? Host.View.CivDetail(civ.Id) : null;
                var military = state == null || state.PoliticalSystem.Form == "" ? (double?)null : state.Military.Mobilization * state.Military.Professionalism;
                totals.Add(new CivTotals(civ.Id, (int)civ.Stage, sum.Population, sum.Regions, military));
            }

            return totals;
        }

        // The compare tab's scores: military counted, unlike the top bar's.
        private Dictionary<string, int> FullScores(WorldFrame world)
        {
            return WorldStats.Scores(Totals(world, true, out _)).ToDictionary(s => s.Id, s => s.Score);
        }

        // Design 7-4: the countries on screen (panel, details window) take this year's trait values; the others are forgotten.
        private void RememberTraits(int year)
        {
            var shown = new List<string>();
            if (_panelOpen && _shownOwner != null)
            {
                shown.Add(_shownOwner);
            }

            if (_window.IsOpen && _windowCiv != null)
            {
                shown.Add(_windowCiv);
            }

            foreach (var civ in shown)
            {
                var state = Host.View.CivDetail(civ);
                if (state != null)
                {
                    _memory.Update(civ, year, WorldStats.Traits(state));
                }
            }

            _memory.Keep(shown);
        }

        private static RegionSummary Find(WorldFrame world, string regionId)
        {
            foreach (var region in world.Regions)
            {
                if (region.Id == regionId)
                {
                    return region;
                }
            }

            return null;
        }
    }
}
