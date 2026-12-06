using System;
using System.Globalization;
using System.Text;
using Earth.Contracts.Causality;

namespace Earth.Chronicle
{
    public static class Narration
    {
        private const string RailPrefix = "rail:";

        /// <summary>Sentence with no viewing country: placeholders {0} {1} {2} follow the tag order. Unknown kind reads as its name.</summary>
        public static string Neutral(CausalEvent e, ChronicleTemplates t, ChronicleNames n)
        {
            return t.Timeline.TryGetValue(e.Kind, out var tt) ? Fill(tt.Neutral, e, null, 1, n) : e.Kind;
        }

        /// <summary>Sentence for one country: the role is its tag position (clamped to the last role).</summary>
        public static string ForCiv(CausalEvent e, string civId, int count, ChronicleTemplates t, ChronicleNames n)
        {
            if (!t.Timeline.TryGetValue(e.Kind, out var tt))
            {
                return e.Kind;
            }

            var role = RoleOf(e, civId, tt);
            if (role < 0)
            {
                return Fill(tt.Neutral, e, null, count, n);
            }

            return Fill(tt.Roles[role], e, civId, count, n);
        }

        /// <summary>Role index of a civ for an event, or -1 when the kind has no roles.</summary>
        public static int RoleOf(CausalEvent e, string civId, TimelineTemplate tt) => RoleIndex(e, civId, tt.Roles.Length);

        /// <summary>The civ's tag position in the event clamped to the last of <paramref name="roleCount"/> roles (0 when untagged); -1 when there are no roles.</summary>
        public static int RoleIndex(CausalEvent e, string civId, int roleCount)
        {
            if (roleCount == 0)
            {
                return -1;
            }

            var civs = CivTagReader.CivsOf(e);
            var pos = 0;
            for (var i = 0; i < civs.Count; i++)
            {
                if (civs[i] == civId)
                {
                    pos = i;
                    break;
                }
            }

            return Math.Min(pos, roleCount - 1);
        }

        /// <summary>The first tagged civ that is not the viewer ("" when none).</summary>
        public static string OtherOf(CausalEvent e, string? viewer)
        {
            foreach (var c in CivTagReader.CivsOf(e))
            {
                if (c != viewer)
                {
                    return c;
                }
            }

            return "";
        }

        /// <summary>
        /// A contributing input in Korean: "원한 0.42", or "label: value" for a prefixed tag ("끝난 방식: 정복") whose prefix and value
        /// both have a Korean name. Null when it has no Korean name (civ:/to: tags, ids, names the template file does not know).
        /// </summary>
        public static string? Input(CausalInput input, ChronicleTemplates t)
        {
            if (t.Inputs.TryGetValue(input.Name, out var name))
            {
                return name + " " + input.Contribution.ToString("F2", CultureInfo.InvariantCulture);
            }

            var colon = input.Name.IndexOf(':');
            if (colon < 0 || !t.Inputs.TryGetValue(input.Name.Substring(0, colon + 1), out var label)
                || !t.Inputs.TryGetValue(input.Name.Substring(colon + 1), out var value))
            {
                return null;
            }

            return label + ": " + value;
        }

        public static string Year(double year)
        {
            var y = (long)Math.Floor(year);
            return y < 0 ? "기원전 " + (-y) + "년" : "서기 " + y + "년";
        }

        // Template: "singular|plural"; the plural form is used when count > 1.
        internal static string Fill(string template, CausalEvent e, string? viewer, int count, ChronicleNames n)
        {
            var bar = template.IndexOf('|');
            if (count > 1)
            {
                if (bar >= 0)
                {
                    template = template.Substring(bar + 1);
                }
            }
            else if (bar >= 0)
            {
                template = template.Substring(0, bar);
            }

            var civs = CivTagReader.CivsOf(e);
            var sb = new StringBuilder();
            var i = 0;
            while (i < template.Length)
            {
                var ch = template[i];
                var close = ch == '{' ? template.IndexOf('}', i) : -1;
                if (close < 0)
                {
                    sb.Append(ch);
                    i++;
                    continue;
                }

                var body = template.Substring(i + 1, close - i - 1);
                var colon = body.IndexOf(':');
                var key = colon >= 0 ? body.Substring(0, colon) : body;
                var josa = colon >= 0 ? body.Substring(colon + 1) : null;
                var text = Resolve(key, e, civs, viewer, count, n);
                sb.Append(josa == null ? text : Josa.Attach(text, josa));
                i = close + 1;
            }

            return sb.ToString();
        }

        private static string Resolve(string key, CausalEvent e, System.Collections.Generic.IReadOnlyList<string> civs, string? viewer, int count, ChronicleNames n)
        {
            switch (key)
            {
                case "0": case "1": case "2":
                    var idx = key[0] - '0';
                    return idx < civs.Count ? n.Civ(civs[idx]) : "";
                case "o":
                    var other = OtherOf(e, viewer);
                    return other.Length == 0 ? "" : n.Civ(other);
                case "n":
                    return count.ToString();
                case "rail":
                    return n.Rail(e.Id.StartsWith(RailPrefix, StringComparison.Ordinal) ? e.Id.Substring(RailPrefix.Length) : e.Id);
                default:
                    return "{" + key + "}";
            }
        }
    }
}
