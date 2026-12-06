namespace Earth.Contracts.Rail
{
    public static class RailLoader
    {
        /// <summary>Parses strictly (unknown fields are errors) and then validates the rail.</summary>
        public static RailData Load(string json, string sourceName)
        {
            var data = JsonContracts.Load<RailData>(json, sourceName);
            RailValidator.Validate(data, sourceName);
            return data;
        }
    }
}
