using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Causality;

namespace Earth.Chronicle
{
    public sealed class ChronicleLine
    {
        public double Year;
        public string Text = "";
        public List<CausalEvent> Events = new List<CausalEvent>();
        public string? RegionId;

        /// <summary>This line's event threatens the country's survival.</summary>
        public bool Threat;
    }

    /// <summary>One country's timeline: tagged events whose kind has roles, with same-year runs folded into one line.</summary>
    public sealed class Chronicle
    {
        private readonly string _civId;
        private readonly ChronicleTemplates _templates;
        private readonly ChronicleNames _names;
        private readonly List<ChronicleLine> _oldestFirst = new List<ChronicleLine>();
        private readonly List<(long Year, string Kind, int Role, string Other)> _keys = new List<(long, string, int, string)>();
        private IReadOnlyList<ChronicleLine>? _newestFirst;

        public Chronicle(string civId, ChronicleTemplates t, ChronicleNames n)
        {
            _civId = civId;
            _templates = t;
            _names = n;
        }

        /// <summary>Newest first.</summary>
        public IReadOnlyList<ChronicleLine> Lines
        {
            get
            {
                if (_newestFirst == null)
                {
                    var copy = new List<ChronicleLine>(_oldestFirst);
                    copy.Reverse();
                    _newestFirst = copy;
                }

                return _newestFirst;
            }
        }

        /// <summary>Adds events in recording order. Events without this country's tag or without a role template are skipped.</summary>
        public void Add(IEnumerable<CausalEvent> events)
        {
            foreach (var e in events)
            {
                if (!_templates.Timeline.TryGetValue(e.Kind, out var tt) || tt.Roles.Length == 0)
                {
                    continue;
                }

                if (!CivTagReader.CivsOf(e).Contains(_civId))
                {
                    continue;
                }

                var key = ((long)Math.Floor(e.Time), e.Kind, Narration.RoleOf(e, _civId, tt), Narration.OtherOf(e, _civId));
                var last = _keys.Count - 1;
                // Only kinds whose role template has a plural form ("a|b") are folded; others stay one line per event.
                var role = key.Item3;
                if (last >= 0 && _keys[last] == key && tt.Roles[role].IndexOf('|') >= 0)
                {
                    var line = _oldestFirst[last];
                    line.Events.Add(e);
                    line.Text = Narration.ForCiv(e, _civId, line.Events.Count, _templates, _names);
                    line.RegionId = e.RegionId;
                }
                else
                {
                    var line = new ChronicleLine
                    {
                        Year = e.Time,
                        Text = Narration.ForCiv(e, _civId, 1, _templates, _names),
                        RegionId = e.RegionId,
                        Threat = tt.Threat.Contains(role),
                    };
                    line.Events.Add(e);
                    _oldestFirst.Add(line);
                    _keys.Add(key);
                }

                _newestFirst = null;
            }
        }
    }
}
