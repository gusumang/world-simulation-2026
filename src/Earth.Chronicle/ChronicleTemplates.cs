using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Earth.Chronicle
{
    public sealed class ChronicleNames
    {
        /// <summary>Civ id to display name (falls back to the id).</summary>
        public Func<string, string> Civ = id => id;

        /// <summary>Rail event id to its Korean name (falls back to the id).</summary>
        public Func<string, string> Rail = id => id;
    }

    public sealed class TimelineTemplate
    {
        public string Neutral = "";
        public string[] Roles = Array.Empty<string>();

        /// <summary>Role numbers whose line threatens the viewing country's survival.</summary>
        public IReadOnlyCollection<int> Threat = Array.Empty<int>();
    }

    public sealed class PeopleTemplate
    {
        public string Group = "";

        /// <summary>Per role, the sentence variants.</summary>
        public string[][] Roles = Array.Empty<string[]>();
    }

    public sealed class MoodTemplate
    {
        public string[] High = Array.Empty<string>();
        public string[] Low = Array.Empty<string>();
    }

    /// <summary>A situational everyday line. Null condition = no requirement; list conditions match if any entry equals.</summary>
    public sealed class DailyTemplate
    {
        public string[]? Stage, Hour, Season;
        public bool? War, Trade, Coast;
        public string? Food, Stability, Faith;
        public string Text = "";
    }

    public sealed class ChronicleTemplates
    {
        private readonly Dictionary<string, TimelineTemplate> _timeline = new Dictionary<string, TimelineTemplate>();
        private readonly Dictionary<string, string> _inputs = new Dictionary<string, string>();

        public IReadOnlyDictionary<string, TimelineTemplate> Timeline => _timeline;

        public IReadOnlyDictionary<string, string> Inputs => _inputs;

        private readonly Dictionary<string, PeopleTemplate> _people = new Dictionary<string, PeopleTemplate>();
        private readonly Dictionary<string, MoodTemplate> _mood = new Dictionary<string, MoodTemplate>();
        private readonly Dictionary<string, string[]> _jobs = new Dictionary<string, string[]>();
        private readonly List<DailyTemplate> _daily = new List<DailyTemplate>();

        public IReadOnlyDictionary<string, PeopleTemplate> People => _people;

        /// <summary>Food/Stability/Faith/Military/Trade to high/low sentences.</summary>
        public IReadOnlyDictionary<string, MoodTemplate> Mood => _mood;

        public string[] PopulationUp { get; private set; } = Array.Empty<string>();

        public string[] PopulationDown { get; private set; } = Array.Empty<string>();

        public string[] Calm { get; private set; } = Array.Empty<string>();

        /// <summary>Sentences with {ago} and {line}.</summary>
        public string[] Recall { get; private set; } = Array.Empty<string>();

        public IReadOnlyList<DailyTemplate> Daily => _daily;

        /// <summary>CivStage name to job names.</summary>
        public IReadOnlyDictionary<string, string[]> Jobs => _jobs;

        private static string[] Strings(JToken? token)
        {
            if (token is JArray a)
            {
                var list = new List<string>();
                foreach (var x in a)
                {
                    list.Add((string?)x ?? "");
                }

                return list.ToArray();
            }

            return token != null && token.Type == JTokenType.String ? new[] { (string)token! } : Array.Empty<string>();
        }

        /// <summary>Reads the template file. Unknown keys are ignored.</summary>
        public static ChronicleTemplates Parse(string json)
        {
            var t = new ChronicleTemplates();
            var root = JObject.Parse(json);
            if (root["timeline"] is JObject timeline)
            {
                foreach (var p in timeline.Properties())
                {
                    var tt = new TimelineTemplate { Neutral = (string?)p.Value["neutral"] ?? "" };
                    if (p.Value["roles"] is JArray roles)
                    {
                        tt.Roles = Strings(roles);
                    }

                    if (p.Value["threat"] is JArray threat)
                    {
                        tt.Threat = threat.Select(r => (int)r).ToList();
                    }

                    t._timeline[p.Name] = tt;
                }
            }

            if (root["inputs"] is JObject inputs)
            {
                foreach (var p in inputs.Properties())
                {
                    t._inputs[p.Name] = (string?)p.Value ?? "";
                }
            }

            if (root["people"] is JObject people)
            {
                foreach (var p in people.Properties())
                {
                    var pt = new PeopleTemplate { Group = (string?)p.Value["group"] ?? "" };
                    if (p.Value["roles"] is JArray roles)
                    {
                        var rows = new List<string[]>();
                        foreach (var r in roles)
                        {
                            rows.Add(Strings(r));
                        }

                        pt.Roles = rows.ToArray();
                    }

                    t._people[p.Name] = pt;
                }
            }

            if (root["mood"] is JObject mood)
            {
                foreach (var p in mood.Properties())
                {
                    switch (p.Name)
                    {
                        case "PopulationUp": t.PopulationUp = Strings(p.Value); break;
                        case "PopulationDown": t.PopulationDown = Strings(p.Value); break;
                        case "Calm": t.Calm = Strings(p.Value); break;
                        default:
                            if (p.Value is JObject)
                            {
                                t._mood[p.Name] = new MoodTemplate { High = Strings(p.Value["high"]), Low = Strings(p.Value["low"]) };
                            }

                            break;
                    }
                }
            }

            t.Recall = Strings(root["recall"]);
            if (root["daily"] is JArray daily)
            {
                foreach (var d in daily)
                {
                    var w = d["when"] as JObject;
                    t._daily.Add(new DailyTemplate
                    {
                        Text = (string?)d["text"] ?? "",
                        Stage = w?["stage"] == null ? null : Strings(w["stage"]),
                        Hour = w?["hour"] == null ? null : Strings(w["hour"]),
                        Season = w?["season"] == null ? null : Strings(w["season"]),
                        War = (bool?)w?["war"],
                        Trade = (bool?)w?["trade"],
                        Coast = (bool?)w?["coast"],
                        Food = (string?)w?["food"],
                        Stability = (string?)w?["stability"],
                        Faith = (string?)w?["faith"],
                    });
                }
            }

            if (root["jobs"] is JObject jobs)
            {
                foreach (var p in jobs.Properties())
                {
                    t._jobs[p.Name] = Strings(p.Value);
                }
            }

            return t;
        }
    }
}
