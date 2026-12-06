namespace Earth.Core.Social
{
    /// <summary>One ordinary inhabitant of a held region (a sample of the region's population).</summary>
    public sealed class Resident
    {
        public string Id { get; set; } = "";

        public string RegionId { get; set; } = "";

        public double BirthYear { get; set; }

        public bool IsFemale { get; set; }

        public string LineageId { get; set; } = "";

        public string? MotherId { get; set; }

        /// <summary>The action id being carried on ("" = none yet). Only used when SimOptions.ResidentAI is on.</summary>
        public string Action { get; set; } = "";

        public double ActionUntilYear { get; set; }

        public double Fatigue { get; set; }
    }

    /// <summary>Marks a region whose residents are kept. Inactive = the user left; residents stay stored.</summary>
    public sealed class RegionHold
    {
        public string RegionId { get; set; } = "";

        public bool Active { get; set; }

        /// <summary>The year the residents were last advanced to.</summary>
        public double SinceYear { get; set; }

        public long Births { get; set; }

        /// <summary>The leader's order for this region: an action id ("" = none). Set by a leader or a test; used when ResidentAI is on.</summary>
        public string Order { get; set; } = "";

        public double OrderStrength { get; set; }

        /// <summary>The order the residents' current actions already answer to.</summary>
        public string OrderSeen { get; set; } = "";

        /// <summary>True while hunger or threat is past its interrupt level.</summary>
        public bool Alarm { get; set; }

        public long Deaths { get; set; }
    }
}
