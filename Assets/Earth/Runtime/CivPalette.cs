using System.Collections.Generic;
using Earth.Contracts.Render;
using Earth.Core.Wars;
using UnityEngine;

namespace Earth.Unity
{
    /// <summary>
    /// Owner colours that tell neighbours apart. Each civ takes a colour the first time it owns a region and keeps it:
    /// out of a fixed set of well separated colours, the one its neighbours use least (then the least used overall).
    /// Past the set size the colours are reused with a slightly lighter or darker shade, so two civs never share a colour.
    /// </summary>
    public sealed class CivPalette
    {
        private static readonly Color32[] Base =
        {
            new Color32(0xD0, 0x3B, 0x3B, 255), // red
            new Color32(0x3F, 0x6F, 0xD8, 255), // blue
            new Color32(0xE8, 0x93, 0x2A, 255), // orange
            new Color32(0x8E, 0x4B, 0xC4, 255), // violet
            new Color32(0x1F, 0xA8, 0xA0, 255), // teal
            new Color32(0xE0, 0xC3, 0x35, 255), // gold
            new Color32(0xC8, 0x4B, 0x96, 255), // magenta
            new Color32(0x8A, 0x5A, 0x34, 255), // brown
            new Color32(0x37, 0xA9, 0xDE, 255), // sky
            new Color32(0xE2, 0x7D, 0x8C, 255), // rose
            new Color32(0x4B, 0x4F, 0xA8, 255), // indigo
            new Color32(0x94, 0xB8, 0x3C, 255), // lime
            new Color32(0xB5, 0x3A, 0x1E, 255), // rust
            new Color32(0x3F, 0x8F, 0x5A, 255), // jade
            new Color32(0x7C, 0x8C, 0x9E, 255), // slate
            new Color32(0xE0, 0x5E, 0x2F, 255), // vermilion
        };

        private const int Shades = 4;

        private readonly WorldAdjacency _adjacency;
        private readonly Dictionary<string, Color32> _colours = new Dictionary<string, Color32>();
        private readonly Dictionary<string, int> _slot = new Dictionary<string, int>();
        private readonly int[] _uses = new int[Base.Length * Shades];

        /// <param name="adjacency">Cell neighbours; null = colours from the id hash only (no neighbour check).</param>
        public CivPalette(WorldAdjacency adjacency)
        {
            _adjacency = adjacency;
        }

        public Color32 For(string civId, IRenderView view)
        {
            if (_adjacency == null)
            {
                return CivColors.For(civId);
            }

            if (_colours.TryGetValue(civId, out var known))
            {
                return known;
            }

            var slot = Choose(civId, view);
            _slot[civId] = slot;
            _uses[slot]++;
            var colour = Shade(Base[slot % Base.Length], slot / Base.Length);
            _colours[civId] = colour;
            return colour;
        }

        /// <summary>The colour a civ already took; a civ that never owned land (not given one by <see cref="For"/>) has its id hash colour.</summary>
        public Color32 Known(string civId)
        {
            return _adjacency != null && _colours.TryGetValue(civId, out var colour) ? colour : CivColors.For(civId);
        }

        private int Choose(string civId, IRenderView view)
        {
            var owners = new Dictionary<string, string>();
            foreach (var region in view.World.Regions)
            {
                if (region.OwnerCivId != null)
                {
                    owners[region.Id] = region.OwnerCivId;
                }
            }

            var neighbourUse = new int[_uses.Length];
            foreach (var region in view.World.Regions)
            {
                if (region.OwnerCivId != civId)
                {
                    continue;
                }

                foreach (var next in _adjacency.NeighborsOf(region.Id))
                {
                    if (owners.TryGetValue(next, out var other) && other != civId && _slot.TryGetValue(other, out var slot))
                    {
                        neighbourUse[slot]++;
                    }
                }
            }

            // Shade 0 of every base colour first, then shade 1, and so on.
            var best = 0;
            for (var s = 1; s < _uses.Length; s++)
            {
                if (Better(s, best, neighbourUse))
                {
                    best = s;
                }
            }

            return best;
        }

        private bool Better(int candidate, int best, int[] neighbourUse)
        {
            if (neighbourUse[candidate] != neighbourUse[best])
            {
                return neighbourUse[candidate] < neighbourUse[best];
            }

            if (_uses[candidate] != _uses[best])
            {
                return _uses[candidate] < _uses[best];
            }

            return candidate < best;
        }

        private static Color32 Shade(Color32 colour, int shade)
        {
            var factor = new[] { 1f, 0.82f, 1.15f, 0.68f }[shade % Shades];
            Color.RGBToHSV(colour, out var h, out var s, out var v);
            Color32 shaded = Color.HSVToRGB(h, s, Mathf.Clamp01(v * factor));
            shaded.a = 255;
            return shaded;
        }
    }
}
