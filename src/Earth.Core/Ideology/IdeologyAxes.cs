using System;
using System.Linq;
using Earth.Contracts.World;

namespace Earth.Core.Ideology
{
    /// <summary>The civilization fields an ideology shape can name. The first six are the leaning axes, in <c>Leanings</c> order.</summary>
    public static class IdeologyAxes
    {
        public static readonly string[] Names = { "stateControl", "tolerance", "participation", "openness", "centralization", "hierarchy" };

        /// <summary>Positions of "participation" and "hierarchy" in <see cref="Names"/> (and so in <c>Leanings</c>).</summary>
        public const int ParticipationIndex = 2;

        public const int CentralizationIndex = 4;

        public const int HierarchyIndex = 5;

        public static readonly string[] Fields = Names.Concat(new[] { "ruleOfLaw", "agrarian", "commerce", "industry", "expansionism" }).ToArray();

        public static double Get(CivState civ, string field)
        {
            switch (field)
            {
                case "stateControl": return civ.Economy.StateControl;
                case "tolerance": return civ.Society.Tolerance;
                case "participation": return civ.PoliticalSystem.Participation;
                case "openness": return civ.Outlook.Openness;
                case "centralization": return civ.PoliticalSystem.Centralization;
                case "hierarchy": return civ.Society.Hierarchy;
                case "ruleOfLaw": return civ.Society.RuleOfLaw;
                case "agrarian": return civ.Economy.Agrarian;
                case "commerce": return civ.Economy.Commerce;
                case "industry": return civ.Economy.Industry;
                case "expansionism": return civ.Outlook.Expansionism;
                default: throw new ArgumentException("Unknown ideology field: " + field);
            }
        }

        public static void Set(CivState civ, string field, double v)
        {
            switch (field)
            {
                case "stateControl": civ.Economy.StateControl = v; break;
                case "tolerance": civ.Society.Tolerance = v; break;
                case "participation": civ.PoliticalSystem.Participation = v; break;
                case "openness": civ.Outlook.Openness = v; break;
                case "centralization": civ.PoliticalSystem.Centralization = v; break;
                case "hierarchy": civ.Society.Hierarchy = v; break;
                case "ruleOfLaw": civ.Society.RuleOfLaw = v; break;
                case "agrarian": civ.Economy.Agrarian = v; break;
                case "commerce": civ.Economy.Commerce = v; break;
                case "industry": civ.Economy.Industry = v; break;
                case "expansionism": civ.Outlook.Expansionism = v; break;
                default: throw new ArgumentException("Unknown ideology field: " + field);
            }
        }

        public static double[] Of(CivState civ)
        {
            return new[]
            {
                civ.Economy.StateControl,
                civ.Society.Tolerance,
                civ.PoliticalSystem.Participation,
                civ.Outlook.Openness,
                civ.PoliticalSystem.Centralization,
                civ.Society.Hierarchy,
            };
        }
    }
}
