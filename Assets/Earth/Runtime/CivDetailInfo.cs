using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Chronicle;
using Earth.Contracts.Causality;
using Earth.Contracts.Render;
using Earth.Contracts.World;
using Newtonsoft.Json.Linq;

namespace Earth.Unity
{
    /// <summary>Korean names of the political forms, military forms, ideologies and policies (shared/data civ-forms, ideologies, policies).</summary>
    public sealed class TraitNames
    {
        public const string Unknown = "알 수 없음";

        private readonly Dictionary<string, string> _political = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _military = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _ideologies = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _policies = new Dictionary<string, string>();

        public static TraitNames Parse(string civFormsJson, string ideologiesJson, string policiesJson)
        {
            var names = new TraitNames();
            var forms = JObject.Parse(civFormsJson);
            Fill(names._political, forms["political"]);
            Fill(names._military, forms["military"]);
            Fill(names._ideologies, JObject.Parse(ideologiesJson)["ideologies"]);
            Fill(names._policies, JObject.Parse(policiesJson)["policies"]);
            return names;
        }

        public string Political(string id) => Lookup(_political, id);

        public string Military(string id) => Lookup(_military, id);

        public string Ideology(string id) => Lookup(_ideologies, id);

        public string Policy(string id) => Lookup(_policies, id);

        private static void Fill(Dictionary<string, string> into, JToken list)
        {
            foreach (var item in list)
            {
                into[(string)item["id"]] = (string)item["nameKo"];
            }
        }

        private static string Lookup(Dictionary<string, string> table, string id)
        {
            return id != null && table.TryGetValue(id, out var name) ? name : Unknown;
        }
    }

    /// <summary>What the 나라 정보 tab shows: land numbers, war and trade partners, traits.</summary>
    public sealed class CivDetailInfo
    {

        public enum Level { Low, Middle, High }

        /// <summary>A number with a bar (Value 0..1), or just text when Value is null.</summary>
        public sealed class Row
        {
            public string Caption;
            public string Text;
            public double? Value;
        }

        public sealed class Group
        {
            public string Title;
            public List<Row> Rows = new List<Row>();
        }

        public sealed class LandValue
        {
            public string Caption;
            public double Value;
            public Level Level;
        }

        public IReadOnlyList<LandValue> Land { get; private set; }

        /// <summary>Display names of the countries this one is at war with now (from its chronicle events), without repeats.</summary>
        public IReadOnlyList<string> Wars { get; private set; }

        /// <summary>Display names of the countries a caravan runs to or from.</summary>
        public IReadOnlyList<string> Trade { get; private set; }

        public IReadOnlyList<Group> Traits { get; private set; }

        private static readonly (string Caption, CoreVariable Variable)[] LandVariables =
        {
            ("식량", CoreVariable.Food),
            ("안정", CoreVariable.Stability),
            ("신앙", CoreVariable.Faith),
            ("군사", CoreVariable.Military),
            ("무역", CoreVariable.Trade),
            ("기술", CoreVariable.Technology),
        };

        public static Level LevelOf(double value) => value >= DailyTalk.High ? Level.High : value <= DailyTalk.Low ? Level.Low : Level.Middle;

        /// <summary>Korean name of a core variable ("Food" to "식량"); an unknown name comes back as it is.</summary>
        public static string VariableName(string variable)
        {
            foreach (var (caption, v) in LandVariables)
            {
                if (v.ToString() == variable)
                {
                    return caption;
                }
            }

            return variable;
        }

        /// <summary>One line about a mood feed line's cause: its cell, the variable and how it stands ("12 칸 · 식량 높음 (0.71)").</summary>
        public static string MoodText(FeedLine line)
        {
            var cell = line.RegionId == null ? "" : line.RegionId + " 칸 · ";
            if (line.Variable == null)
            {
                return cell + "특별한 일 없음";
            }

            if (line.Variable == "Population")
            {
                return cell + "인구 변화 (" + Math.Round(line.Value).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "명)";
            }

            return cell + VariableName(line.Variable) + (line.Value >= 0.5 ? " 높음" : " 낮음") + " (" + Number(line.Value) + ")";
        }

        public static string Number(double value) => value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The cells are the country's own (population and variables); the functions give a region's owner and a civ's name.</summary>
        public static CivDetailInfo Build(
            string civId,
            CivState civ,
            IReadOnlyList<(double Population, IReadOnlyDictionary<CoreVariable, double> Variables)> cells,
            IReadOnlyList<Marker> markers,
            IEnumerable<CausalEvent> civEvents,
            Func<string, string> ownerOf,
            Func<string, string> civName,
            TraitNames names)
        {
            return new CivDetailInfo
            {
                Land = LandValues(cells),
                Wars = ActiveWarEnemies(civId, civEvents).Select(civName).ToList(),
                Trade = Partners(markers.Where(m => m.Kind == MarkerKind.Caravan), civId, ownerOf, civName),
                Traits = civ == null ? new List<Group>() : TraitGroups(civ, names),
            };
        }

