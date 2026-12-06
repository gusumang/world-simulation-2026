namespace Earth.Contracts.World
{
    /// <summary>The core simulation variables (design §12-1, first set of seven).</summary>
    public enum CoreVariable
    {
        Food,
        Population,
        Technology,
        Faith,
        Military,
        Trade,
        Stability,

        /// <summary>0.5 = normal price of food; higher = dearer (economy skeleton, plan 4f).</summary>
        FoodPrice,

        /// <summary>0.5 = normal; higher = more public discontent (economy skeleton, plan 4f).</summary>
        Unrest,
    }
}
