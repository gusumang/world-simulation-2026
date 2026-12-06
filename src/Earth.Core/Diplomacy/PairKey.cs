namespace Earth.Core.Diplomacy
{
    public static class PairKey
    {
        public static string Of(string a, string b)
        {
            return string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;
        }
    }
}
