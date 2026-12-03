using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Earth.Contracts.World;

namespace Earth.Unity
{
    /// <summary>What the score needs from one living civ. Stage 0..5; Military = mobilization x professionalism, null while traits are not set.</summary>
    public readonly struct CivTotals
    {
        public readonly string Id;
        public readonly int Stage;
        public readonly double Population;
        public readonly int Regions;
        public readonly double? Military;

        public CivTotals(string id, int stage, double population, int regions, double? military)
        {
            Id = id;
            Stage = stage;
            Population = population;
            Regions = regions;
            Military = military;
        }
    }

    public readonly struct TraitRow
    {
        public readonly string Key;
        public readonly string Caption;
        public readonly double Value;

        public TraitRow(string key, string caption, double value)
        {
            Key = key;
            Caption = caption;
            Value = value;
        }
    }

    /// <summary>Pure calculations behind the top bar, era bar and world status window (UI 2 design section 7).</summary>
    public static class WorldStats
    {
        private const double TrendThreshold = 0.005;

        /// <summary>Score 0..100: 100 x (0.35 population + 0.25 regions + 0.25 stage/5 + 0.15 military), each against the max of the given civs. Highest first, ties by id.</summary>
        public static IReadOnlyList<(string Id, int Score)> Scores(IReadOnlyList<CivTotals> civs)
        {
            var maxPopulation = civs.Count == 0 ? 0 : civs.Max(c => c.Population);
            var maxRegions = civs.Count == 0 ? 0 : civs.Max(c => c.Regions);
            return civs
                .Select(c =>
                {
                    var raw = 0.35 * Share(c.Population, maxPopulation)
                        + 0.25 * Share(c.Regions, maxRegions)
                        + 0.25 * c.Stage / 5.0
                        + 0.15 * (c.Military ?? 0);
                    return (c.Id, Score: (int)Math.Round(100 * raw, MidpointRounding.AwayFromZero));
                })
                .OrderByDescending(s => s.Score)
                .ThenBy(s => s.Id, StringComparer.Ordinal)
                .ToList();
        }

        private static double Share(double value, double max) => max > 0 ? value / max : 0;

        /// <summary>Leader = highest stage, then higher score; laggard = lowest stage, then lower score; ties by id. No civs = (null, null).</summary>
        public static (string Leader, string Laggard) Leaders(IReadOnlyList<CivTotals> civs, IReadOnlyList<(string Id, int Score)> scores)
        {
            if (civs.Count == 0)
            {
                return (null, null);
            }

            var scoreOf = scores.ToDictionary(s => s.Id, s => s.Score);
            var leader = civs
                .OrderByDescending(c => c.Stage)
                .ThenByDescending(c => scoreOf[c.Id])
                .ThenBy(c => c.Id, StringComparer.Ordinal)
                .First().Id;
            var laggard = civs
                .OrderBy(c => c.Stage)
                .ThenBy(c => scoreOf[c.Id])
                .ThenBy(c => c.Id, StringComparer.Ordinal)
                .First().Id;
            return (leader, laggard);
        }

        /// <summary>The 19 trait numbers in display order (the political form text excluded); empty while the civ's traits are not set.</summary>
        public static IReadOnlyList<TraitRow> Traits(CivState state)
        {
            if (state.PoliticalSystem.Form == "")
            {
                return new List<TraitRow>();
            }

            var p = state.PoliticalSystem;
            var s = state.Society;
            var e = state.Economy;
            var m = state.Military;
            var o = state.Outlook;
            var mem = state.Memory;
            return new List<TraitRow>
            {
                new TraitRow("centralization", "중앙집권", p.Centralization),
                new TraitRow("participation", "참여", p.Participation),
                new TraitRow("legitimacy", "정통성", p.Legitimacy),
                new TraitRow("hierarchy", "계층", s.Hierarchy),
                new TraitRow("ruleOfLaw", "법치", s.RuleOfLaw),
                new TraitRow("tolerance", "관용", s.Tolerance),
                new TraitRow("pressFreedom", "언론 자유", s.PressFreedom),
                new TraitRow("literacy", "문해율", s.Literacy),
                new TraitRow("agrarian", "농업", e.Agrarian),
                new TraitRow("commerce", "상업", e.Commerce),
                new TraitRow("industry", "공업", e.Industry),
                new TraitRow("stateControl", "국가 통제", e.StateControl),
                new TraitRow("professionalism", "전문성", m.Professionalism),
                new TraitRow("mobilization", "동원", m.Mobilization),
                new TraitRow("expansionism", "확장", o.Expansionism),
                new TraitRow("openness", "개방", o.Openness),
                new TraitRow("warTrauma", "전쟁 트라우마", mem.WarTrauma),
                new TraitRow("humiliation", "굴욕", mem.Humiliation),
                new TraitRow("prosperity", "번영", mem.Prosperity),
            };
        }

