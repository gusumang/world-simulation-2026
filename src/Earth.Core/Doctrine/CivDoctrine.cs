using System;
using System.Collections.Generic;
using System.Linq;

namespace Earth.Core.Doctrine
{
    /// <summary>What a civ's official ideologies have become (plan 4e-4b).</summary>
    public sealed class CivDoctrine
    {
        /// <summary>How far the regions' leanings are apart, measured in the last yearly batch.</summary>
        public double Split { get; set; }

        /// <summary>0..1: how far the civ's official ideologies are pushed to their extremes.</summary>
        public double Radical { get; set; }

        /// <summary>Doctrine of each official ideology, by ideology id.</summary>
        public SortedDictionary<string, IdeologyDoctrine> Ideologies { get; set; } = new SortedDictionary<string, IdeologyDoctrine>(StringComparer.Ordinal);

        public CivDoctrine Copy()
        {
            var c = new CivDoctrine { Split = Split, Radical = Radical };
            foreach (var kv in Ideologies)
            {
                c.Ideologies[kv.Key] = kv.Value.Copy();
            }

            return c;
        }
    }

    /// <summary>One official ideology's doctrine.</summary>
    public sealed class IdeologyDoctrine
    {
        /// <summary>0..1: how strongly the ideology still pulls (decline).</summary>
        public double Grip { get; set; } = 1;

        /// <summary>Shape shift from mixing, per leaning axis (IdeologyAxes.Names order).</summary>
        public double[] Offsets { get; set; } = new double[6];

        public IdeologyDoctrine Copy() => new IdeologyDoctrine { Grip = Grip, Offsets = Offsets.ToArray() };
    }
}
