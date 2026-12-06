namespace Earth.Core.Policies
{
    /// <summary>Numbers of the policy rules (plan 4e-2). All are Claude's drafts; tunable.</summary>
    public sealed class PolicyConfig
    {
        public PolicyCatalog Catalog { get; set; } = PolicyCatalog.Default();

        /// <summary>Years between reviews of the slow policy groups (war posture is checked every tick).</summary>
        public double ReviewYears { get; set; } = 1.0;

        /// <summary>A policy stays on at least this long (war posture excepted).</summary>
        public double HoldYears { get; set; } = 5.0;

        public double OnThreshold { get; set; } = 0.4;

        public double OffThreshold { get; set; } = 0.2;

        /// <summary>Participation below this: the leader alone decides. At or above <see cref="ParticipationHigh"/>: majority vote. Between: consensus.</summary>
        public double ParticipationLow { get; set; } = 0.35;

        public double ParticipationHigh { get; set; } = 0.65;

        /// <summary>Share of yes votes that must be exceeded (majority).</summary>
        public double MajorityShare { get; set; } = 0.5;

        /// <summary>Share of yes votes that must be reached (consensus).</summary>
        public double ConsensusShare { get; set; } = 2.0 / 3.0;

        /// <summary>How far leanings and personality tilt a vote.</summary>
        public double TiltWeight { get; set; } = 0.15;

        public double PeaceYears { get; set; } = 10.0;

        public double MilitaryLow { get; set; } = 0.4;

        public double UnrestHigh { get; set; } = 0.65;

        public double CrimeRiseYears { get; set; } = 10.0;

        public double CrimeRiseMin { get; set; } = 0.02;

        public double CrimeUnrest { get; set; } = 0.05;

        public double CrimePrice { get; set; } = 0.03;

        public double CrimeStability { get; set; } = 0.04;

        public double CrimeRevert { get; set; } = 0.15;

        public double CrackdownCrime { get; set; } = 0.08;

        public double CrimeToStability { get; set; } = 0.02;

        public double MobilizationMilitary { get; set; } = 0.04;

        public double MobilizationStability { get; set; } = -0.02;

        public double MobilizationUnrest { get; set; } = 0.02;

        public double MobilizationTrade { get; set; } = -0.02;

        public double PeaceStability { get; set; } = 0.02;

        public double PeaceTrade { get; set; } = 0.02;

        public double PeaceMilitary { get; set; } = -0.01;

        public double ConscriptionMilitary { get; set; } = 0.03;

        public double ConscriptionUnrest { get; set; } = 0.015;

        public double ProtectionTrade { get; set; } = -0.02;

        public double ProtectionPrice { get; set; } = -0.03;

        public double FreeTradeTrade { get; set; } = 0.02;

        public double RationUnrest { get; set; } = -0.03;

        public double RationPrice { get; set; } = -0.03;

        public double RationFood { get; set; } = -0.01;

        public double CrackdownStability { get; set; } = 0.02;

        public double CrackdownUnrest { get; set; } = 0.01;

        public double WarWillMobilization { get; set; } = 1.3;

        public double WarWillConscription { get; set; } = 1.15;

        public double WarWillPeace { get; set; } = 0.5;

        /// <summary>Added to the pull of a region of a civ that welcomes refugees, for migrants from other civs.</summary>
        public double WelcomePull { get; set; } = 0.3;

        /// <summary>Censorship's unrest push: +CensorUp at first, fading to −CensorDown by CensorTurnYears (yearly).</summary>
        public double CensorUp { get; set; } = 0.08;

        public double CensorDown { get; set; } = 0.05;

        public double CensorTurnYears { get; set; } = 10.0;

        /// <summary>After this long censorship is no longer reviewed: only a coup or a regime change ends it.</summary>
        public double CensorLockYears { get; set; } = 15.0;
    }
}
