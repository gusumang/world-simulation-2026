namespace Earth.Contracts.World
{
    /// <summary>How a civilization is governed (plan 4f-3b). Form "" = traits not set yet. Values in [0,1], 0.5 = normal.</summary>
    public sealed class PoliticalSystem
    {
        /// <summary>A political form id from shared/data/civ-forms.json (tribe, kingdom, republic, ...).</summary>
        public string Form { get; set; } = "";

        public double Centralization { get; set; } = 0.5;

        public double Participation { get; set; } = 0.5;

        public double Legitimacy { get; set; } = 0.5;
    }

    public sealed class CivSociety
    {
        public double Hierarchy { get; set; } = 0.5;

        public double RuleOfLaw { get; set; } = 0.5;

        public double Tolerance { get; set; } = 0.5;

        /// <summary>Press freedom (plan 4e-3a): 0 = fully censored, 1 = fully free. Default 0.5 is not saved.</summary>
        public double PressFreedom { get; set; } = 0.5;

        public bool ShouldSerializePressFreedom() => PressFreedom != 0.5;

        /// <summary>Literacy rate 0..1 (plan 4e-3b). Default 0 is not saved.</summary>
        public double Literacy { get; set; }

        public bool ShouldSerializeLiteracy() => Literacy != 0;
    }

    /// <summary>Shares of the economy; they sum to 1.</summary>
    public sealed class CivEconomy
    {
        public double Agrarian { get; set; } = 1.0 / 3;

        public double Commerce { get; set; } = 1.0 / 3;

        public double Industry { get; set; } = 1.0 / 3;

        /// <summary>How much the state runs the economy, 0 = free market, 1 = state control. Separate from the shares (not part of the sum to 1); default 0.5 is not saved.</summary>
        public double StateControl { get; set; } = 0.5;

        public bool ShouldSerializeStateControl() => StateControl != 0.5;
    }

    public sealed class CivMilitary
    {
        /// <summary>A military form id from shared/data/civ-forms.json (levy, standing_army, ...).</summary>
        public string Form { get; set; } = "";

        public double Professionalism { get; set; } = 0.5;

        public double Mobilization { get; set; } = 0.5;
    }

    public sealed class CivOutlook
    {
        public double Expansionism { get; set; } = 0.5;

        public double Openness { get; set; } = 0.5;
    }

    /// <summary>What a civilization remembers. 0 = nothing; memories fade back towards 0.</summary>
    public sealed class CivMemory
    {
        public double WarTrauma { get; set; }

        public double Humiliation { get; set; }

        public double Prosperity { get; set; }
    }
}
