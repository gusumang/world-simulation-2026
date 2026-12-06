namespace Earth.Contracts.Causality
{
    /// <summary>How long causal records are kept in detail (design §5-4).</summary>
    public sealed class CausalRetention
    {
        /// <summary>Per-person records stay detailed for the person's generation plus this many later generations; then they are summarized.</summary>
        public int PersonGenerations { get; set; } = 2;

        /// <summary>Region records are never deleted.</summary>
        public bool RegionForever { get; set; } = true;
    }
}
