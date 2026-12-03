using System.Collections.Generic;
using System.Linq;
using Earth.Chronicle;
using Earth.Contracts.Causality;
using Earth.Contracts.Render;
using Earth.Contracts.World;
using Earth.Geo;
using Earth.Stage;
using ChronicleLog = Earth.Chronicle.Chronicle;

namespace Earth.Unity
{
    /// <summary>The chronicle and the people's feed of the one country the player has selected.</summary>
    public sealed class CountryNews
    {
        private readonly ChronicleTemplates _templates;
        private readonly ChronicleNames _names;
        private readonly Dictionary<string, string> _owners = new Dictionary<string, string>();

        // Per cell map: the ids of the cells that touch the sea (ocean = id 0 on the pixel grid) and each cell's latitude.
        private static CellMap _mapOf;
        private static HashSet<string> _coastal;
        private static Dictionary<string, double> _latitude;

        public CountryNews(ChronicleTemplates t, ResidentNames r, ChronicleNames n, long seed)
        {
            _templates = t;
            _names = n;
            Feed = new MoodFeed(t, r, n, seed);
        }

        /// <summary>Null until a country is selected.</summary>
        public string CivId { get; private set; }

        public ChronicleLog Chronicle { get; private set; }

        public MoodFeed Feed { get; }

        /// <summary>True while the details window is open for <see cref="CivId"/>: only then do new events queue in <see cref="Feed"/>.</summary>
        public bool FeedOpen { get; private set; }

        /// <summary>The sentence of one event in the selected country's words (its role), or the neutral one when the country is not tagged.</summary>
        public string EventSentence(CausalEvent e)
        {
            return CivId != null && CivTagReader.CivsOf(e).Contains(CivId)
                ? Narration.ForCiv(e, CivId, 1, _templates, _names)
                : Narration.Neutral(e, _templates, _names);
        }

        /// <summary>Builds the chronicle from the log (once per selection; scans the whole log). Same country: nothing.</summary>
        public void Select(string civId, IRenderView view)
        {
            if (civId == CivId)
            {
                return;
            }

            CivId = civId;
            FeedOpen = false;
            Chronicle = new ChronicleLog(civId, _templates, _names);
            Chronicle.Add(view.CivEvents(civId));
        }

        /// <summary>Nobody looks at a country any more (free land selected): the chronicle and feed work stops.</summary>
        public void Clear()
        {
            CivId = null;
            Chronicle = null;
            FeedOpen = false;
        }

        /// <summary>Call when the details window opens for the selected country: restarts the feed (prefilled from the chronicle) and lets new events queue.</summary>
        public void OpenFeed(FeedSituation situation)
        {
            Feed.Open(CivId, Chronicle.Lines, situation);
            FeedOpen = true;
        }

        /// <summary>Call when the details window closes: new events stop queuing for the feed (the chronicle still follows).</summary>
        public void CloseFeed()
        {
            FeedOpen = false;
        }

        /// <summary>Adds the events recorded since the last call to the chronicle and queues them for the feed. Nothing selected: nothing.</summary>
        public void Absorb(IReadOnlyList<CausalEvent> newEvents, IRenderView view)
        {
            if (CivId == null || newEvents.Count == 0)
            {
                return;
            }

            Chronicle.Add(newEvents);
            if (!FeedOpen)
            {
                return;
            }

            // The owner table is filled (into one reused dictionary) only when an untagged event asks for it.
            var filled = false;
            Feed.Offer(newEvents, id =>
            {
                if (!filled)
                {
                    Fill(_owners, view);
                    filled = true;
                }

                return _owners.TryGetValue(id, out var owner) ? owner : null;
            });
        }

        /// <summary><see cref="Situation"/> of the selected country, with its chronicle lines for recall.</summary>
        public FeedSituation SituationNow(IRenderView view, CellMap cells, StageCulture culture, bool inCountry, double stageYears)
        {
            var s = Situation(view, CivId, cells, culture, inCountry, stageYears);
            s.Chronicle = Chronicle.Lines;
            return s;
        }

