namespace Earth.Core.Wars
{
    /// <summary>
    /// A conquered region the rail does not decide any more. RailOwnerId is the rail's owner when the override was
    /// (re)based; RailChangedYear is when the rail owner was first seen to differ (the old owner's chance to reclaim starts).
    /// </summary>
    public enum OverrideKind
    {
        Conquest,
        Settlement,

        /// <summary>A region that broke away from its civ.</summary>
        Secession,
    }

    public sealed class OwnerOverride
    {
        /// <summary>A conquest can be reclaimed; a settlement of unowned land gives way as soon as the rail names an owner.</summary>
        public OverrideKind Kind { get; set; }

        public string RegionId { get; set; } = "";

        public string CivId { get; set; } = "";

        public string RailOwnerId { get; set; } = "";

        public double ConqueredYear { get; set; }

        public string ConquestCausalId { get; set; } = "";

        public double? RailChangedYear { get; set; }
    }
}
