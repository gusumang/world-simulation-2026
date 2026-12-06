namespace Earth.Core.Dynasties
{
    public enum HouseKind
    {
        /// <summary>The house the leader comes from (royal house).</summary>
        Ruling,

        /// <summary>A high-standing house of the civ.</summary>
        Noble,
    }

    public sealed class House
    {
        public string Id { get; set; } = "";

        public string CivId { get; set; } = "";

        public HouseKind Kind { get; set; }

        public string FounderId { get; set; } = "";

        /// <summary>Family name given by the host namer; null when the culture uses none.</summary>
        [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)]
        public string? Surname { get; set; }

        public double FoundedYear { get; set; }

        public double? EndedYear { get; set; }
    }

    /// <summary>Who leads a civ and since when. TermEnds is set only under elective rule.</summary>
    public sealed class LeaderRecord
    {
        public string CivId { get; set; } = "";

        public string PersonId { get; set; } = "";

        public double Since { get; set; }

        public double? TermEnds { get; set; }
    }
}
