using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Earth.Unity
{
    /// <summary>The gold era emblems in Resources/UI/Emblems/&lt;stage&gt;: a country without a flag gets one, fixed by its id and stage.</summary>
    public static class UiEmblems
    {
        private static readonly Dictionary<int, Texture2D[]> Loaded = new Dictionary<int, Texture2D[]>();
        private static readonly HashSet<Texture2D> All = new HashSet<Texture2D>();

        /// <summary>The emblem of the country <paramref name="civId"/> in <paramref name="stage"/> (0 = prehistory ... 5 = future); null when that stage has no emblems.</summary>
        public static Texture2D For(string civId, int stage)
        {
            if (!Loaded.TryGetValue(stage, out var list))
            {
                list = Resources.LoadAll<Texture2D>("UI/Emblems/" + stage).OrderBy(t => t.name, System.StringComparer.Ordinal).ToArray();
                Loaded[stage] = list;
                All.UnionWith(list);
            }

            return list.Length == 0 ? null : list[(int)(CivColors.Hash(civId) % (uint)list.Length)];
        }

        /// <summary>True for a picture that <see cref="For"/> returned (a crest then draws it small on the country colour instead of as a flag).</summary>
        public static bool IsEmblem(Texture2D texture) => texture != null && All.Contains(texture);
    }
}
