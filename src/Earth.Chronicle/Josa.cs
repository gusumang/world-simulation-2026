namespace Earth.Chronicle
{
    public static class Josa
    {
        /// <summary>
        /// Attaches a particle to a word. The particle is given in its form after a final consonant:
        /// 이 을 은 와(과) 으로. Non-Hangul endings count as having no final consonant.
        /// </summary>
        public static string Attach(string word, string particle)
        {
            if (word.Length == 0)
            {
                return word;
            }

            var c = word[word.Length - 1];
            var hasFinal = false;
            var finalIsRieul = false;
            if (c >= 0xAC00 && c <= 0xD7A3)
            {
                var jong = (c - 0xAC00) % 28;
                hasFinal = jong != 0;
                finalIsRieul = jong == 8;
            }

            switch (particle)
            {
                case "이": case "가": return word + (hasFinal ? "이" : "가");
                case "을": case "를": return word + (hasFinal ? "을" : "를");
                case "은": case "는": return word + (hasFinal ? "은" : "는");
                case "와": case "과": return word + (hasFinal ? "과" : "와");
                case "으로": case "로": return word + (hasFinal && !finalIsRieul ? "으로" : "로");
                default: return word + particle;
            }
        }
    }
}
