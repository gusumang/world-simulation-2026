using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Chronicle;
using Earth.Contracts.Causality;
using Earth.Contracts.Render;
using Earth.Contracts.World;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Earth.Unity.UiKit;

namespace Earth.Unity
{
    /// <summary>
    /// "왜 일어났나" (design 7-3), on the right of the screen: walks an event's causes one step at a time ("← 뒤로" goes back),
    /// or shows a card (a mood line: the variable and the cell's bars; a daily line: its situation and the bars).
    /// The owner moves the camera on <see cref="RegionRequested"/>.
    /// </summary>
    public sealed class CauseWindow
    {
        public const int MaxChips = 6;
        public const string EndNote = "기록이 여기서 끝납니다";

        private static readonly (CoreVariable Variable, Color Colour)[] CardBars =
        {
            (CoreVariable.Food, TitleGold), (CoreVariable.Stability, EdgeLight), (CoreVariable.Faith, Parchment),
            (CoreVariable.Military, new Color32(0xD0, 0x6A, 0x5A, 255)), (CoreVariable.Trade, new Color32(0x7C, 0xC4, 0x6A, 255)),
        };

        // Resources/UI/reasons.json (read once): input name -> a reason phrase ("식량이 부족해서").
        private static Dictionary<string, string> _reasons;

        private readonly ChronicleTemplates _templates;
        private readonly ChronicleNames _names;
        private readonly Func<IRenderView> _view;
        private readonly List<CausalEvent> _trail = new List<CausalEvent>();
        private readonly List<CausalEvent> _causes = new List<CausalEvent>();
        private VisualElement _window;
        private VisualElement _body;
        private Button _back;
        private FeedLine _card;
        private bool _endNote;

        public CauseWindow(ChronicleTemplates templates, ChronicleNames names, Func<IRenderView> view)
        {
            _templates = templates;
            _names = names;
            _view = view;
        }

        /// <summary>The cell the camera should go to (a cell id).</summary>
        public event Action<string> RegionRequested;

        /// <summary>A country chip was pressed (civ id).</summary>
        public event Action<string> CivClicked;

        /// <summary>The window was closed (by the cross or <see cref="Close"/>).</summary>
        public event Action Closed;

        public bool IsOpen => _window != null && _window.style.display == DisplayStyle.Flex;

        /// <summary>The event now shown (null while a card is shown).</summary>
        public CausalEvent Current => _trail.Count == 0 ? null : _trail[_trail.Count - 1];

        /// <summary>How many events were walked into, the first one included.</summary>
        public int Depth => _trail.Count;

        /// <summary>The causes listed under the current event (pruned ones left out).</summary>
        public int CauseCount => _causes.Count;

        /// <summary>True when the list says the record ends here.</summary>
        public bool EndNoteShown => _endNote;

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

        public void Build(VisualElement root)
        {
            _window = new VisualElement();
            Panel(_window);
            var s = _window.style;
            s.position = Position.Absolute;
            s.right = 20;
            s.top = 64;
            s.width = 380;
            s.maxHeight = Length.Percent(88);
            s.paddingTop = s.paddingBottom = 12;
            s.paddingLeft = s.paddingRight = 14;
            s.display = DisplayStyle.None;
            root.Add(_window);

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            _window.Add(header);
            var title = Text(header, 20, TitleGold, FontStyle.Bold);
            title.text = "원인";
            title.style.flexGrow = 1;
            header.Add(CloseButton(Close));

            _back = GoldButton("← 뒤로", Back);
            _back.style.alignSelf = Align.FlexStart;
            _back.style.marginTop = 8;
            _window.Add(_back);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexShrink = 1;
            scroll.style.minHeight = 0;
            scroll.style.marginTop = 8;
            StyleScroll(scroll);
            _window.Add(scroll);
            _body = scroll.contentContainer;
        }

        /// <summary>Opens on one event by id; an id the log no longer has shows the end note. Starts a new walk and asks the camera to go to the event's cell.</summary>
        public void ShowEvent(string causalEventId)
        {
            var e = _view().Event(causalEventId);
            if (e == null)
            {
                Begin();
                _endNote = true;
                Draw();
                return;
            }

            ShowEvent(e);
        }

