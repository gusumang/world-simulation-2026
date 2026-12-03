using Earth.Contracts.Rail;
using Earth.Contracts.Time;
using Earth.Core.Render;
using Earth.Core.Sim;
using Earth.Core.World;
using NUnit.Framework;

namespace Earth.Unity.Tests
{
    public class DllSmokeTests
    {
        [Test]
        public void Core_RunsTenTicks()
        {
            var world = WorldFactory.CreateDemo(1, 12, TimeConfig.Default());
            var sim = new Simulation(world, new RailData(), new SimOptions { Seed = 1 });
            for (var i = 0; i < 10; i++)
            {
                sim.Step();
            }

            Assert.AreEqual(10, sim.TicksDone);
        }

        [Test]
        public void Snapshot_Captures()
        {
            var world = WorldFactory.CreateDemo(1, 12, TimeConfig.Default());
            var view = RenderSnapshot.Capture(world, new SimOptions { Seed = 1 }, null);
            Assert.AreEqual(12, view.World.Regions.Count);
        }

        [Test]
        public void Geo_LoadsCells()
        {
            Assert.That(EarthData.LoadCells().Cells.Count, Is.InRange(580, 630));
        }
    }
}
