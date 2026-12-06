namespace Earth.Contracts.People
{
    /// <summary>The four abilities of a key figure, 0..1 (0.5 = average).</summary>
    public sealed class PersonAbilities
    {
        public double Administration { get; set; } = 0.5;

        public double Military { get; set; } = 0.5;

        public double Diplomacy { get; set; } = 0.5;

        public double Learning { get; set; } = 0.5;
    }
}
