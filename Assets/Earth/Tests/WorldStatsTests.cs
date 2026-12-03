using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.World;
using NUnit.Framework;

namespace Earth.Unity.Tests
{
    public class WorldStatsTests
    {
        private static CivTotals Civ(string id, int stage, double pop, int regions, double? military = null)
        {
            return new CivTotals(id, stage, pop, regions, military);
        }

        [Test]
        public void Score_formula()
        {
            var scores = WorldStats.Scores(new[] { Civ("B", 0, 50, 5, 0.0), Civ("A", 5, 100, 10, 1.0) });

            Assert.AreEqual(2, scores.Count);
            Assert.AreEqual(("A", 100), scores[0]);
            Assert.AreEqual(("B", 30), scores[1]);
        }

        [Test]
        public void Score_without_traits_has_no_military()
        {
            var scores = WorldStats.Scores(new[] { Civ("A", 5, 100, 10, null) });

            Assert.AreEqual(85, scores[0].Score);
        }

        [Test]
        public void Score_ties_break_by_id()
        {
            var scores = WorldStats.Scores(new[] { Civ("b", 1, 10, 1), Civ("a", 1, 10, 1) });

            Assert.AreEqual("a", scores[0].Id);
            Assert.AreEqual("b", scores[1].Id);
        }

        [Test]
        public void Leaders_pick_highest_and_lowest_stage_then_score()
        {
            var civs = new[] { Civ("a", 3, 10, 1), Civ("b", 3, 20, 2), Civ("c", 1, 5, 1), Civ("d", 1, 1, 1) };
            var scores = WorldStats.Scores(civs);

            var (leader, laggard) = WorldStats.Leaders(civs, scores);

            Assert.AreEqual("b", leader);
            Assert.AreEqual("d", laggard);
        }

        [Test]
        public void Leaders_with_no_civs_is_empty()
        {
            var (leader, laggard) = WorldStats.Leaders(new CivTotals[0], new (string, int)[0]);

            Assert.IsNull(leader);
            Assert.IsNull(laggard);
        }

        [Test]
        public void Leaders_with_one_civ_is_the_same_civ()
        {
            var civs = new[] { Civ("a", 2, 10, 1) };

            var (leader, laggard) = WorldStats.Leaders(civs, WorldStats.Scores(civs));

            Assert.AreEqual("a", leader);
            Assert.AreEqual("a", laggard);
        }

        [Test]
        public void Traits_has_19_rows_in_order()
        {
            var state = new CivState { Id = "a" };
            state.PoliticalSystem.Form = "monarchy";

            var rows = WorldStats.Traits(state);

            Assert.AreEqual(19, rows.Count);
            CollectionAssert.AreEqual(
                new[]
                {
                    "centralization", "participation", "legitimacy",
                    "hierarchy", "ruleOfLaw", "tolerance", "pressFreedom", "literacy",
                    "agrarian", "commerce", "industry", "stateControl",
                    "professionalism", "mobilization",
                    "expansionism", "openness",
                    "warTrauma", "humiliation", "prosperity",
                },
                rows.Select(r => r.Key).ToArray());
            Assert.IsTrue(rows.All(r => !string.IsNullOrEmpty(r.Caption)));
        }

        [Test]
        public void Traits_without_form_is_empty()
        {
            Assert.AreEqual(0, WorldStats.Traits(new CivState { Id = "a" }).Count);
        }

        [Test]
        public void Trend_threshold()
        {
            Assert.AreEqual(0, WorldStats.Trend(0.50, 0.504));
            Assert.AreEqual(1, WorldStats.Trend(0.50, 0.506));
            Assert.AreEqual(-1, WorldStats.Trend(0.50, 0.494));
            Assert.AreEqual(0, WorldStats.Trend(null, 0.9));
        }

        [Test]
        public void PopulationLog_thins_to_1000_keeping_ends()
        {
            var log = new PopulationLog();
            for (var year = 1; year <= 2000; year++)
            {
                log.Add(year, year, 0);
            }

            Assert.AreEqual(1000, log.Points.Count);
            Assert.AreEqual(1, log.Points[0].Year);
            Assert.AreEqual(2000, log.Points[log.Points.Count - 1].Year);
        }

