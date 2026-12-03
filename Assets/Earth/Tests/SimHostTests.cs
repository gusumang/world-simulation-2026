using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Earth.Unity.Tests
{
    public class SimHostTests
    {
        private static SimHost NewHost(double testTickYears = 0)
        {
            return new SimHost(EarthData.LoadCells(), EarthData.LoadAdjacencyJson(), EarthData.LoadRail(), 1, testTickYears);
        }

        private static bool AnyOwner(SimHost host)
        {
            return host.View.World.Regions.Any(r => r.OwnerCivId != null);
        }

        /// <summary>Steps until a region has an owner, at most 3000 ticks.</summary>
        private static void RunUntilOwned(SimHost host)
        {
            while (host.Ticks < 3000 && !AnyOwner(host))
            {
                host.Step(50, 1e9);
            }
        }

        [Test]
        public void View_HasOneRegionPerCell()
        {
            var cells = EarthData.LoadCells();
            var host = new SimHost(cells, EarthData.LoadAdjacencyJson(), EarthData.LoadRail(), 1);
            Assert.AreEqual(cells.Cells.Count, host.View.World.Regions.Count);
            Assert.AreEqual("r000", host.View.World.Regions[0].Id);
        }

        [Test]
        public void Step_AdvancesAndRecaptures()
        {
            var host = NewHost();
            var seq = host.View.Seq;
            Assert.AreEqual(5, host.Step(5, 1e9));
            Assert.AreEqual(5, host.Ticks);
            Assert.AreEqual(seq + 1, host.View.Seq);
        }

        [Test]
        public void Hold_StepIsOneHour()
        {
            var host = NewHost();
            host.Hold("r000");
            var before = host.NowYears;
            Assert.AreEqual(1, host.Step(1, 1e9));
            Assert.AreEqual(0, host.Ticks);
            Assert.AreEqual(1.0 / 8760, host.NowYears - before, 1e-9);
        }

        [Test]
        public void Release_FinishesTickThenWholeTicks()
        {
            var host = NewHost();
            host.Hold("r000");
            host.Step(3, 1e9);
            host.Release("r000");
            host.Step(1, 1e9);
            Assert.AreEqual(1, host.Ticks);
            host.Step(1, 1e9);
            Assert.AreEqual(2, host.Ticks);
        }

        [Test]
        public void Hold_Release_Hold_Again()
        {
            var host = NewHost();
            host.Hold("r000");
            host.Step(2, 1e9);
            host.Release("r000");
            Assert.DoesNotThrow(() => host.Hold("r000"));
        }

        [Test]
        public void Step_BudgetStillRunsOneTick()
        {
            Assert.AreEqual(1, NewHost().Step(100, 0));
        }

        [Test]
        public void Civs_AppearWithinRun()
        {
            var host = NewHost();
            RunUntilOwned(host);
            Assert.IsTrue(AnyOwner(host), "no region got an owner in " + host.Ticks + " ticks");
        }

        [Test]
        public void TestTickYears_ReachesRomeAndHan()
        {
            var host = NewHost(10);
            bool RomeOrHan() => host.View.World.Civs.Any(c => c.Id == "rome" || c.Id == "han");
            while (host.View.World.Year < 0 && !RomeOrHan())
            {
                host.Step(100, 1e9);
            }

            Assert.IsTrue(RomeOrHan(), "year " + host.View.World.Year.ToString("F0") + " civs: " + string.Join(",", host.View.World.Civs.Select(c => c.Id)));
        }

        [Test]
        public void Take_new_events_returns_every_event_of_several_steps_once()
        {
            var host = NewHost();
            var taken = new List<Earth.Contracts.Causality.CausalEvent>();
            for (var i = 0; i < 60 && taken.Count == 0; i++)
            {
                // Several steps and only then one take: nothing recorded in between may be lost.
                host.Step(20, 1e9);
                host.Step(20, 1e9);
                taken.AddRange(host.TakeNewEvents());
            }

            Assert.IsNotEmpty(taken);
            Assert.IsEmpty(host.TakeNewEvents());
            Assert.AreEqual(taken.Count, taken.Select(e => e.Id).Distinct().Count());
        }

        [Test]
        public void Owners_Change()
        {
            var host = NewHost();
            RunUntilOwned(host);
            var changed = new HashSet<long>();
            for (var i = 0; i < 10; i++)
            {
                host.Step(50, 1e9);
                foreach (var region in host.View.World.Regions)
                {
                    changed.Add(region.ChangedSeq);
                }
            }

            Assert.GreaterOrEqual(changed.Count, 2);
            UnityEngine.Debug.Log("SimHost LastTickMs=" + host.LastTickMs.ToString("F2") + " ticks=" + host.Ticks + " year=" + host.View.World.Year.ToString("F1"));
        }
    }
}
