using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Earth.Unity
{
    /// <summary>Korean display names for civ ids (data/history/civ-names-ko.json). Display only; the ids never change.</summary>
    public sealed class CivNames
    {
        private readonly Dictionary<string, string> _names = new Dictionary<string, string>();

        public static CivNames Parse(string json)
        {
            var result = new CivNames();
            foreach (var pair in (JObject)JObject.Parse(json)["names"])
            {
                result._names[pair.Key] = (string)pair.Value;
            }

            return result;
        }

        private const string EmergentPrefix = "emergent:";

        private const string SplitPrefix = "split:";

        private static readonly string[] Syllables =
        {
            "카", "루", "마", "누", "사", "하", "타", "라", "미", "코", "바", "오", "아", "네", "투", "가", "이", "소", "무", "파",
        };

        /// <summary>The Korean name; for a game-made tribe ("emergent:...") a made-up tribe name that always comes out the same; otherwise <paramref name="fallback"/>.</summary>
        public string Display(string civId, string fallback)
        {
            if (civId == null)
            {
                return fallback;
            }

            if (_names.TryGetValue(civId, out var name))
            {
                return name;
            }

            if (civId.StartsWith(SplitPrefix))
            {
                return SplitName(civId, fallback);
            }

            return civId.StartsWith(EmergentPrefix) ? TribeName(civId) : fallback;
        }

        /// <summary>
        /// "split:&lt;old civ&gt;:&lt;n&gt;" (a fragment or seceded civ): a piece of a named country is "후" + its name ("후고려",
        /// from the second piece on "후고려 2"); a piece of a game-made tribe is a made-up tribe name of its own.
        /// </summary>
        private string SplitName(string civId, string fallback)
        {
            var numbers = new List<string>();
            var id = civId;
            while (id.StartsWith(SplitPrefix) && id.LastIndexOf(':') > SplitPrefix.Length - 1)
            {
                var cut = id.LastIndexOf(':');
                numbers.Insert(0, id.Substring(cut + 1));
                id = id.Substring(SplitPrefix.Length, cut - SplitPrefix.Length);
            }

            if (numbers.Count == 0)
            {
                return fallback;
            }

            if (!_names.TryGetValue(id, out var root))
            {
                return TribeName(civId);
            }

            var number = string.Join("·", numbers);
            return "후" + root + (number == "1" ? "" : " " + number);
        }

        /// <summary>For a fragment or seceded civ, "&lt;old civ's name&gt;에서 갈라져 나옴"; null for any other civ.</summary>
        public string Origin(string civId)
        {
            if (civId == null || !civId.StartsWith(SplitPrefix))
            {
                return null;
            }

            var cut = civId.LastIndexOf(':');
            if (cut <= SplitPrefix.Length)
            {
                return null;
            }

            var parent = civId.Substring(SplitPrefix.Length, cut - SplitPrefix.Length);
            return Display(parent, parent) + "에서 갈라져 나옴";
        }

        private static string TribeName(string civId)
        {
            uint hash = 2166136261;
            foreach (var c in civId)
            {
                hash = (hash ^ c) * 16777619;
            }

            var count = 2 + (int)(hash % 2);
            var name = "";
            for (var i = 0; i < count; i++)
            {
                hash = hash * 1664525 + 1013904223;
                name += Syllables[(int)((hash >> 16) % Syllables.Length)];
            }

            return name + "족";
        }
    }
}
