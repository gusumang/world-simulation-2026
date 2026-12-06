using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Earth.Contracts.Causality;

namespace Earth.Chronicle
{
    /// <summary>Resident messages for one country view: event lines (grouped, rate limited), mood, recall, everyday talk.</summary>
    public sealed class MoodFeed
    {
        public const double EventWindowSeconds = 5, FillSeconds = 15;
        public const int EventsPerWindow = 3, MaxLines = 50, NoRepeatDaily = 20, NoRepeatMood = 6, Prefill = 5;

        private static readonly string[] Variables = { "Food", "Stability", "Faith", "Military", "Trade" };

        private sealed class Group
        {
            public string Kind = "";
            public int Role;
            public List<CausalEvent> Events = new List<CausalEvent>();
        }

        private readonly ChronicleTemplates _t;
        private readonly ResidentNames _names;
        private readonly ChronicleNames _n;
        private readonly string _seed;
        private readonly List<FeedLine> _lines = new List<FeedLine>();
        private readonly List<Group> _pending = new List<Group>();
        private readonly Dictionary<string, Group> _pendingByKey = new Dictionary<string, Group>();
        private readonly Queue<double> _recentEvents = new Queue<double>();
        private readonly HashSet<string> _moodDone = new HashSet<string>();
        private readonly HashSet<string> _recalled = new HashSet<string>();
        private readonly Dictionary<string, double> _lastPop = new Dictionary<string, double>();
        private readonly Dictionary<int, long> _dailyUsed = new Dictionary<int, long>();
        private string _civ = "";
        private double _lastLine = double.NegativeInfinity;
        private long _serial;

