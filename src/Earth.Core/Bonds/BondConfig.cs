using System.Collections.Generic;

namespace Earth.Core.Bonds
{
    /// <summary>
    /// Change of the receiver's view of the actor at magnitude 1. Scar is the share that never fades,
    /// ReverseFactor scales the actor's view of the receiver, Hostile records fade slower for a vengeful receiver.
    /// </summary>
    public sealed class BondEffect
    {
        public double Trust { get; set; }

        public double Grudge { get; set; }

        public double HalfLifeYears { get; set; }

        public double Scar { get; set; }

        public double ReverseFactor { get; set; }

        public bool Hostile { get; set; }
    }

    /// <summary>
    /// All numbers of personal bonds and special personalities (plan 4f-3d). Claude's draft values, tunable by the user.
    /// The opinion between civs (<see cref="BondEngine.NationalBonus"/>) runs where no options are at hand and reads <see cref="BondEngine.Fixed"/>
    /// instead: the effect table, family bonus, paranoid/charismatic trust factors and <see cref="NationalOpinionWeight"/> have no effect there when set in SimOptions.BondRules.
    /// </summary>
    public sealed class BondConfig
    {
        public Dictionary<BondKind, BondEffect> Effects { get; set; } = new Dictionary<BondKind, BondEffect>
        {
            [BondKind.Friendship] = E(0.4, 0, 25, 0, 1, false),
            [BondKind.Quarrel] = E(-0.3, 0.2, 15, 0, 1, true),
            [BondKind.Favor] = E(0.3, 0, 30, 0, 0.3, false),
            [BondKind.Betrayal] = E(-0.8, 0.6, 60, 0.3, 0.3, true),
            [BondKind.KinKilled] = E(-0.6, 0.8, 80, 0.4, 0, true),
            [BondKind.Usurped] = E(-0.5, 0.6, 50, 0.2, 0, true),
        };

        // Opinion
        public double GrudgeOpinionWeight { get; set; } = 0.6;

        public double KinSpouse { get; set; } = 0.4;

        public double KinParentChild { get; set; } = 0.3;

        public double KinSibling { get; set; } = 0.1;

        public double PruneHalfLives { get; set; } = 5;

        public double NationalOpinionWeight { get; set; } = 0.3;

        // Meetings
        public double MeetRatePerYear { get; set; } = 0.2;

        public double MeetGoodBase { get; set; } = 0.2;

        public double MeetGoodSimilarity { get; set; } = 0.6;

        public double MeetGoodSociability { get; set; } = 0.2;

        public double MeetMagnitudeMin { get; set; } = 0.3;

        public double MeetMagnitudeMax { get; set; } = 0.7;

        public double LeaderMarriageMagnitude { get; set; } = 0.5;

        // Special personalities
        public double PsychopathChance { get; set; } = 0.01;

        public double ParanoidChance { get; set; } = 0.02;

        public double CharismaticChance { get; set; } = 0.02;

        public double LoyalChance { get; set; } = 0.03;

        public double VengefulChance { get; set; } = 0.03;

        public double SpecialInherit { get; set; } = 0.25;

        public double ParanoidTrustFactor { get; set; } = 0.5;

        public double CharismaticTrustFactor { get; set; } = 1.5;

        public double VengefulHalfLifeFactor { get; set; } = 3;

        public double PsychopathMeetBonus { get; set; } = 0.2;

        public double CharismaticMeetBonus { get; set; } = 0.2;

        // Coups
        public double CoupGrudgeWeight { get; set; } = 2;

        public double CoupTrustWeight { get; set; } = 0.8;

        public double CoupSupportWeight { get; set; } = 0.2;

        public double PsychopathCoupFactor { get; set; } = 1.5;

        public double ParanoidCoupFactor { get; set; } = 0.7;

        public double CharismaticCoupSuccess { get; set; } = 0.1;

        // Assassinations
        public double AssassinGrudgeFactor { get; set; } = 3;

        public double AssassinMinScore { get; set; } = 0.05;

        public double VengefulAssassinFactor { get; set; } = 2;

        // Purges
        public double PurgeRatePerYear { get; set; } = 0.1;

        public double PurgeOpinionMax { get; set; } = -0.1;

        public double PsychopathPurgeFactor { get; set; } = 0.5;

        public double PurgeLegitimacy { get; set; } = 0.02;

        public double PurgeUnrest { get; set; } = 0.02;

        // Appointments and interventions
        public double FavoredWeight { get; set; } = 2;

        public double BetrayalCoupBonus { get; set; } = 0.2;

        public double BetrayalFameLoss { get; set; } = 0.1;

        private static BondEffect E(double trust, double grudge, double halfLife, double scar, double reverse, bool hostile)
        {
            return new BondEffect { Trust = trust, Grudge = grudge, HalfLifeYears = halfLife, Scar = scar, ReverseFactor = reverse, Hostile = hostile };
        }
    }
}
