namespace Earth.Contracts.Rail
{
    /// <summary>A rail civilization's real historical influence, 1 to 10 (docs/civ-influence.md); its land cap grows with it.</summary>
    public sealed class CivInfluenceEntry
    {
        public string CivId { get; set; } = "";

        public double Score { get; set; }
    }
}