        public static List<LandValue> LandValues(IReadOnlyList<(double Population, IReadOnlyDictionary<CoreVariable, double> Variables)> cells)
        {
            var result = new List<LandValue>();
            var totalPopulation = cells.Sum(c => Math.Max(0, c.Population));
            foreach (var (caption, variable) in LandVariables)
            {
                double sum = 0, weights = 0;
                foreach (var cell in cells)
                {
                    if (!cell.Variables.TryGetValue(variable, out var v))
                    {
                        continue;
                    }

                    var w = totalPopulation > 0 ? Math.Max(0, cell.Population) : 1;
                    sum += v * w;
                    weights += w;
                }

                var value = weights > 0 ? sum / weights : 0.5;
                result.Add(new LandValue { Caption = caption, Value = value, Level = LevelOf(value) });
            }

            return result;
        }

        /// <summary>
        /// Civ ids this civ fights now. A war is its war.declared event id; war.joined and war.ended cite it in CauseIds. Tags (civ:) are
        /// declared [attacker, defender], joined [joiner, own-side lead, other-side lead]. Wars with a war.ended event are over.
        /// </summary>
        public static IReadOnlyCollection<string> ActiveWarEnemies(string civId, IEnumerable<CausalEvent> events)
        {
            var list = events.ToList();
            var ended = new HashSet<string>(list.Where(e => e.Kind == "war.ended").SelectMany(e => e.CauseIds));
            var enemies = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var e in list)
            {
                var tags = CivTagReader.CivsOf(e);
                if (e.Kind == "war.declared" && tags.Count >= 2 && !ended.Contains(e.Id))
                {
                    if (tags[0] == civId)
                    {
                        enemies.Add(tags[1]);
                    }
                    else if (tags[1] == civId)
                    {
                        enemies.Add(tags[0]);
                    }
                }
                else if (e.Kind == "war.joined" && tags.Count >= 3 && e.CauseIds.Count > 0 && !ended.Contains(e.CauseIds[0]))
                {
                    if (tags[0] == civId || tags[1] == civId)
                    {
                        enemies.Add(tags[2]);
                    }
                    else if (tags[2] == civId)
                    {
                        enemies.Add(tags[0]);
                    }
                }
            }

            enemies.Remove(civId);
            return enemies;
        }

        // Caravans: the owners of both ends; the other end of a pair that has this civ on one side is the partner.
        private static List<string> Partners(IEnumerable<Marker> markers, string civId, Func<string, string> ownerOf, Func<string, string> civName)
        {
            var others = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var m in markers)
            {
                var a = ownerOf(m.FromRegionId);
                var b = ownerOf(m.ToRegionId);
                if (a == civId && b != null && b != civId)
                {
                    others.Add(b);
                }
                else if (b == civId && a != null && a != civId)
                {
                    others.Add(a);
                }
            }

            return others.Select(civName).ToList();
        }

        private static List<Group> TraitGroups(CivState civ, TraitNames names)
        {
            Row Bar(string caption, double value) => new Row { Caption = caption, Value = value, Text = Number(value) };
            Row Name(string caption, string text) => new Row { Caption = caption, Text = text };
            string Names(IEnumerable<string> ids, Func<string, string> name)
            {
                var shown = ids.Where(i => i != "none").Select(name).ToList();
                return shown.Count == 0 ? "없음" : string.Join(", ", shown);
            }

            var p = civ.PoliticalSystem;
            var s = civ.Society;
            var e = civ.Economy;
            var m = civ.Military;
            var o = civ.Outlook;
            var mem = civ.Memory;
            return new List<Group>
            {
                Make("정치", Name("정치 형태", names.Political(p.Form)), Bar("정통성", p.Legitimacy), Bar("중앙집권", p.Centralization), Bar("참여", p.Participation)),
                Make("사회", Bar("계층", s.Hierarchy), Bar("법치", s.RuleOfLaw), Bar("관용", s.Tolerance), Bar("언론 자유", s.PressFreedom), Bar("문해율", s.Literacy)),
                Make("경제", Bar("농업", e.Agrarian), Bar("상업", e.Commerce), Bar("공업", e.Industry), Bar("국가 통제", e.StateControl)),
                Make("군사", Name("군사 형태", names.Military(m.Form)), Bar("전문성", m.Professionalism), Bar("동원", m.Mobilization)),
                Make("성향", Bar("확장", o.Expansionism), Bar("개방", o.Openness)),
                Make("기억", Bar("전쟁 트라우마", mem.WarTrauma), Bar("굴욕", mem.Humiliation), Bar("번영", mem.Prosperity)),
                Make("이념과 정책", Name("공식 이념", Names(civ.Ideologies, names.Ideology)), Name("정책", Names(civ.Policies, names.Policy))),
            };
        }

        private static Group Make(string title, params Row[] rows) => new Group { Title = title, Rows = rows.ToList() };
    }
}
