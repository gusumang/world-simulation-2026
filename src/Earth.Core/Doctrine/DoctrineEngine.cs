using System.Collections.Generic;
using Earth.Contracts.World;
using Earth.Core.Dynasties;
using Earth.Core.Ideology;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Doctrine
{
    /// <summary>
    /// Ideology doctrines (plan 4e-4b): official ideologies mix toward the regions' leanings, lose grip when the gap stays large,
    /// radicalize under an aggressive leader in a crisis, and split leanings raise unrest. The signboard (official ids) never changes here.
    /// </summary>
    public static partial class DoctrineEngine
    {
        /// <summary>
        /// The shape the civ's official ideology has become: catalog shape plus mixing offsets (leaning axes only) pushed away from 0.5 by
        /// the civ's radicalism. The catalog shape when the civ has no doctrine (always so with the option off).
        /// </summary>
        public static IReadOnlyDictionary<string, double> Shape(SimWorld w, SimOptions o, CivState civ, IdeologyDef def)
        {
            if (!w.Doctrines.TryGetValue(civ.Id, out var doc))
            {
                return def.Shape;
            }

            doc.Ideologies.TryGetValue(def.Id, out var d);
            var reach = doc.Radical * o.DoctrineRules.RadicalReach * 2;
            var shape = new SortedDictionary<string, double>(System.StringComparer.Ordinal);
            foreach (var kv in def.Shape)
            {
                var axis = System.Array.IndexOf(IdeologyAxes.Names, kv.Key);
                var offset = d != null && axis >= 0 ? d.Offsets[axis] : 0;
                shape[kv.Key] = PersonFactory.Clamp01(kv.Value + offset + reach * (kv.Value - 0.5));
            }

            return shape;
        }

        /// <summary>How strongly the official ideology still pulls; 1 without a doctrine.</summary>
        public static double Grip(SimWorld w, CivState civ, string ideologyId)
        {
            return w.Doctrines.TryGetValue(civ.Id, out var doc) && doc.Ideologies.TryGetValue(ideologyId, out var d) ? d.Grip : 1;
        }
    }
}
