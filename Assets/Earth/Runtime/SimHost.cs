using System.Collections.Generic;
using System.Diagnostics;
using Earth.Contracts.Causality;
using Earth.Contracts.Rail;
using Earth.Contracts.Render;
using Earth.Contracts.Time;
using Earth.Contracts.World;
using Earth.Core.Render;
using Earth.Core.Sim;
using Earth.Core.Social;
using Earth.Core.Wars;
using Earth.Core.World;
using Earth.Geo;

namespace Earth.Unity
{
    /// <summary>Runs the core on the generated cells, pulled by the history rail. The only place that touches the simulation; the screen reads <see cref="View"/>.</summary>
    public sealed class SimHost
    {
        private const double StartTechnology = 0.05;

        private readonly Simulation _sim;
        private readonly SimOptions _options;
        private readonly List<CausalEvent> _newEvents = new List<CausalEvent>();

        /// <param name="testTickYears">Above 0: every tick is this many years (for checking on screen only); 0: the default tick band table.</param>
        public SimHost(CellMap cells, string adjacencyJson, RailData rail, long seed, double testTickYears = 0)
        {
            _options = new SimOptions
            {
                Seed = seed,
                Adjacency = WorldAdjacency.FromJson(adjacencyJson, "adjacency.json"),
                EmergentCivs = true,
                Traits = true,
                Endings = true,
                RequireContact = true,
                TickBands = testTickYears > 0 ? new[] { new TickBand(double.PositiveInfinity, testTickYears, "시험 틱") } : SimOptions.DefaultTickBands(),
                // A held region (the region stage) runs one sotick (one game hour) per Step.
                SocialRules = true,
                Social = new SocialConfig { MaxSoTicksPerStep = 1 },
            };
            var world = WorldFactory.CreateDemo(seed, cells.Cells.Count, TimeConfig.Default());
            foreach (var region in world.Regions.Values)
            {
                // The start the rail was measured with (docs/graphics-stages.md §5); the demo's 0.5 lets emergent civs take every cell first.
                region.Variables[CoreVariable.Technology] = StartTechnology;
            }

            _sim = new Simulation(world, rail, _options);
            View = RenderSnapshot.Capture(_sim.World, _options, null);
        }

        /// <summary>Rail events the player is asked about; every other pause is answered Keep.</summary>
        public HashSet<string> AskAbout { get; } = new HashSet<string>();

        /// <summary>The asked event the world now waits on (a rail event id), or null. No Step runs until <see cref="Answer"/>.</summary>
        public string Waiting => Asked()?.RailEventId;

        /// <summary>Answers the waiting event: let it happen, or erase it from history.</summary>
        public void Answer(bool cancel)
        {
            var pause = Asked();
            if (pause != null)
            {
                _sim.ResolvePause(pause.Id, cancel ? PauseAnswer.Cancel : PauseAnswer.Keep);
                AskAbout.Remove(pause.RailEventId);
            }
        }

        private PauseRequest Asked()
        {
            foreach (var pause in _sim.PendingPauses)
            {
                if (pause.Kind == PauseKind.DecisionPoint && pause.RailEventId != null && AskAbout.Contains(pause.RailEventId))
                {
                    return pause;
                }
            }

            return null;
        }

        /// <summary>The last snapshot.</summary>
        public IRenderView View { get; private set; }

        public long Ticks => _sim.TicksDone;

        /// <summary>Banner name of the tick band the world is in (empty when the schedule has no bands).</summary>
        public string BandName => _sim.CurrentBandName ?? "";

        public double LastTickMs { get; private set; }

        public bool Finished => _sim.IsFinished;

        /// <summary>The world's time now, including the soticks run into the current tick.</summary>
        public double NowYears => _sim.World.Year + _sim.World.TickCursorYears;

        /// <summary>Length of one Step while a region is held.</summary>
        public double SoTickYears => _options.Social.SoTickYears;

        /// <summary>Every event recorded by the Steps since the last call, in log order, once each; empties the store. Call once a frame.</summary>
        public IReadOnlyList<CausalEvent> TakeNewEvents()
        {
            if (_newEvents.Count == 0)
            {
                return System.Array.Empty<CausalEvent>();
            }

            var taken = _newEvents.ToArray();
            _newEvents.Clear();
            return taken;
        }

        /// <summary>Keeps the region's residents; from now on each Step is one sotick.</summary>
        public void Hold(string regionId)
        {
            ResidentEngine.Hold(_sim.World, _options, regionId);
        }

        /// <summary>Lets the region go; the next Step finishes the current tick.</summary>
        public void Release(string regionId)
        {
            ResidentEngine.Release(_sim.World, regionId);
        }

        /// <summary>
        /// Runs up to <paramref name="maxTicks"/> ticks, stopping once <paramref name="budgetMs"/> is used (always at
        /// least one tick). Returns the ticks run; when any ran, <see cref="View"/> is a new snapshot.
        /// </summary>
        public int Step(int maxTicks, double budgetMs)
        {
            var watch = Stopwatch.StartNew();
            var done = 0;
            while (done < maxTicks && !_sim.IsFinished && Waiting == null)
            {
                while (_sim.IsPaused && Waiting == null)
                {
                    _sim.ResolvePause(_sim.PendingPauses[0].Id, false);
                }

                var before = watch.Elapsed.TotalMilliseconds;
                _sim.Step();
                done++;
                LastTickMs = watch.Elapsed.TotalMilliseconds - before;
                if (watch.Elapsed.TotalMilliseconds >= budgetMs)
                {
                    break;
                }
            }

            if (done > 0)
            {
                View = RenderSnapshot.Capture(_sim.World, _options, View);
                _newEvents.AddRange(View.NewEvents);
            }

            return done;
        }
    }
}
