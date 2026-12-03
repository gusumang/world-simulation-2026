using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Chronicle;
using Earth.Contracts.Causality;
using Earth.Contracts.Render;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace Earth.Unity.Tests
{
    public class CauseWindowTests
    {
        private const string TemplateJson = @"{
  ""timeline"": {
    ""war.declared"": { ""neutral"": ""{0:이} {1}에 전쟁을 선포"", ""roles"": [] },
    ""war.conquest"": { ""neutral"": ""{0:이} {1}의 칸을 정복"", ""roles"": [] }
  },
  ""inputs"": { ""grudge"": ""원한"", ""mode:"": ""끝난 방식"", ""Conquest"": ""정복"" },
  ""people"": {}, ""mood"": {}, ""recall"": [], ""daily"": [], ""jobs"": {}
}";

        private sealed class FakeView : IRenderView
        {
            public long Seq { get; set; }
            public WorldFrame World { get; set; } = new WorldFrame();
            public IReadOnlyList<Marker> Markers { get; set; } = Array.Empty<Marker>();
            public List<CausalEvent> Log { get; } = new List<CausalEvent>();
            public RegionFrame Region(string regionId) => null;
            public VillageFrame Village(string regionId) => null;
            public IReadOnlyList<CausalEvent> NewEvents => Array.Empty<CausalEvent>();
            public CausalEvent Event(string id) => Log.FirstOrDefault(e => e.Id == id);
            public IReadOnlyList<CausalEvent> CivEvents(string civId) => Array.Empty<CausalEvent>();
            public Earth.Contracts.World.CivState CivDetail(string civId) => null;
        }

        private static CausalEvent Ev(string id, string kind, double time, string[] causes, params string[] civs)
        {
            var e = new CausalEvent { Id = id, Kind = kind, Time = time, CauseIds = causes.ToList() };
            foreach (var c in civs)
            {
                e.TopInputs.Add(new CausalInput { Name = "civ:" + c, Contribution = 1 });
            }

            e.TopInputs.Add(new CausalInput { Name = "grudge", Contribution = 0.424 });
            return e;
        }

        private static (CauseWindow Window, FakeView View, List<string> Regions) Make(params CausalEvent[] log)
        {
            var view = new FakeView();
            view.Log.AddRange(log);
            var names = new ChronicleNames { Civ = id => id == "rome" ? "로마" : id == "carthage" ? "카르타고" : id };
            var window = new CauseWindow(ChronicleTemplates.Parse(TemplateJson), names, () => view);
            window.Build(new VisualElement());
            var regions = new List<string>();
            window.RegionRequested += regions.Add;
            return (window, view, regions);
        }

        [Test]
        public void WalkBackTwoCauses_ThenBack()
        {
            var (window, view, regions) = Make(
                Ev("a", "war.declared", -218, new[] { "b" }, "rome", "carthage"),
                Ev("b", "war.conquest", -241, new[] { "c" }, "rome", "carthage"),
                Ev("c", "war.declared", -264, new string[0], "rome", "carthage"));
            view.Log[0].RegionId = "r010";

            window.ShowEvent("a");
            Assert.IsTrue(window.IsOpen);
            Assert.AreEqual("a", window.Current.Id);
            Assert.AreEqual(1, window.CauseCount);
            CollectionAssert.AreEqual(new[] { "r010" }, regions);

            window.OpenCause(0);
            window.OpenCause(0);
            Assert.AreEqual("c", window.Current.Id);
            Assert.AreEqual(3, window.Depth);
            Assert.IsTrue(window.EndNoteShown);

            window.Back();
            Assert.AreEqual("b", window.Current.Id);
            window.Back();
            Assert.AreEqual("a", window.Current.Id);
            window.Back();
            Assert.AreEqual("a", window.Current.Id);
            CollectionAssert.AreEqual(new[] { "r010" }, regions);
        }

        [Test]
        public void Inputs_AreKoreanAndUnknownOnesAreLeftOut()
        {
            var view = new FakeView();
            var e = Ev("a", "war.declared", -218, new string[0], "rome", "carthage");
            e.TopInputs.Add(new CausalInput { Name = "mode:Conquest", Contribution = 1 });
            e.TopInputs.Add(new CausalInput { Name = "Scarcity", Contribution = 0.3 });
            e.TopInputs.Add(new CausalInput { Name = "to:r001", Contribution = 1 });
            view.Log.Add(e);
            var root = new VisualElement();
            var window = new CauseWindow(ChronicleTemplates.Parse(TemplateJson), new ChronicleNames(), () => view);
            window.Build(root);

            window.ShowEvent("a");

            var texts = root.Query<Label>().ToList().Select(l => l.text).ToList();
            CollectionAssert.Contains(texts, "크게 기여한 것: 원한 0.42 · 끝난 방식: 정복");
            Assert.IsFalse(texts.Any(t => t.Contains("Scarcity") || t.Contains("to:") || t.Contains("mode:")), string.Join(" | ", texts));
        }

        [Test]
        public void PrunedCause_ShowsTheEndNote()
        {
            var (window, _, _) = Make(Ev("a", "war.declared", -218, new[] { "gone" }, "rome"));

            window.ShowEvent("a");

            Assert.AreEqual(0, window.CauseCount);
            Assert.IsTrue(window.EndNoteShown);
            Assert.AreEqual("기록이 여기서 끝납니다", CauseWindow.EndNote);
        }

        [Test]
        public void Window_sits_below_the_top_bar()
        {
            var root = new VisualElement();
            new CauseWindow(ChronicleTemplates.Parse(TemplateJson), new ChronicleNames(), () => new FakeView()).Build(root);

            Assert.AreEqual(64f, root[0].style.top.value.value, 1e-4);
        }

        [Test]
        public void Tip_shows_the_event_its_inputs_and_causes_without_opening()
        {
            var (window, view, _) = Make(
                Ev("a", "war.declared", -218, new[] { "b" }, "rome", "carthage"),
                Ev("b", "war.conquest", -241, new string[0], "rome", "carthage"));

            var tip = window.Tip(view.Event("a"));

            Assert.AreEqual("원인", tip.Title);
            StringAssert.Contains("기원전 218년", tip.Text);
            StringAssert.Contains("원한 0.42", tip.Note);
            StringAssert.Contains("원한 때문에 로마가 카르타고에 전쟁을 선포.", tip.Note);
            StringAssert.Contains("기원전 241년", tip.Note);
            Assert.IsFalse(window.IsOpen);
        }

        private static CausalEvent Declared(params (string Name, double Contribution)[] inputs)
        {
            var e = new CausalEvent { Id = "a", Kind = "war.declared", Time = -218 };
            e.TopInputs.Add(new CausalInput { Name = "civ:rome", Contribution = 1 });
            e.TopInputs.Add(new CausalInput { Name = "civ:carthage", Contribution = 1 });
            foreach (var (name, contribution) in inputs)
            {
                e.TopInputs.Add(new CausalInput { Name = name, Contribution = contribution });
            }

            return e;
        }

        private static string Reason(CausalEvent e)
        {
            var names = new ChronicleNames { Civ = id => id == "rome" ? "로마" : id == "carthage" ? "카르타고" : id };
            return CauseWindow.Reason(e, ChronicleTemplates.Parse(TemplateJson), names);
        }

        [Test]
        public void Reason_gives_the_phrase_of_a_known_input_and_ends_with_the_event()
        {
            Assert.AreEqual("식량이 부족해서 로마가 카르타고에 전쟁을 선포.", Reason(Declared(("Scarcity", 0.3))));
        }

        [Test]
        public void Reason_of_an_input_without_a_phrase_falls_back_to_its_name()
        {
            Assert.AreEqual("원한 때문에 로마가 카르타고에 전쟁을 선포.", Reason(Declared(("grudge", 0.42))));
        }

        [Test]
        public void Reason_takes_the_three_biggest_phrased_inputs_biggest_first()
        {
            var e = Declared(("Scarcity", 0.9), ("Greed", 0.1), ("Religion", 0.5), ("Revenge", 0.05));

            Assert.AreEqual("식량이 부족해서, 신앙이 서로 달라서, 상대보다 힘이 훨씬 세서 로마가 카르타고에 전쟁을 선포.", Reason(e));
        }

        [Test]
        public void Reason_puts_a_smaller_phrased_input_ahead_of_a_bigger_unphrased_one()
        {
            Assert.AreEqual("식량이 부족해서 로마가 카르타고에 전쟁을 선포.", Reason(Declared(("grudge", 5), ("Scarcity", 0.1))));
        }

        [Test]
        public void Reason_uses_a_phrase_only_for_the_sign_it_describes()
        {
            Assert.AreEqual("비가 적게 내려서 로마가 카르타고에 전쟁을 선포.", Reason(Declared(("dry", 0.2), ("variability", -0.3))));
            Assert.AreEqual("모욕을 주고받아서 로마가 카르타고에 전쟁을 선포.", Reason(Declared(("Insult", -0.4))));
            Assert.IsNull(Reason(Declared(("Religion", -0.5))));
            Assert.IsNull(Reason(Declared(("grudge", -0.4))));
        }

        [Test]
        public void Reason_is_null_without_named_inputs()
        {
            Assert.IsNull(Reason(Declared(("unknown_input", 0.5))));
            Assert.IsNull(Reason(Declared(("Scarcity", 0))));
            Assert.IsNull(Reason(Declared(("culture", -1))));
        }

        [Test]
        public void RegionOf_UsesTheEventsCellElseTheBiggestCellOfTheFirstCiv()
        {
            var world = new WorldFrame
            {
                Regions = new[]
                {
                    new RegionSummary { Id = "r1", OwnerCivId = "rome", Population = 5 },
                    new RegionSummary { Id = "r2", OwnerCivId = "rome", Population = 9 },
                    new RegionSummary { Id = "r3", OwnerCivId = "carthage", Population = 50 },
                },
            };
            var e = Ev("a", "war.declared", -218, new string[0], "rome", "carthage");

            Assert.AreEqual("r2", CauseWindow.RegionOf(e, world));
            e.RegionId = "r9";
            Assert.AreEqual("r9", CauseWindow.RegionOf(e, world));
            Assert.IsNull(CauseWindow.RegionOf(Ev("b", "x", 0, new string[0]), world));
        }
    }
}
