using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;
using Earth.Contracts.Render;
using Earth.Contracts.World;
using NUnit.Framework;

namespace Earth.Unity.Tests
{
    public class CivDetailInfoTests
    {
        private static readonly TraitNames Names = TraitNames.Parse(
            "{\"political\":[{\"id\":\"kingdom\",\"nameKo\":\"왕정\"}],\"military\":[{\"id\":\"levy\",\"nameKo\":\"징집민\"}]}",
            "{\"ideologies\":[{\"id\":\"divine_kingship\",\"nameKo\":\"왕권신수\"}]}",
            "{\"policies\":[{\"id\":\"free_trade\",\"nameKo\":\"자유무역\"}]}");

        private static readonly Dictionary<string, string> Owners = new Dictionary<string, string>
        {
            ["r1"] = "a", ["r2"] = "a", ["r3"] = "b", ["r4"] = "c", ["r5"] = null,
        };

        private static string OwnerOf(string region) => Owners.TryGetValue(region, out var o) ? o : null;

        private static string Name(string id) => id.ToUpperInvariant();

        private static (double, IReadOnlyDictionary<CoreVariable, double>) Cell(double population, double food)
        {
            return (population, new Dictionary<CoreVariable, double> { [CoreVariable.Food] = food });
        }

        private static CivDetailInfo Build(IReadOnlyList<(double, IReadOnlyDictionary<CoreVariable, double>)> cells, IReadOnlyList<Marker> markers, CivState civ = null, params CausalEvent[] events)
        {
            return CivDetailInfo.Build("a", civ ?? new CivState { Id = "a" }, cells, markers, events, OwnerOf, Name, Names);
        }

        private static CivDetailInfo.LandValue Land(CivDetailInfo info, string caption) => info.Land.Single(l => l.Caption == caption);

        [Test]
        public void Land_values_are_averaged_by_population()
        {
            var info = Build(new[] { Cell(300, 1.0), Cell(100, 0.2) }, new Marker[0]);
            Assert.AreEqual(0.8, Land(info, "식량").Value, 1e-9);
        }

        [Test]
        public void Land_without_population_is_a_plain_average_and_missing_variable_is_half()
        {
            var info = Build(new[] { Cell(0, 1.0), Cell(0, 0.5) }, new Marker[0]);
            Assert.AreEqual(0.75, Land(info, "식량").Value, 1e-9);
            Assert.AreEqual(0.5, Land(info, "신앙").Value, 1e-9);
        }

        [Test]
        public void Levels_use_the_thresholds_inclusively()
        {
            Assert.AreEqual(CivDetailInfo.Level.High, CivDetailInfo.LevelOf(0.65));
            Assert.AreEqual(CivDetailInfo.Level.Middle, CivDetailInfo.LevelOf(0.64));
            Assert.AreEqual(CivDetailInfo.Level.Middle, CivDetailInfo.LevelOf(0.36));
            Assert.AreEqual(CivDetailInfo.Level.Low, CivDetailInfo.LevelOf(0.35));
        }

        private static CausalEvent Ev(string id, string kind, string[] civs, params string[] causes)
        {
            var e = new CausalEvent { Id = id, Kind = kind };
            e.CauseIds.AddRange(causes);
            foreach (var c in civs)
            {
                e.TopInputs.Add(new CausalInput { Name = "civ:" + c });
            }

            return e;
        }

        private static string[] Wars(string civ, params CausalEvent[] events) => CivDetailInfo.ActiveWarEnemies(civ, events).ToArray();

        [Test]
        public void Declared_wars_list_the_other_side_both_ways()
        {
            var events = new[] { Ev("w1", "war.declared", new[] { "a", "b" }), Ev("w2", "war.declared", new[] { "c", "a" }) };
            CollectionAssert.AreEqual(new[] { "b", "c" }, Wars("a", events));
        }

        [Test]
        public void A_war_that_ended_is_not_active()
        {
            var events = new[] { Ev("w1", "war.declared", new[] { "a", "b" }), Ev("e1", "war.ended", new[] { "a", "b" }, "w1"), Ev("w2", "war.declared", new[] { "a", "c" }) };
            CollectionAssert.AreEqual(new[] { "c" }, Wars("a", events));
        }