        /// <summary>A head count the Korean way: "12.4억" from 1억, "5,300만" from 1만, else the plain number.</summary>
        public static string People(double count)
        {
            if (Math.Round(count / 1e4) >= 1e4)
            {
                return (count / 1e8).ToString("0.#", CultureInfo.InvariantCulture) + "억";
            }

            return Math.Round(count) >= 1e4
                ? Math.Round(count / 1e4).ToString("N0", CultureInfo.InvariantCulture) + "만"
                : Math.Round(count).ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>The mean of each named value over the civs (one list per civ); a civ without a value is left out of that mean.</summary>
        public static Dictionary<string, double> Averages(IEnumerable<IEnumerable<(string Name, double Value)>> civs)
        {
            var sums = new Dictionary<string, (double Sum, int Count)>();
            foreach (var civ in civs)
            {
                foreach (var (name, value) in civ)
                {
                    sums.TryGetValue(name, out var s);
                    sums[name] = (s.Sum + value, s.Count + 1);
                }
            }

            return sums.ToDictionary(p => p.Key, p => p.Value.Sum / p.Value.Count);
        }

        /// <summary>The tooltip line of a value against the world average (equal counts as higher).</summary>
        public static string AgainstAverage(double value, double average) => value >= average ? "세계 평균보다 높음" : "세계 평균보다 낮음";

        /// <summary>+1 up, -1 down, 0 about the same (or no previous value).</summary>
        public static int Trend(double? previous, double now)
        {
            if (previous == null)
            {
                return 0;
            }

            var change = now - previous.Value;
            return change > TrendThreshold ? 1 : change < -TrendThreshold ? -1 : 0;
        }
    }

    /// <summary>
    /// SCREEN TRICK, NOT REAL DATA (user's call, 2026-12-02): the sim's head counts are only multiplied for display so the
    /// world shows about 8.3 billion in 2026. From 1700 the factor leans more and more toward a rough real world-population
    /// curve (fully at 2026); after the world passes 2026 the factor stays as it was. Before 1700 the sim numbers show as they
    /// are. Countries take the same factor, so their shares and ranks do not change. The sim itself never sees this.
    /// </summary>
    public sealed class ShownPopulation
    {
        public const double RampFrom = 1700, RampTo = 2026;

        // Rough real world population (year, people), only to aim the trick; read between points on a log scale.
        private static readonly (double Year, double People)[] Real =
        {
            (1700, 6.0e8), (1800, 9.9e8), (1900, 1.65e9), (1950, 2.5e9), (1975, 4.1e9), (2000, 6.1e9), (2026, 8.3e9),
        };

        private double? _frozen;

        /// <summary>The one the screen uses; GlobeBootstrap makes a new one per game.</summary>
        public static ShownPopulation Screen { get; set; } = new ShownPopulation();

        /// <summary>The factor the screen multiplies head counts by; 1 until the first <see cref="Update"/>.</summary>
        public double Scale { get; private set; } = 1;

        /// <summary>Sets <see cref="Scale"/> for this year from the sim's world total.</summary>
        public void Update(double year, double simWorld)
        {
            if (_frozen != null)
            {
                Scale = _frozen.Value;
                return;
            }

            if (year < RampFrom || simWorld <= 0)
            {
                Scale = 1;
                return;
            }

            var w = Math.Min(1, (year - RampFrom) / (RampTo - RampFrom));
            Scale = Math.Pow(RealWorld(Math.Min(year, RampTo)) / simWorld, w);
            if (year >= RampTo)
            {
                _frozen = Scale;
            }
        }

