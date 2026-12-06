namespace Earth.Contracts.Interventions
{
    /// <summary>The eleven intervention categories (design §9-2), in the same order as the design document.</summary>
    public enum InterventionCategory
    {
        NaturalDisaster,
        DiseaseBio,
        ManMade,
        Supernatural,
        TechKnowledge,
        IdeologyReligion,
        ResourceEnvironment,
        Person,
        SocialEconomic,
        WorldRule,
        HistoryEdit,
    }

    public enum TargetKind
    {
        Person,
        Region,
        Civ,
        World,

        /// <summary>A rail event: history edits (cancel, reverse, rescale) and decision-point flips target events.</summary>
        Event,
    }
}