        /// <summary>Opens on an event the caller holds (it may have been pruned from the log since); starts a new walk and asks the camera to go to its cell.</summary>
        public void ShowEvent(CausalEvent e)
        {
            Begin();
            _trail.Add(e);
            Draw();
            RequestRegion();
        }

        /// <summary>Mood line: the variable card. Daily line: the situation card. Event and recall lines: their last event.</summary>
        public void ShowLine(FeedLine line)
        {
            if ((line.Kind == FeedKind.Event || line.Kind == FeedKind.Recall) && line.Events.Count > 0)
            {
                ShowEvent(line.Events[line.Events.Count - 1]);
                return;
            }

            Begin();
            _card = line;
            Draw();
            if (line.RegionId != null)
            {
                RegionRequested?.Invoke(line.RegionId);
            }
        }

        /// <summary>One step back along the walked path; nothing on the first event.</summary>
        public void Back()
        {
            if (_trail.Count < 2)
            {
                return;
            }

            _trail.RemoveAt(_trail.Count - 1);
            Draw();
        }

        /// <summary>Goes into the n-th listed cause (it becomes the event shown).</summary>
        public void OpenCause(int index)
        {
            if (index < 0 || index >= _causes.Count)
            {
                return;
            }

            _trail.Add(_causes[index]);
            Draw();
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            _window.style.display = DisplayStyle.None;
            Closed?.Invoke();
        }

        /// <summary>The cell of an event: its own, else the most populous cell of the first shown country that has land; null when there is none.</summary>
        public static string RegionOf(CausalEvent e, WorldFrame world)
        {
            if (e.RegionId != null)
            {
                return e.RegionId;
            }

            foreach (var civ in CivTagReader.CivsOf(e))
            {
                var biggest = BiggestRegion(world, civ);
                if (biggest != null)
                {
                    return biggest;
                }
            }

            return null;
        }

        /// <summary>The cell of a country with the most people; null when it has none.</summary>
        public static string BiggestRegion(WorldFrame world, string civId)
        {
            string best = null;
            var most = double.MinValue;
            foreach (var region in world.Regions)
            {
                if (region.OwnerCivId == civId && region.Population > most)
                {
                    best = region.Id;
                    most = region.Population;
                }
            }

            return best;
        }

        /// <summary>What the window would show for <paramref name="e"/>, as a tooltip (the window stays as it is): the event, what contributed, its causes.</summary>
        public TooltipContent Tip(CausalEvent e)
        {
            var view = _view();
            var note = new List<string>();
            var inputs = InputTexts(e, _templates);
            if (inputs.Count > 0)
            {
                note.Add("크게 기여한 것: " + string.Join(" · ", inputs));
            }

            var reason = Reason(e, _templates, _names);
            if (reason != null)
            {
                note.Add(reason);
            }

            var causes = 0;
            foreach (var id in e.CauseIds)
            {
                var cause = view.Event(id);
                if (cause != null)
                {
                    note.Add("▸ " + Narration.Year(cause.Time) + " · " + Narration.Neutral(cause, _templates, _names));
                    causes++;
                }
            }

            if (causes == 0)
            {
                note.Add(EndNote);
            }

            return new TooltipContent { Title = "원인", Text = Narration.Year(e.Time) + " · " + Narration.Neutral(e, _templates, _names), Note = string.Join("\n", note) };
        }

        /// <summary>The tooltip of a feed line, like <see cref="ShowLine"/>: event and recall lines = their last event; mood and daily lines = their card (the cell's numbers).</summary>
        public TooltipContent Tip(FeedLine line)
        {
            if ((line.Kind == FeedKind.Event || line.Kind == FeedKind.Recall) && line.Events.Count > 0)
            {
                return Tip(line.Events[line.Events.Count - 1]);
            }

            var head = line.Kind == FeedKind.Mood ? CivDetailInfo.MoodText(line) : line.Situation.Length > 0 ? line.Situation : line.Text;
            var frame = line.RegionId == null ? null : _view().Region(line.RegionId);
            string note = null;
            if (frame != null)
            {
                var numbers = new List<string>();
                foreach (var (variable, _) in CardBars)
                {
                    var value = frame.State.Variables.TryGetValue(variable, out var x) ? x : 0.5;
                    numbers.Add(CivDetailInfo.VariableName(variable.ToString()) + " " + CivDetailInfo.Number(value));
                }

                note = string.Join(" · ", numbers) + "\n인구 " + ShownPopulation.Screen.Shown(frame.State.Population).ToString("N0");
            }

            return new TooltipContent { Title = "원인", Text = head, Note = note };
        }

