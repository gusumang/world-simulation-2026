using System;
using System.Collections.Generic;
using System.IO;
using Earth.Chronicle;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Earth.Unity.UiKit;

namespace Earth.Unity
{
    /// <summary>
    /// The window of a scenario event: "go on" or "erase it", then what happens in the world that was not chosen,
    /// told as a story
    /// (scenario-story.json, written from the comparison computed beforehand by Earth.Bench scenario).
    /// </summary>
    public sealed class ScenarioWindow
    {
        private readonly Dictionary<string, (JToken Keep, JToken Cancel)> _events = new Dictionary<string, (JToken, JToken)>();
        private readonly Dictionary<string, string> _summaries = new Dictionary<string, string>();
        private VisualElement _shade;
        private VisualElement _body;

        public bool IsOpen => _shade != null && _shade.style.display == DisplayStyle.Flex;

        /// <summary>The events this window has a comparison for.</summary>
        public IEnumerable<string> EventIds => _events.Keys;

        public void Build(VisualElement root)
        {
            var path = Path.Combine(Application.streamingAssetsPath, "earth", "scenario-story.json");
            foreach (var e in JObject.Parse(File.ReadAllText(path))["events"])
            {
                _events[(string)e["id"]] = (e["keep"], e["cancel"]);
            }

            // What the event was, shown with the question (event-windows.json).
            var windows = Path.Combine(Application.streamingAssetsPath, "earth", "event-windows.json");
            foreach (var e in JObject.Parse(File.ReadAllText(windows))["events"])
            {
                _summaries[(string)e["id"]] = (string)e["summaryKo"];
            }

            // The shade covers the screen, so nothing under it can be clicked while the question is open.
            _shade = new VisualElement();
            _shade.style.position = Position.Absolute;
            _shade.style.left = _shade.style.top = _shade.style.right = _shade.style.bottom = 0;
            _shade.style.alignItems = Align.Center;
            _shade.style.justifyContent = Justify.Center;
            _shade.style.backgroundColor = new Color(0, 0, 0, 0.45f);
            _shade.style.display = DisplayStyle.None;
            SetFont(_shade);
            root.Add(_shade);

            _body = Panel(new VisualElement());
            _body.style.width = 640;
            _body.style.paddingTop = _body.style.paddingBottom = 24;
            _body.style.paddingLeft = _body.style.paddingRight = 28;
            _shade.Add(_body);
        }

        /// <summary>Asks about the event; <paramref name="answer"/> gets true when the player erases it.</summary>
        public void Open(string eventId, string name, Action<bool> answer)
        {
            Clear();
            Line(Josa.Attach(name, "이") + " 일어났습니다", 22, TitleGold);
            if (_summaries.TryGetValue(eventId, out var summary))
            {
                Line(summary, 15, Parchment);
            }

            Add(GoldButton("그대로 진행", () => Choose(eventId, false, answer)));
            Add(GoldButton("개입 (역사에서 지웁니다)", () => Choose(eventId, true, answer)));
            _shade.style.display = DisplayStyle.Flex;
            _shade.BringToFront();
        }

        private void Choose(string eventId, bool cancelled, Action<bool> answer)
        {
            answer(cancelled);
            Clear();
            // The world the player did not choose.
            var (keep, cancel) = _events[eventId];
            Line(cancelled ? "만약 그대로 두었다면" : "만약 이 사건을 지웠다면", 20, TitleGold);
            Line("미리 계산한 비교 결과를 이야기로 옮긴 글 (다른 사건은 모두 그대로 진행)", 12, Faded);
            var scroll = new ScrollView();
            scroll.style.maxHeight = 420;
            StyleScroll(scroll);
            foreach (var chapter in cancelled ? keep : cancel)
            {
                SectionTitle(scroll, (string)chapter["title"]);
                var label = Text(scroll, 15, Parchment, FontStyle.Normal);
                label.text = (string)chapter["text"];
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.marginBottom = 14;
            }

            _body.Add(scroll);
            Add(GoldButton("닫기", () => _shade.style.display = DisplayStyle.None));
        }

        // The frame layer is the panel's first child and stays.
        private void Clear()
        {
            while (_body.childCount > 1)
            {
                _body.RemoveAt(1);
            }
        }

        private void Line(string text, int size, Color colour)
        {
            var label = Text(_body, size, colour, FontStyle.Bold);
            label.text = text;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginBottom = 8;
        }

        private void Add(Button button)
        {
            button.style.marginTop = 8;
            // Space and Enter are game keys; they must not press a focused button.
            button.focusable = false;
            _body.Add(button);
        }
    }
}