        public MoodFeed(ChronicleTemplates t, ResidentNames names, ChronicleNames n, long seed)
        {
            _t = t;
            _names = names;
            _n = n;
            _seed = seed.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Newest first, at most <see cref="MaxLines"/>.</summary>
        public IReadOnlyList<FeedLine> Lines => _lines;

        public int PendingGroups => _pending.Count;

        /// <summary>Starts over for a country and fills in event lines from the newest chronicle lines.</summary>
        public void Open(string civId, IReadOnlyList<ChronicleLine> chronicleNewestFirst, FeedSituation s)
        {
            _civ = civId;
            _lines.Clear();
            _pending.Clear();
            _pendingByKey.Clear();
            _recentEvents.Clear();
            _moodDone.Clear();
            _recalled.Clear();
            _lastPop.Clear();
            _dailyUsed.Clear();
            _lastLine = double.NegativeInfinity;
            _serial = 0;
            foreach (var c in s.Cells)
            {
                _lastPop[c.RegionId] = c.Population;
            }

            var made = new List<FeedLine>();
            foreach (var cl in chronicleNewestFirst)
            {
                if (made.Count >= Prefill) break;
                if (cl.Events.Count == 0 || !_t.People.TryGetValue(cl.Events[0].Kind, out var pt)) continue;
                var role = RoleFor(cl.Events[0], pt);
                if (role >= 0) made.Add(EventLine(cl.Events, pt, role, s));
            }

            for (var i = made.Count - 1; i >= 0; i--)
            {
                Add(made[i]);
            }
        }

        /// <summary>Queues events of this country (tagged; an untagged one: in a region it owns now). Kinds without a people template are dropped.</summary>
        public void Offer(IEnumerable<CausalEvent> events, Func<string, string?> ownerOfRegion)
        {
            foreach (var e in events)
            {
                if (!_t.People.TryGetValue(e.Kind, out var pt))
                {
                    continue;
                }

                var civs = CivTagReader.CivsOf(e);
                var mine = civs.Count > 0 ? civs.Contains(_civ) : e.RegionId != null && ownerOfRegion(e.RegionId) == _civ;
                var role = mine ? RoleFor(e, pt) : -1;
                if (role < 0)
                {
                    continue;
                }

                var key = e.Kind + "\u001f" + role.ToString(CultureInfo.InvariantCulture);
                if (!_pendingByKey.TryGetValue(key, out var g))
                {
                    g = new Group { Kind = e.Kind, Role = role };
                    _pendingByKey[key] = g;
                    _pending.Add(g);
                }

                g.Events.Add(e);
            }
        }

        /// <summary>A line from outside (event window session).</summary>
        public void Push(FeedLine line) => Add(line);

        /// <summary>Makes at most one line, puts it in front of <see cref="Lines"/> and returns it.</summary>
        public FeedLine? Next(double nowSeconds, FeedSituation s) => Next(nowSeconds, () => s);

        /// <summary>As <see cref="Next(double, FeedSituation)"/>; the situation is asked for only when a line is about to be made.</summary>
        public FeedLine? Next(double nowSeconds, Func<FeedSituation> situation)
        {
            if (_pending.Count > 0)
            {
                while (_recentEvents.Count > 0 && nowSeconds - _recentEvents.Peek() >= EventWindowSeconds)
                {
                    _recentEvents.Dequeue();
                }

                if (_recentEvents.Count >= EventsPerWindow)
                {
                    return null;
                }

                var g = _pending[0];
                _pending.RemoveAt(0);
                _pendingByKey.Remove(g.Kind + "\u001f" + g.Role.ToString(CultureInfo.InvariantCulture));
                _recentEvents.Enqueue(nowSeconds);
                _lastLine = nowSeconds;
                return Add(EventLine(g.Events, _t.People[g.Kind], g.Role, situation()));
            }

            if (nowSeconds - _lastLine < FillSeconds)
            {
                return null;
            }

            var s = situation();
            if (s.Cells.Count == 0)
            {
                return null;
            }

            var line = s.InCountry ? InCountryLine(s) : GlobeMood(s);
            if (line != null)
            {
                _lastLine = nowSeconds;
                Add(line);
            }

            return line;
        }

        private FeedLine Add(FeedLine line)
        {
            _serial++;
            _lines.Insert(0, line);
            if (_lines.Count > MaxLines)
            {
                _lines.RemoveRange(MaxLines, _lines.Count - MaxLines);
            }

            return line;
        }

        // Untagged events (migration flows) use role 0. -1 when the role has no sentence.
        private int RoleFor(CausalEvent e, PeopleTemplate pt)
        {
            var role = Narration.RoleIndex(e, _civ, pt.Roles.Length);
            return role < 0 || pt.Roles[role].Length == 0 ? -1 : role;
        }

        private FeedLine EventLine(List<CausalEvent> events, PeopleTemplate pt, int role, FeedSituation s)
        {
            var first = events[0];
            var variants = pt.Roles[role];
            // {o} and {n} come from the first event: with different other countries in the group only lines without {o} hold for all.
            var other = Narration.OtherOf(first, _civ);
            var withoutOther = events.Exists(e => Narration.OtherOf(e, _civ) != other) ? Array.FindAll(variants, v => !v.Contains("{o")) : variants;
            if (withoutOther.Length > 0)
            {
                variants = withoutOther;
            }

            var template = variants[(int)(Fnv.Hash(_seed, first.Id) % (ulong)variants.Length)];
            var cell = s.Cells.FirstOrDefault(c => first.RegionId != null && c.RegionId == first.RegionId)
                ?? PickCell(s, Fnv.Hash(_seed, first.Id, "cell"));
            var speaker = Speaker(cell, s, first.Id);
            if (events.Count > 1)
            {
                speaker = pt.Group + " ×" + events.Count.ToString(CultureInfo.InvariantCulture);
            }

            return new FeedLine
            {
                Kind = FeedKind.Event,
                Speaker = speaker,
                Text = Narration.Fill(template, first, _civ, events.Count, _n),
                Year = s.Year,
                Events = events,
                RegionId = cell?.RegionId ?? first.RegionId,
            };
        }

        private static FeedCell? PickCell(FeedSituation s, ulong hash)
            => s.Cells.Count == 0 ? null : s.Cells[(int)(hash % (ulong)s.Cells.Count)];

        private string Speaker(FeedCell? cell, FeedSituation s, string salt)
        {
            var h = Fnv.Hash(_seed, salt, "speaker");
            var jobs = _t.Jobs.TryGetValue(s.Stage.ToString(), out var js) && js.Length > 0 ? js : new[] { "주민" };
            var job = jobs[(int)(Fnv.Hash(_seed, salt, "job") % (ulong)jobs.Length)];
            var name = cell == null ? null : _names.Pick(cell.CultureId, s.Year, (h & 1) == 1, h >> 1);
            return name != null ? name + "(" + job + ")" : "어느 " + job;
        }

        private FeedLine? GlobeMood(FeedSituation s)
        {
            var cell = PickCell(s, Fnv.Hash(_seed, "globe", _serial.ToString(CultureInfo.InvariantCulture)))!;
            return MoodLine(cell, s, Choose(cell).Variable);
        }

        private FeedLine? InCountryLine(FeedSituation s)
        {
            foreach (var cell in s.Cells)
            {
                var pick = Choose(cell);
                if (!_moodDone.Add(cell.RegionId + "\u001f" + pick.Key))
                {
                    continue;
                }

                var l = MoodLine(cell, s, pick.Variable);
                if (l != null)
                {
                    return l;
                }
            }

            foreach (var cl in s.Chronicle)
            {
                if (cl.Events.Count == 0 || _t.Recall.Length == 0 || !_recalled.Add(cl.Events[0].Id))
                {
                    continue;
                }

                var hash = Fnv.Hash(_seed, cl.Events[0].Id);
                var template = _t.Recall[(int)(hash % (ulong)_t.Recall.Length)];
                var ago = Math.Max(1, (long)Math.Floor(s.Year - cl.Year));
                var cell = s.Cells.FirstOrDefault(c => c.RegionId == cl.RegionId) ?? PickCell(s, Fnv.Hash(_seed, cl.Events[0].Id, "cell"))!;
                return new FeedLine
                {
                    Kind = FeedKind.Recall,
                    Speaker = Speaker(cell, s, cl.Events[0].Id),
                    Text = template.Replace("{ago}", ago.ToString(CultureInfo.InvariantCulture)).Replace("{line}", cl.Text),
                    Events = cl.Events,
                    Year = s.Year,
                    RecallYear = cl.Year,
                    RecallText = cl.Text,
                    RegionId = cell.RegionId,
                };
            }

            return DailyLine(s);
        }

        private FeedLine? DailyLine(FeedSituation s)
        {
            var clock = s.ClockMinutes.ToString(CultureInfo.InvariantCulture);
            var cell = PickCell(s, Fnv.Hash(_seed, "daily", clock))!;
            var ok = new List<int>();
            for (var i = 0; i < _t.Daily.Count; i++)
            {
                if (DailyTalk.Matches(_t.Daily[i], s, cell))
                {
                    ok.Add(i);
                }
            }

            if (ok.Count == 0)
            {
                return null;
            }

            var fresh = ok.Where(i => !_dailyUsed.TryGetValue(i, out var at) || _serial - at >= NoRepeatDaily).ToList();
            var chosen = fresh.Count > 0
                ? fresh[(int)(Fnv.Hash(_seed, clock) % (ulong)fresh.Count)]
                : ok.OrderBy(i => _dailyUsed[i]).First();
            _dailyUsed[chosen] = _serial;
            return new FeedLine
            {
                Kind = FeedKind.Daily,
                Speaker = Speaker(cell, s, "daily" + clock + "\u001f" + _serial.ToString(CultureInfo.InvariantCulture)),
                Text = _t.Daily[chosen].Text,
                Year = s.Year,
                RegionId = cell.RegionId,
                Situation = DailyTalk.Situation(s, cell),
            };
        }

        // Population is measured against the last mood line (any cell) and never makes two lines in a row.
        private (string Key, string Variable) Choose(FeedCell cell)
        {
            if (!_lastPop.TryGetValue(cell.RegionId, out var before))
            {
                _lastPop[cell.RegionId] = before = cell.Population;
            }

            var lastWasPopulation = _lines.Count > 0 && _lines[0].Variable == "Population";
            if (!lastWasPopulation && before > 0 && Math.Abs(cell.Population - before) / before >= 0.10)
            {
                var up = cell.Population > before;
                return ((up ? "PopUp" : "PopDown"), "Population");
            }

            var best = "";
            var bestDev = 0.0;
            foreach (var v in Variables)
            {
                var dev = Math.Abs(Value(cell, v) - 0.5);
                if (dev > bestDev)
                {
                    best = v;
                    bestDev = dev;
                }
            }

            if (bestDev < 0.15)
            {
                return ("Calm", "Calm");
            }

            return (best + (Value(cell, best) >= 0.5 ? "High" : "Low"), best);
        }

        private static double Value(FeedCell c, string v)
        {
            switch (v)
            {
                case "Food": return c.Food;
                case "Stability": return c.Stability;
                case "Faith": return c.Faith;
                case "Military": return c.Military;
                case "Trade": return c.Trade;
                default: return c.Population;
            }
        }

        // From the hashed start, the first text not among the last NoRepeatMood lines; all recent: the one said longest ago.
        private string Fresh(string[] pool, ulong hash)
        {
            var start = (int)(hash % (ulong)pool.Length);
            var best = pool[start];
            var bestAge = -1;
            for (var i = 0; i < pool.Length; i++)
            {
                var text = pool[(start + i) % pool.Length];
                var age = _lines.FindIndex(0, Math.Min(NoRepeatMood, _lines.Count), l => l.Text == text);
                if (age < 0)
                {
                    return text;
                }

                if (age > bestAge)
                {
                    best = text;
                    bestAge = age;
                }
            }

            return best;
        }

        private FeedLine? MoodLine(FeedCell cell, FeedSituation s, string variable)
        {
            string[] pool;
            double value = Value(cell, variable);
            if (variable == "Population")
            {
                pool = value > _lastPop[cell.RegionId] ? _t.PopulationUp : _t.PopulationDown;
            }
            else if (variable == "Calm")
            {
                pool = _t.Calm;
            }
            else
            {
                pool = _t.Mood.TryGetValue(variable, out var m) ? (value >= 0.5 ? m.High : m.Low) : Array.Empty<string>();
            }

            if (pool.Length == 0)
            {
                return null;
            }

            var hash = Fnv.Hash(_seed, cell.RegionId, variable, _serial.ToString(CultureInfo.InvariantCulture));
            foreach (var c in s.Cells)
            {
                _lastPop[c.RegionId] = c.Population;
            }

            return new FeedLine
            {
                Kind = FeedKind.Mood,
                Speaker = Speaker(cell, s, cell.RegionId + variable + _serial.ToString(CultureInfo.InvariantCulture)),
                Text = Fresh(pool, hash),
                Year = s.Year,
                RegionId = cell.RegionId,
                Variable = variable == "Calm" ? null : variable,
                Value = value,
            };
        }
    }
}