        /// <summary>The event's top inputs as named texts ("이름 0.12"); inputs without a name are left out.</summary>
        public static List<string> InputTexts(CausalEvent e, ChronicleTemplates templates)
        {
            var inputs = new List<string>();
            foreach (var input in e.TopInputs)
            {
                var text = Narration.Input(input, templates);
                if (text != null)
                {
                    inputs.Add(text);
                }
            }

            return inputs;
        }

        /// <summary>
        /// Why <paramref name="e"/> happened in plain words: up to three reason phrases, biggest contribution first, then the event
        /// ("식량이 부족해서, 신앙이 서로 달라서 로마가 카르타고에 전쟁을 선포."). A phrase is for one sign: "name" for a positive contribution,
        /// "name-" for a negative one; "" = never a reason. Only when no input has a phrase, positive inputs with a Korean name and no
        /// entry read "&lt;its name&gt; 때문에". Null when nothing is left.
        /// </summary>
        public static string Reason(CausalEvent e, ChronicleTemplates templates, ChronicleNames names)
        {
            if (_reasons == null)
            {
                _reasons = new Dictionary<string, string>();
                var file = Resources.Load<TextAsset>("UI/reasons");
                if (file != null)
                    foreach (var pair in JObject.Parse(file.text))
                        _reasons[pair.Key] = (string)pair.Value;
            }

            var phrased = new List<(double Size, string Text)>();
            var fallback = new List<(double Size, string Text)>();
            foreach (var input in e.TopInputs)
            {
                if (input.Contribution == 0)
                {
                    continue;
                }

                var size = Math.Abs(input.Contribution);
                if (_reasons.TryGetValue(input.Contribution > 0 ? input.Name : input.Name + "-", out var phrase))
                {
                    if (phrase.Length > 0)
                    {
                        phrased.Add((size, phrase));
                    }
                }
                else if (input.Contribution > 0 && !_reasons.ContainsKey(input.Name + "-") && Narration.Input(input, templates) is string text)
                {
                    fallback.Add((size, (templates.Inputs.TryGetValue(input.Name, out var name) ? name : text) + " 때문에"));
                }
            }

            var chosen = phrased.Count > 0 ? phrased : fallback;
            return chosen.Count == 0 ? null
                : string.Join(", ", chosen.OrderByDescending(c => c.Size).Take(3).Select(c => c.Text)) + " " + Narration.Neutral(e, templates, names) + ".";
        }

        private void Begin()
        {
            _trail.Clear();
            _card = null;
            _window.style.display = DisplayStyle.Flex;
        }

        private void RequestRegion()
        {
            var region = RegionOf(Current, _view().World);
            if (region != null)
            {
                RegionRequested?.Invoke(region);
            }
        }

        private void Draw()
        {
            _body.Clear();
            _causes.Clear();
            _endNote = false;
            _back.style.display = _trail.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            if (_card != null)
            {
                DrawCard();
            }
            else if (Current != null)
            {
                DrawEvent(Current);
            }
            else
            {
                Text(_body, 14, Faded, FontStyle.Normal).text = EndNote;
                _endNote = true;
            }
        }

