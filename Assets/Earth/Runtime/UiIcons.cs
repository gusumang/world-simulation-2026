using System.Collections.Generic;

namespace Earth.Unity
{
    /// <summary>The 24 gold icons in Resources/UI/Icons, and which icon stands for which stat key.</summary>
    public static class UiIcons
    {
        public static readonly string[] Names =
        {
            "coin", "people", "swords", "shield", "crown", "scroll", "book", "gear", "wheat", "hammer", "ship", "castle",
            "church", "mosque", "temple", "heart", "heartbroken", "skull", "warning", "handshake", "chain", "hourglass", "star", "globe",
        };

        private static readonly Dictionary<string, string> ByKey = new Dictionary<string, string>
        {
            ["population"] = "people", ["regions"] = "castle", ["military"] = "swords", ["professionalism"] = "shield",
            ["legitimacy"] = "shield", ["form"] = "crown", ["centralization"] = "crown", ["participation"] = "handshake",
            ["ruleOfLaw"] = "scroll", ["literacy"] = "book", ["stage"] = "gear", ["agrarian"] = "wheat", ["industry"] = "hammer",
            ["commerce"] = "coin", ["openness"] = "ship", ["tolerance"] = "temple", ["hierarchy"] = "chain",
            ["pressFreedom"] = "scroll", ["stateControl"] = "crown", ["mobilization"] = "swords", ["expansionism"] = "globe",
            ["warTrauma"] = "skull", ["humiliation"] = "heartbroken", ["prosperity"] = "heart", ["threat"] = "warning",
            ["score"] = "star", ["diplomacy"] = "handshake", ["civs"] = "crown", ["world"] = "globe", ["time"] = "hourglass",
        };

        /// <summary>Every stat key that has an icon.</summary>
        public static readonly string[] Keys = new List<string>(ByKey.Keys).ToArray();

        /// <summary>The icon name for a stat key; "star" for a key not in the table.</summary>
        public static string For(string key) => key != null && ByKey.TryGetValue(key, out var name) ? name : "star";
    }
}
