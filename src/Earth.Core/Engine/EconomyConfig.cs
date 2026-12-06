namespace Earth.Core.Engine
{
    /// <summary>Economy skeleton settings (plan 4f-4). Values are Claude's design drafts; tunable.</summary>
    public sealed class EconomyConfig
    {
        /// <summary>Chance per year that a region of normal (factor 1.0) terrain has a drought.</summary>
        public double DroughtChancePerYear { get; set; } = 0.02;

        /// <summary>Relative change of Food when a drought hits.</summary>
        public double DroughtFoodDelta { get; set; } = -0.25;
    }
}
