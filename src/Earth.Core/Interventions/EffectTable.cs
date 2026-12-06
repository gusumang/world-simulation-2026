using System.Collections.Generic;
using System.IO;
using Earth.Contracts;
using Earth.Contracts.Interventions;
using Earth.Contracts.World;
using Newtonsoft.Json;

namespace Earth.Core.Interventions
{
    /// <summary>
    /// Effect of each intervention, read from shared/data/intervention-effects.json (embedded in this assembly).
    /// An id missing from the table has no effect: there is no category fallback.
    /// </summary>
    public sealed class EffectTable
    {
        private const string Path = "intervention-effects.json";

        private sealed class File
        {
            public Dictionary<string, double> Magnitudes { get; set; } = new Dictionary<string, double>();

            public Dictionary<string, EffectSpec> Interventions { get; set; } = new Dictionary<string, EffectSpec>();
        }

        private static readonly System.Lazy<EffectTable> Embedded = new System.Lazy<EffectTable>(Load);

        private File _file = new File();

        /// <summary>The embedded table, read once and shared (it is never changed after loading).</summary>
        public static EffectTable Default() => Embedded.Value;

        private static EffectTable Load()
        {
            using var stream = typeof(EffectTable).Assembly.GetManifestResourceStream(Path)
                ?? throw new ContractException(Path, "embedded effect table is missing");
            using var reader = new StreamReader(stream);
            return FromJson(reader.ReadToEnd());
        }

        public static EffectTable FromJson(string json)
        {
            var file = JsonConvert.DeserializeObject<File>(json) ?? throw new ContractException(Path, "empty effect table");
            var table = new EffectTable { _file = file };
            foreach (var spec in file.Interventions.Values)
            {
                foreach (var e in spec.Instant)
                {
                    if (e.Exact == null)
                    {
                        table.Magnitude(e.Mag);
                    }
                }

                foreach (var l in spec.Lasting)
                {
                    table.Magnitude(l.Mag);
                }
            }

            return table;
        }

        public EffectSpec? Spec(string defId) => _file.Interventions.TryGetValue(defId, out var s) ? s : null;

        public double Magnitude(string name) =>
            _file.Magnitudes.TryGetValue(name, out var m) ? m : throw new ContractException(Path, "unknown magnitude '" + name + "'");

        public double Delta(VarEffect e) => e.Exact ?? e.Sign * Magnitude(e.Mag);

        /// <summary>The instant effect at strength 1, before stage filters and factors.</summary>
        public IReadOnlyList<(CoreVariable variable, double baseDelta)> For(InterventionDef def)
        {
            var result = new List<(CoreVariable variable, double baseDelta)>();
            var spec = Spec(def.Id);
            if (spec == null || spec.Mode == EffectMode.Inert)
            {
                return result;
            }

            foreach (var e in spec.Instant)
            {
                result.Add((e.Variable, Delta(e)));
            }

            return result;
        }
    }
}
