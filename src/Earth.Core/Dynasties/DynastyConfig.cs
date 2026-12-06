using System;
using Earth.Contracts.World;

namespace Earth.Core.Dynasties
{
    /// <summary>All numbers of houses, marriage and succession (plan 4f-3c). Claude's draft values, tunable by the user.</summary>
    public sealed class DynastyConfig
    {
        /// <summary>Life rules run in batches of this many years (1/12 = monthly).</summary>
        public double StepYears { get; set; } = 1.0 / 12;

        // Counts, indexed by (int)CivStage
        public int[] ActiveCapByStage { get; set; } = { 10, 40, 50, 100, 100, 100 };

        public int[] NobleHousesByStage { get; set; } = { 0, 3, 3, 3, 3, 3 };

        public int RulingHeirsActive { get; set; } = 10;

        public int NobleHeirsActive { get; set; } = 3;

        // Founding
        public double HeadAgeMin { get; set; } = 30;

        public double HeadAgeMax { get; set; } = 50;

        public int ChildrenMin { get; set; } = 1;

        public int ChildrenMax { get; set; } = 4;

        public double TraitNoise { get; set; } = 0.1;

        public double AbilityAdultAge { get; set; } = 20;

        // Marriage and births
        public double MarryRatePerYear { get; set; } = 0.3;

        public double WomanAgeMin { get; set; } = 16;

        public double WomanAgeMax { get; set; } = 45;

        public double ManAgeMin { get; set; } = 16;

        public double ManAgeMax { get; set; } = 60;

        public double NobleMarriageLegitimacy { get; set; } = 0.05;

        public double BirthRatePerYear { get; set; } = 0.2;

        public int MaxChildren { get; set; } = 8;

        // Death
        public double DeathBase { get; set; } = 0.01;

        public double DeathGompertz { get; set; } = 0.0003;

        public double DeathAgeRate { get; set; } = 0.085;

        public double[] MedicalByStage { get; set; } = { 1.5, 1.5, 1.0, 0.5, 0.5, 0.5 };

        public double HealthDeath { get; set; } = 2;

        public double ChildDeath { get; set; } = 0.03;

        public double ChildAge { get; set; } = 5;

        public double HealthRecovery { get; set; } = 0.1;

        public double OldAge { get; set; } = 60;

        public double OldHealthLoss { get; set; } = 0.01;

        // Fame
        public double FameReign { get; set; } = 0.02;

        public double FameVictory { get; set; } = 0.1;

        public double FameDefeat { get; set; } = 0.1;

        public double FameMarriage { get; set; } = 0.03;

        public double FameDecay { get; set; } = 0.05;

        // Slimming the dead
        public double StripAfterYears { get; set; } = 100;

        public double StripEveryYears { get; set; } = 10;

        // Reasons a leader changes
        public double BattleDeath { get; set; } = 0.02;

        public double BattleLoserFactor { get; set; } = 2;

        public double AssassinationBase { get; set; } = 0.005;

        public double AssassinationUnrest { get; set; } = 2;

        public double TermYears { get; set; } = 5;

        public double AbdicationAge { get; set; } = 65;

        public double AbdicationHealth { get; set; } = 0.4;

        public double AbdicationRate { get; set; } = 0.1;

        public double RebelShare { get; set; } = 0.5;

        public double RebelAmbitionMin { get; set; } = 0.7;

        // Succession
        public double MinorAge { get; set; } = 16;

        public double MinorLegitimacy { get; set; } = 0.05;

        public double NotChildLegitimacy { get; set; } = 0.05;

        public double ExtinctLegitimacy { get; set; } = 0.15;

        public double ExtinctUnrest { get; set; } = 0.1;

        public double ElectionAge { get; set; } = 35;

        public double ElectionAmbition { get; set; } = 0.6;

        public double ElectionFameModern { get; set; } = 0.2;

        public double ElectionFameEarly { get; set; } = 0.3;

        public int ElectionVirtualSlots { get; set; } = 3;

        public double DictatorSonShare { get; set; } = 0.7;

        public double TheocracyFaith { get; set; } = 2;

        public double RetroMinAge { get; set; } = 25;

        public int RetroChildrenMax { get; set; } = 3;

        // Coups
        public double CoupRate { get; set; } = 0.05;

        public double CoupThreshold { get; set; } = 0.15;

        public double CoupBaseSuccess { get; set; } = 0.5;

        public double CoupMilitary { get; set; } = 0.3;

        public double CoupLeaderDeath { get; set; } = 0.5;

        public double CoupLegitimacy { get; set; } = 0.15;

        public double CoupFailLegitimacy { get; set; } = 0.02;

        public double CoupMarriedFactor { get; set; } = 0.5;

        public double CoupParticipation { get; set; } = 1.2;

        // Political marriages
        public double DiploMarriageRate { get; set; } = 0.05;

        public double DiploOpinionMin { get; set; } = 0.2;

        public double NobleMarriageScale { get; set; } = 0.4;

        public double PeaceMinYears { get; set; } = 3;

        public double PeaceMomentumMax { get; set; } = 0.3;

        public double PeaceStrengthMax { get; set; } = 0.7;

        public double PeaceMarriageRate { get; set; } = 0.2;

        // Leader effects
        public double AdminStability { get; set; } = 0.03;

        public double GreedUnrest { get; set; } = 0.03;

        public double CrueltyUnrest { get; set; } = 0.02;

        public double LearningTech { get; set; } = 0.01;

        public double MilitaryStrength { get; set; } = 0.2;

        public double DiplomacyRate { get; set; } = 0.4;

        // Interventions
        public double ReviveYears { get; set; } = 5;

        public double IllnessDamage { get; set; } = 0.6;

        // Form groups (ids of shared/data/civ-forms.json). Any other form is appointed: theocracy, dictatorship, one_party, technocracy.
        public string[] Hereditary { get; set; } = { "kingdom", "feudal_monarchy", "empire", "absolute_monarchy" };

        public string[] HereditaryAdult { get; set; } = { "tribe", "chiefdom" };

        public string[] Elective { get; set; } = { "democracy", "republic", "city_republic", "constitutional_monarchy" };

        /// <summary>Elective forms where only high houses stand: always city_republic, and republic before the Modern stage.</summary>
        public string[] ElitesOnlyElective { get; set; } = { "city_republic" };

        /// <summary>Forms that keep a royal house although the leader is elected.</summary>
        public string[] RoyalHouseKept { get; set; } = { "constitutional_monarchy" };

        public bool In(string[] group, string form)
        {
            return Array.IndexOf(group, form) >= 0;
        }

        public bool ElitesOnly(CivState civ)
        {
            var form = civ.PoliticalSystem.Form;
            return In(ElitesOnlyElective, form) || (form == "republic" && civ.Stage < CivStage.Modern);
        }

        public int ActiveCap(CivStage s) => ActiveCapByStage[(int)s];

        public int NobleHouses(CivStage s) => NobleHousesByStage[(int)s];

        public double Medical(CivStage s) => MedicalByStage[(int)s];
    }
}