        /// <summary>The head count to show for a sim head count.</summary>
        public double Shown(double simPeople) => simPeople * Scale;

        /// <summary>The rough real world population of a year from 1700 to 2026 (clamped to the ends).</summary>
        public static double RealWorld(double year)
        {
            if (year <= Real[0].Year)
            {
                return Real[0].People;
            }

            for (var i = 1; i < Real.Length; i++)
            {
                if (year <= Real[i].Year)
                {
                    var t = (year - Real[i - 1].Year) / (Real[i].Year - Real[i - 1].Year);
                    return Math.Exp(Math.Log(Real[i - 1].People) + t * (Math.Log(Real[i].People) - Math.Log(Real[i - 1].People)));
                }
            }

            return Real[Real.Length - 1].People;
        }
    }

    /// <summary>Total population per world year seen by the screen. At 2,000 points every other point goes, leaving 1,000 (first and last kept).</summary>
    public sealed class PopulationLog
    {
        private const int MaxPoints = 2000;

        private readonly List<(int Year, double Population)> _points = new List<(int, double)>();
        private readonly List<(int Year, int Stage)> _eraStarts = new List<(int, int)>();

        public IReadOnlyList<(int Year, double Population)> Points => _points;

        public IReadOnlyList<(int Year, int Stage)> EraStarts => _eraStarts;

        /// <summary>Ratio change over the last two points; null with fewer than two points.</summary>
        public double? LastChange
        {
            get
            {
                if (_points.Count < 2)
                {
                    return null;
                }

                var before = _points[_points.Count - 2].Population;
                return before > 0 ? (_points[_points.Count - 1].Population - before) / before : (double?)null;
            }
        }

        public void Add(int year, double population, int topStage)
        {
            if (_points.Count > 0 && _points[_points.Count - 1].Year == year)
            {
                return;
            }

            _points.Add((year, population));
            if (_eraStarts.Count == 0 || _eraStarts[_eraStarts.Count - 1].Stage != topStage)
            {
                _eraStarts.Add((year, topStage));
            }

            if (_points.Count >= MaxPoints)
            {
                Thin();
            }
        }

        // Keeps the even positions (the first one included) and the last point.
        private void Thin()
        {
            var last = _points.Count - 1;
            var kept = new List<(int, double)>();
            for (var i = 0; i < last; i += 2)
            {
                if (i != last - 1)
                {
                    kept.Add(_points[i]);
                }
            }

            kept.Add(_points[last]);
            _points.Clear();
            _points.AddRange(kept);
        }
    }

    /// <summary>The trait values a civ had the year before, to show up/down arrows.</summary>
    public sealed class TraitMemory
    {
        private sealed class Entry
        {
            public int Year;
            public Dictionary<string, double> Now;
            public Dictionary<string, double> Before = new Dictionary<string, double>();
        }

        private readonly Dictionary<string, Entry> _civs = new Dictionary<string, Entry>();

        /// <summary>When the year differs from the last call, the old values become the previous ones; the same year only refreshes the current values.</summary>
        public void Update(string civId, int year, IReadOnlyList<TraitRow> rows)
        {
            var values = rows.ToDictionary(r => r.Key, r => r.Value);
            if (!_civs.TryGetValue(civId, out var entry))
            {
                _civs[civId] = new Entry { Year = year, Now = values };
                return;
            }

            if (entry.Year != year)
            {
                entry.Before = entry.Now;
                entry.Year = year;
            }

            entry.Now = values;
        }

        public double? Previous(string civId, string key)
        {
            return _civs.TryGetValue(civId, out var entry) && entry.Before.TryGetValue(key, out var value) ? value : (double?)null;
        }

        public void Keep(IEnumerable<string> civIds)
        {
            var keep = new HashSet<string>(civIds);
            foreach (var id in _civs.Keys.Where(id => !keep.Contains(id)).ToList())
            {
                _civs.Remove(id);
            }
        }
    }
}
