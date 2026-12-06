namespace Earth.Core.Trade
{
    /// <summary>An open trade route between two neighbouring civilizations. A is the ordinal-smaller id; the key is "a|b".</summary>
    public sealed class TradeRoute
    {
        public string A { get; set; } = "";

        public string B { get; set; } = "";

        public double OpenedYear { get; set; }

        public double LastDealYear { get; set; }

        /// <summary>Recomputed every tick from the border regions.</summary>
        public double Volume { get; set; }

        public string OpenCausalId { get; set; } = "";
    }
}
