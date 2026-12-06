using System.Collections.Generic;

namespace Earth.Core.Diplomacy
{
    /// <summary>
    /// Change of the receiver's view of the actor at magnitude 1. Scar is the share that never fades,
    /// ReverseFactor scales the actor's view of the receiver, Hostile events recover faster with trade and shared culture.
    /// </summary>
    public sealed class RelationEffect
    {
        public double Trust { get; set; }

        public double Fear { get; set; }

        public double Dependence { get; set; }

        public double Grudge { get; set; }

        public double HalfLifeYears { get; set; }

        public double Scar { get; set; }

        public double ReverseFactor { get; set; }

        public bool Hostile { get; set; }
    }

    /// <summary>All diplomacy tuning values (design values, to be adjusted by playtests).</summary>
    public sealed class DiplomacyConfig
    {
        public Dictionary<RelationEventKind, RelationEffect> Effects { get; set; } = new Dictionary<RelationEventKind, RelationEffect>();

        public double AllyOpinion { get; set; } = 0.5;

        public double BreakOpinion { get; set; } = -0.2;

        public double AllianceRatePerYear { get; set; } = 0.02;

        public double PruneHalfLives { get; set; } = 20;

        public double DependenceRecoveryBoost { get; set; } = 2.0;

        public double SameCultureRecovery { get; set; } = 1.5;

        public double DifferentCultureRecovery { get; set; } = 0.7;

        public double CultureOpinion { get; set; } = 0.1;

        public double DependenceWeight { get; set; } = 0.3;

        public double GrudgeWeight { get; set; } = 0.5;

        public double FearWeight { get; set; } = 0.2;

        public static DiplomacyConfig Default()
        {
            var c = new DiplomacyConfig();
            c.Effects[RelationEventKind.Aid] = E(0.3, 0, 0.1, 0, 30, 0, 0.3, false);
            c.Effects[RelationEventKind.Insult] = E(-0.2, 0, 0, 0.1, 10, 0, 0.5, true);
            c.Effects[RelationEventKind.Betrayal] = E(-0.6, 0, 0, 0.4, 60, 0.2, 0.5, true);
            c.Effects[RelationEventKind.Massacre] = E(-0.8, 0.5, 0, 0.8, 200, 0.6, 0, true);
            c.Effects[RelationEventKind.Marriage] = E(0.4, 0, 0.1, 0, 80, 0, 1, false);
            c.Effects[RelationEventKind.TradeDeal] = E(0.1, 0, 0.4, 0, 50, 0, 1, false);
            c.Effects[RelationEventKind.AllianceFormed] = E(0.3, 0, 0.2, 0, 100, 0, 1, false);
            c.Effects[RelationEventKind.AllianceBroken] = E(-0.5, 0, 0, 0.3, 80, 0.1, 0.5, true);
            c.Effects[RelationEventKind.WarDeclared] = E(-0.5, 0.3, 0, 0.4, 40, 0.1, 0.5, true);
            c.Effects[RelationEventKind.Conquered] = E(-0.7, 0.5, 0, 0.7, 150, 0.4, 0, true);
            c.Effects[RelationEventKind.PeaceTreaty] = E(0.1, 0, 0, 0, 30, 0, 1, false);
            return c;
        }

        private static RelationEffect E(double trust, double fear, double dep, double grudge, double halfLife, double scar, double reverse, bool hostile)
        {
            return new RelationEffect
            {
                Trust = trust,
                Fear = fear,
                Dependence = dep,
                Grudge = grudge,
                HalfLifeYears = halfLife,
                Scar = scar,
                ReverseFactor = reverse,
                Hostile = hostile,
            };
        }
    }
}
