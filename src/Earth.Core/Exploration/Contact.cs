namespace Earth.Core.Exploration
{
    /// <summary>Two neighbouring regions that know about each other. Region ids are in ordinal order; the key is "a|b".</summary>
    public sealed class Contact
    {
        public string RegionA { get; set; } = "";

        public string RegionB { get; set; } = "";

        public double Year { get; set; }

        /// <summary>The <c>explore.discovered</c> event, or "" for contacts the world started with.</summary>
        public string CausalId { get; set; } = "";
    }
}