        [Test]
        public void PopulationLog_same_year_ignored_and_era_starts()
        {
            var log = new PopulationLog();
            log.Add(10, 100, 2);
            log.Add(10, 200, 2);
            log.Add(20, 100, 3);

            Assert.AreEqual(2, log.Points.Count);
            Assert.AreEqual(100, log.Points[0].Population);
            CollectionAssert.AreEqual(new[] { (10, 2), (20, 3) }, log.EraStarts.ToArray());
        }

        [Test]
        public void PopulationLog_last_change()
        {
            var log = new PopulationLog();
            Assert.IsNull(log.LastChange);
            log.Add(1, 100, 0);
            Assert.IsNull(log.LastChange);
            log.Add(2, 110, 0);

            Assert.AreEqual(0.1, log.LastChange.Value, 1e-9);
        }

        [Test]
        public void TraitMemory_shifts_only_when_year_changes()
        {
            var memory = new TraitMemory();
            memory.Update("a", 1, new[] { new TraitRow("k", "c", 0.4) });
            Assert.IsNull(memory.Previous("a", "k"));

            memory.Update("a", 1, new[] { new TraitRow("k", "c", 0.9) });
            Assert.IsNull(memory.Previous("a", "k"));

            memory.Update("a", 2, new[] { new TraitRow("k", "c", 0.6) });
            Assert.AreEqual(0.9, memory.Previous("a", "k").Value, 1e-9);

            memory.Update("a", 2, new[] { new TraitRow("k", "c", 0.1) });
            Assert.AreEqual(0.9, memory.Previous("a", "k").Value, 1e-9);
        }

        [Test]
        public void TraitMemory_keep_drops_others()
        {
            var memory = new TraitMemory();
            memory.Update("a", 1, new[] { new TraitRow("k", "c", 0.4) });
            memory.Update("b", 1, new[] { new TraitRow("k", "c", 0.4) });
            memory.Update("a", 2, new[] { new TraitRow("k", "c", 0.5) });
            memory.Update("b", 2, new[] { new TraitRow("k", "c", 0.5) });

            memory.Keep(new[] { "a" });

            Assert.IsNotNull(memory.Previous("a", "k"));
            Assert.IsNull(memory.Previous("b", "k"));
        }

        [Test]
        public void Averages_are_means_over_the_civs_that_have_the_value()
        {
            var averages = WorldStats.Averages(new[]
            {
                new[] { ("법치", 0.2), ("식량", 1.0) },
                new[] { ("법치", 0.4) },
            });

            Assert.AreEqual(0.3, averages["법치"], 1e-9);
            Assert.AreEqual(1.0, averages["식량"], 1e-9);
        }

        [Test]
        public void Against_average_is_high_low_and_equal_is_high()
        {
            Assert.AreEqual("세계 평균보다 높음", WorldStats.AgainstAverage(0.6, 0.5));
            Assert.AreEqual("세계 평균보다 낮음", WorldStats.AgainstAverage(0.4, 0.5));
            Assert.AreEqual("세계 평균보다 높음", WorldStats.AgainstAverage(0.5, 0.5));
        }

        [Test]
        public void Shown_population_is_the_sim_before_1700_about_8_3_billion_in_2026_then_frozen()
        {
            var shown = new ShownPopulation();
            shown.Update(1500, 3e8);
            Assert.AreEqual(3e8, shown.Shown(3e8), 1);

            shown.Update(2026, 2e9);
            Assert.AreEqual(8.3e9, shown.Shown(2e9), 1e6);
            Assert.AreEqual(8.3e9 / 4, shown.Shown(5e8), 1e6);  // a country keeps its share

            shown.Update(2100, 4e9);
            Assert.AreEqual(8.3e9 * 2, shown.Shown(4e9), 1e6);  // after 2026 the sim's own growth shows
        }

        [Test]
        public void Shown_population_leans_toward_the_real_curve_between_1700_and_2026()
        {
            var shown = new ShownPopulation();
            shown.Update(1863, 1e9);
            var halfway = shown.Shown(1e9);
            Assert.Greater(halfway, 1e9);
            Assert.Less(halfway, ShownPopulation.RealWorld(1863));
        }
    }
}
