using Earth.Contracts.World;

namespace Earth.Core.Dynasties
{
    public enum SuccessionRule
    {
        Hereditary,
        HereditaryAdult,
        Elective,
        ElitesOnlyElective,
        Appointed,
    }

    public static class DynastyForms
    {
        public static bool IsHereditary(this SuccessionRule rule) => rule == SuccessionRule.Hereditary || rule == SuccessionRule.HereditaryAdult;

        public static bool IsElective(this SuccessionRule rule) => rule == SuccessionRule.Elective || rule == SuccessionRule.ElitesOnlyElective;

        public static SuccessionRule RuleOf(CivState civ, DynastyConfig cfg)
        {
            var form = civ.PoliticalSystem.Form;
            if (cfg.In(cfg.Hereditary, form))
            {
                return SuccessionRule.Hereditary;
            }

            if (cfg.In(cfg.HereditaryAdult, form))
            {
                return SuccessionRule.HereditaryAdult;
            }

            if (cfg.In(cfg.Elective, form))
            {
                return cfg.ElitesOnly(civ) ? SuccessionRule.ElitesOnlyElective : SuccessionRule.Elective;
            }

            return SuccessionRule.Appointed;
        }

        /// <summary>Hereditary forms and monarchies with an elected leader keep a royal house.</summary>
        public static bool HasRulingHouse(CivState civ, DynastyConfig cfg)
        {
            var form = civ.PoliticalSystem.Form;
            return cfg.In(cfg.Hereditary, form) || cfg.In(cfg.HereditaryAdult, form) || cfg.In(cfg.RoyalHouseKept, form);
        }
    }
}
