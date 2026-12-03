using UnityEngine;

namespace Earth.Unity
{
    /// <summary>Globe colours. Civ colours come from the id hash until a colour table exists.</summary>
    public static class CivColors
    {
        public static readonly Color32 Unowned = new Color32(0xC9, 0xC2, 0xA8, 255);
        public static readonly Color32 Ocean = new Color32(0x2F, 0x5D, 0x8A, 255);

        public static Color32 For(string civId)
        {
            var h = Hash(civId);
            var hue = (h % 360u) / 360f;
            var saturation = 0.50f + ((h >> 9) % 3u) * 0.12f;
            var value = 0.70f + ((h >> 12) % 3u) * 0.10f;
            Color32 colour = Color.HSVToRGB(hue, saturation, value);
            colour.a = 255;
            return colour;
        }

        /// <summary>FNV-1a, 32 bit: stable between runs, unlike string.GetHashCode.</summary>
        public static uint Hash(string text)
        {
            var h = 2166136261u;
            foreach (var c in text)
            {
                h = (h ^ c) * 16777619u;
            }

            return h;
        }
    }
}