        private void DrawEvent(CausalEvent e)
        {
            var sentence = Text(_body, 16, Parchment, FontStyle.Bold);
            sentence.style.whiteSpace = WhiteSpace.Normal;
            sentence.text = Narration.Year(e.Time) + " · " + Narration.Neutral(e, _templates, _names);

            var civs = CivTagReader.CivsOf(e);
            if (civs.Count > 0)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.flexWrap = Wrap.Wrap;
                row.style.alignItems = Align.Center;
                row.style.marginTop = 8;
                _body.Add(row);
                Text(row, 13, Faded, FontStyle.Normal).text = "걸린 나라: ";
                for (var i = 0; i < Math.Min(civs.Count, MaxChips); i++)
                {
                    var civ = civs[i];
                    var chip = Text(row, 13, TitleGold, FontStyle.Bold);
                    chip.text = "[" + _names.Civ(civ) + "]";
                    chip.style.marginLeft = 4;
                    chip.RegisterCallback<ClickEvent>(_ => CivClicked?.Invoke(civ));
                }

                if (civs.Count > MaxChips)
                {
                    var more = Text(row, 13, Faded, FontStyle.Normal);
                    more.text = "외 " + (civs.Count - MaxChips) + "개국";
                    more.style.marginLeft = 4;
                }
            }

            var inputs = InputTexts(e, _templates);
            if (inputs.Count > 0)
            {
                var contributed = Text(_body, 13, Parchment, FontStyle.Normal);
                contributed.style.whiteSpace = WhiteSpace.Normal;
                contributed.style.marginTop = 8;
                contributed.text = "크게 기여한 것: " + string.Join(" · ", inputs);
            }

            var reason = Reason(e, _templates, _names);
            if (reason != null)
            {
                var why = Text(_body, 13, Faded, FontStyle.Normal);
                why.style.whiteSpace = WhiteSpace.Normal;
                why.style.marginTop = 4;
                why.text = reason;
            }

            var divider = Text(_body, 13, Faded, FontStyle.Normal);
            divider.style.marginTop = 10;
            divider.text = "── 원인 ──";

            var view = _view();
            foreach (var id in e.CauseIds)
            {
                var cause = view.Event(id);
                if (cause != null)
                {
                    _causes.Add(cause);
                }
            }

            if (_causes.Count == 0)
            {
                Text(_body, 14, Faded, FontStyle.Normal).text = EndNote;
                _endNote = true;
            }

            for (var i = 0; i < _causes.Count; i++)
            {
                var index = i;
                var cause = _causes[i];
                var row = Text(_body, 14, Parchment, FontStyle.Normal);
                row.style.whiteSpace = WhiteSpace.Normal;
                row.style.marginTop = 4;
                row.text = "▸ " + Narration.Year(cause.Time) + " · " + Narration.Neutral(cause, _templates, _names);
                row.RegisterCallback<ClickEvent>(_ => OpenCause(index));
            }

            var map = GoldButton("지도에서 보기", RequestRegion);
            map.style.marginTop = 12;
            _body.Add(map);
        }

        private void DrawCard()
        {
            var line = _card;
            var head = Text(_body, 16, Parchment, FontStyle.Bold);
            head.style.whiteSpace = WhiteSpace.Normal;
            if (line.Kind == FeedKind.Mood)
            {
                head.text = CivDetailInfo.MoodText(line);
            }
            else
            {
                head.text = line.Situation.Length > 0 ? line.Situation : line.Text;
            }

            if (line.Kind == FeedKind.Mood || line.Kind == FeedKind.Daily)
            {
                var said = Text(_body, 13, Faded, FontStyle.Normal);
                said.style.whiteSpace = WhiteSpace.Normal;
                said.style.marginTop = 6;
                said.text = line.Speaker + "  " + line.Text;
            }

            if (line.RegionId != null)
            {
                DrawBars(line.RegionId);
            }
        }

        private void DrawBars(string regionId)
        {
            var frame = _view().Region(regionId);
            var box = InnerBox(_body);
            box.style.marginTop = 10;
            if (frame == null)
            {
                Text(box, 13, Faded, FontStyle.Normal).text = "이 칸의 기록이 없습니다";
                return;
            }

            foreach (var (variable, colour) in CardBars)
            {
                var value = frame.State.Variables.TryGetValue(variable, out var x) ? x : 0.5;
                Bar(box, CivDetailInfo.VariableName(variable.ToString()), colour, out var fill).text = CivDetailInfo.Number(value);
                fill.style.width = Length.Percent(Mathf.Clamp01((float)value) * 100f);
            }

            Pair(box, "인구", TitleGold).text = ShownPopulation.Screen.Shown(frame.State.Population).ToString("N0");
        }
    }
}
