using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Earth.Unity
{
    /// <summary>
    /// Country flags that tools/unity-sync.ps1 copies into StreamingAssets/earth/flags/&lt;civId&gt;/:
    /// flag.png|jpg, and flag_era&lt;from&gt;-&lt;to&gt;.png|jpg for flags that change with the era.
    /// </summary>
    public sealed class CivFlags
    {
        private readonly string _dir;
        private readonly Dictionary<string, Texture2D> _loaded = new Dictionary<string, Texture2D>();

        public CivFlags(string dir)
        {
            _dir = dir;
        }

        /// <summary>The civ's flag for its stage (0 = prehistory ... 5 = future); else the era emblem; null when the stage has no emblems either.</summary>
        public Texture2D For(string civId, int stageIndex)
        {
            var folder = Path.Combine(_dir, civId);
            if (!Directory.Exists(folder))
            {
                return UiEmblems.For(civId, stageIndex);
            }

            var names = new List<string>();
            foreach (var path in Directory.GetFiles(folder))
            {
                names.Add(Path.GetFileName(path));
            }

            var file = Pick(names, stageIndex + 1);
            if (file == null)
            {
                return UiEmblems.For(civId, stageIndex);
            }

            var full = Path.Combine(folder, file);
            if (!_loaded.TryGetValue(full, out var texture))
            {
                texture = new Texture2D(2, 2);
                texture.LoadImage(File.ReadAllBytes(full));
                _loaded[full] = texture;
            }

            return texture;
        }

        /// <summary>The era flag whose span holds <paramref name="era"/> (1 prehistory ... 5 contemporary; the future counts as 5), else the plain flag.</summary>
        public static string Pick(IEnumerable<string> fileNames, int era)
        {
            era = Mathf.Min(era, 5);
            string plain = null;
            foreach (var name in fileNames)
            {
                var ext = Path.GetExtension(name).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg")
                {
                    continue;  // Unity's .meta files beside the pictures ("flag_era2.png.meta")
                }

                var stem = Path.GetFileNameWithoutExtension(name);
                if (stem == "flag")
                {
                    plain = name;
                }
                else if (stem.StartsWith("flag_era"))
                {
                    var span = stem.Substring("flag_era".Length).Split('-');
                    if (int.Parse(span[0]) <= era && era <= int.Parse(span[span.Length - 1]))
                    {
                        return name;
                    }
                }
            }

            return plain;
        }
    }
}