        [Test]
        public void A_joined_war_has_the_other_lead_as_enemy()
        {
            var events = new[] { Ev("j1", "war.joined", new[] { "a", "b", "c" }, "w1") };
            CollectionAssert.AreEqual(new[] { "c" }, Wars("a", events));
            Assert.IsEmpty(Wars("a", events.Concat(new[] { Ev("e1", "war.ended", new[] { "b", "c" }, "w1") }).ToArray()));
        }

        [Test]
        public void A_joiner_sees_the_end_of_the_war_it_joined()
        {
            var joined = Ev("j1", "war.joined", new[] { "a", "b", "c" }, "w1");
            CollectionAssert.AreEqual(new[] { "c" }, Wars("a", joined));
            Assert.IsEmpty(Wars("a", joined, Ev("e1", "war.ended", new[] { "b", "c", "a" }, "w1")));
        }

        [Test]
        public void Someone_joining_against_us_is_an_enemy()
        {
            var events = new[] { Ev("w1", "war.declared", new[] { "b", "a" }), Ev("j1", "war.joined", new[] { "d", "b", "a" }, "w1") };
            CollectionAssert.AreEqual(new[] { "b", "d" }, Wars("a", events));
        }

        [Test]
        public void Trade_partners_are_the_other_end_of_a_caravan()
        {
            var markers = new[]
            {
                new Marker { Kind = MarkerKind.Caravan, CivId = "a", FromRegionId = "r1", ToRegionId = "r3" },
                new Marker { Kind = MarkerKind.Caravan, CivId = "c", FromRegionId = "r4", ToRegionId = "r2" },
                new Marker { Kind = MarkerKind.Caravan, CivId = "b", FromRegionId = "r3", ToRegionId = "r4" },
            };
            var info = Build(new[] { Cell(1, 0.5) }, markers);
            CollectionAssert.AreEqual(new[] { "B", "C" }, info.Trade);
        }

        [Test]
        public void Empty_ideologies_and_policies_say_none_and_the_none_ideology_too()
        {
            var civ = new CivState { Id = "a" };
            civ.Ideologies.Add("none");
            var traits = Build(new[] { Cell(1, 0.5) }, new Marker[0], civ).Traits.Single(g => g.Title == "이념과 정책");
            Assert.AreEqual("없음", traits.Rows.Single(r => r.Caption == "공식 이념").Text);
            Assert.AreEqual("없음", traits.Rows.Single(r => r.Caption == "정책").Text);
        }

        [Test]
        public void Known_ids_show_their_names_and_unknown_ones_say_unknown()
        {
            var civ = new CivState { Id = "a" };
            civ.PoliticalSystem.Form = "kingdom";
            civ.Military.Form = "no_such_form";
            civ.Ideologies.Add("divine_kingship");
            civ.Policies.Add("free_trade");
            civ.Policies.Add("mystery");
            var traits = Build(new[] { Cell(1, 0.5) }, new Marker[0], civ).Traits;
            string Text(string group, string caption) => traits.Single(g => g.Title == group).Rows.Single(r => r.Caption == caption).Text;
            Assert.AreEqual("왕정", Text("정치", "정치 형태"));
            Assert.AreEqual("알 수 없음", Text("군사", "군사 형태"));
            Assert.AreEqual("왕권신수", Text("이념과 정책", "공식 이념"));
            Assert.AreEqual("자유무역, 알 수 없음", Text("이념과 정책", "정책"));
        }

        [Test]
        public void Trait_numbers_have_a_bar_and_two_decimals()
        {
            var civ = new CivState { Id = "a" };
            civ.PoliticalSystem.Legitimacy = 0.756;
            var row = Build(new[] { Cell(1, 0.5) }, new Marker[0], civ).Traits[0].Rows.Single(r => r.Caption == "정통성");
            Assert.AreEqual("0.76", row.Text);
            Assert.AreEqual(0.756, row.Value.Value, 1e-9);
        }
    }
}