        /// <summary>
        /// What the feed needs to know now. Cells = the country's land (variables from the region frames); Coastal = the cell touches
        /// the sea on the cell map; Southern = cell centre south of the equator; war / trade = an army / caravan marker of the country
        /// or heading into its land. The chronicle is left empty here (see <see cref="SituationNow"/>).
        /// </summary>
        public static FeedSituation Situation(IRenderView view, string civId, CellMap cells, StageCulture culture, bool inCountry, double stageYears)
        {
            Prepare(cells);
            var year = inCountry ? stageYears : view.World.Year;
            var owners = Owners(view);
            var stage = CivStage.Prehistory;
            foreach (var civ in view.World.Civs)
            {
                if (civ.Id == civId)
                {
                    stage = civ.Stage;
                }
            }

            var land = new List<FeedCell>();
            foreach (var region in view.World.Regions)
            {
                if (region.OwnerCivId != civId)
                {
                    continue;
                }

                var state = view.Region(region.Id)?.State;
                double Var(CoreVariable v) => state != null && state.Variables.TryGetValue(v, out var x) ? x : 0.5;
                land.Add(new FeedCell
                {
                    RegionId = region.Id,
                    CultureId = culture.CultureId(civId, region.Id, year),
                    Food = Var(CoreVariable.Food),
                    Stability = Var(CoreVariable.Stability),
                    Faith = Var(CoreVariable.Faith),
                    Military = Var(CoreVariable.Military),
                    Trade = Var(CoreVariable.Trade),
                    Population = state?.Population ?? region.Population,
                    Coastal = _coastal.Contains(region.Id),
                    Southern = _latitude.TryGetValue(region.Id, out var lat) && lat < 0,
                });
            }

            bool Mine(Marker m) => m.CivId == civId || (owners.TryGetValue(m.ToRegionId, out var to) && to == civId);
            var atWar = false;
            var hasTrade = false;
            foreach (var marker in view.Markers)
            {
                atWar |= marker.Kind == MarkerKind.Army && Mine(marker);
                hasTrade |= marker.Kind == MarkerKind.Caravan && Mine(marker);
            }

            return new FeedSituation
            {
                Stage = stage,
                InCountry = inCountry,
                AtWar = atWar,
                HasTrade = hasTrade,
                Year = year,
                ClockMinutes = (long)(stageYears * StageClock.MinutesPerYear),
                Cells = land,
            };
        }

        /// <summary>Region id to the id of the civ that owns it (unowned regions left out).</summary>
        public static Dictionary<string, string> Owners(IRenderView view)
        {
            var owners = new Dictionary<string, string>();
            Fill(owners, view);
            return owners;
        }

        private static void Fill(Dictionary<string, string> owners, IRenderView view)
        {
            owners.Clear();
            foreach (var region in view.World.Regions)
            {
                if (region.OwnerCivId != null)
                {
                    owners[region.Id] = region.OwnerCivId;
                }
            }
        }

        // A cell is coastal when one of its pixels has a sea pixel (id 0) to its left, right, above or below. Done once per map.
        private static void Prepare(CellMap cells)
        {
            if (_mapOf == cells)
            {
                return;
            }

            var coastal = new HashSet<string>();
            var w = cells.Width;
            var h = cells.Height;
            var ids = cells.Ids;
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var id = ids[y * w + x];
                    if (id == 0 || id > cells.Cells.Count)
                    {
                        continue;
                    }

                    var sea = ids[y * w + (x + 1) % w] == 0 || ids[y * w + (x + w - 1) % w] == 0
                        || (y > 0 && ids[(y - 1) * w + x] == 0) || (y < h - 1 && ids[(y + 1) * w + x] == 0);
                    if (sea)
                    {
                        coastal.Add(cells.Cells[id - 1].Id);
                    }
                }
            }

            var latitude = new Dictionary<string, double>();
            foreach (var cell in cells.Cells)
            {
                latitude[cell.Id] = cell.Lat;
            }

            _coastal = coastal;
            _latitude = latitude;
            _mapOf = cells;
        }
    }
}
