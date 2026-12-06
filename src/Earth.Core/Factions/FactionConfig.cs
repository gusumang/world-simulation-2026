using System;
using System.Collections.Generic;
using Earth.Contracts.World;

namespace Earth.Core.Factions
{
    /// <summary>Numbers of the faction rules (plan 4e-3a). All are Claude's drafts; tunable.</summary>
    public sealed class FactionConfig
    {
        /// <summary>Years between groupings of key people into factions.</summary>
        public double RegroupYears { get; set; } = 5.0;

        /// <summary>A new anchor must be at least this far (leaning distance) from the anchors already chosen.</summary>
        public double SplitDistance { get; set; } = 0.15;

        public int MaxFactions { get; set; } = 4;

        /// <summary>Yearly rate at which members of an inspired person's faction move towards them on the seeded axis.</summary>
        public double FollowRate { get; set; } = 0.02;

        /// <summary>Support score: weight of the leaning distance between a region and a faction.</summary>
        public double DistanceWeight { get; set; } = 4.0;

        /// <summary>Support score: weight of hard times held against the ruling faction.</summary>
        public double RecordWeight { get; set; } = 2.0;

        public double Sharpness { get; set; } = 1.0;

        /// <summary>Coup odds + this × (plotter side's share of ability − 0.5).</summary>
        public double CoupSideWeight { get; set; } = 0.2;

        /// <summary>Quarrel each person on the losing side of a coup gets with the winner (with bonds).</summary>
        public double CoupGrudge { get; set; } = 0.5;

        /// <summary>Years between reference points of the ruling faction's support.</summary>
        public double DropYears { get; set; } = 5.0;

        /// <summary>A support drop of this size is a full threat.</summary>
        public double DropScale { get; set; } = 0.3;

        public double ExposureMemoryYears { get; set; } = 5.0;

        /// <summary>Press freedom by stage, before participation and tolerance.</summary>
        public Dictionary<CivStage, double> PressBase { get; set; } = new Dictionary<CivStage, double>
        {
            [CivStage.Prehistory] = 0.05,
            [CivStage.Medieval] = 0.1,
            [CivStage.EarlyModern] = 0.3,
            [CivStage.Modern] = 0.8,
            [CivStage.Contemporary] = 1.0,
            [CivStage.Future] = 1.0,
        };

        /// <summary>Official ideologies that set press freedom themselves (the lowest one wins). Not part of any ideology distance.</summary>
        public SortedDictionary<string, double> PressByIdeology { get; set; } = new SortedDictionary<string, double>(StringComparer.Ordinal)
        {
            ["communism"] = 0.1,
            ["socialism"] = 0.15,
            ["planned_economy"] = 0.15,
            ["fascism"] = 0.1,
            ["nazism"] = 0.05,
            ["theocratic_faith"] = 0.2,
        };

        public double PressDrift { get; set; } = 0.02;

        /// <summary>The press freedom target is multiplied by this while censorship is on.</summary>
        public double CensorshipPressFactor { get; set; } = 0.2;

        /// <summary>Yearly rate of a crime between two factions (× anchor distance / 0.5 × era factor).</summary>
        public double CrimeRate { get; set; } = 0.02;

        public double CrimeEarlyFactor { get; set; } = 2.0;

        public double CrimeModernFactor { get; set; } = 1.0;

        /// <summary>Support score taken from a faction whose crime was exposed.</summary>
        public double ScandalPenalty { get; set; } = 0.5;

        public double ScandalYears { get; set; } = 8.0;

        public double ScandalLegitimacy { get; set; } = 0.03;
    }
}
