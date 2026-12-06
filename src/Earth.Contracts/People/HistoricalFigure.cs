namespace Earth.Contracts.People
{
    /// <summary>A real person from data/history/people-draft.csv (one non-fictional row).</summary>
    public sealed class HistoricalFigure
    {
        public string Id { get; set; } = "";

        public string NameKo { get; set; } = "";

        public bool IsFemale { get; set; }

        public double BirthYear { get; set; }

        /// <summary>True when the birth year is a guess.</summary>
        public bool BirthEstimated { get; set; }

        public double? DeathYear { get; set; }

        public string CivId { get; set; } = "";

        public string RegionId { get; set; } = "";

        public string? FatherId { get; set; }

        public string? MotherId { get; set; }

        public PersonAbilities Abilities { get; set; } = new PersonAbilities();

        /// <summary>8 values in the order of the decision spec trait names (courage ... fairness).</summary>
        public double[] Traits { get; set; } = new double[0];

        /// <summary>One of <see cref="HistoricalFigureLoader.Offices"/>.</summary>
        public string Office { get; set; } = "";

        public double OfficeFrom { get; set; }

        public double OfficeTo { get; set; }
    }
}
