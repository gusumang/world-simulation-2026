namespace Earth.Core.Ideology
{
    /// <summary>An idea planted in a person (inspiration): pulls one leaning axis until <see cref="UntilYear"/>.</summary>
    public sealed class IdeaSeed
    {
        public string PersonId { get; set; } = "";

        public string Axis { get; set; } = "";

        public double UntilYear { get; set; }

        public string? CausalId { get; set; }
    }
}
