using System;
using System.Collections.Generic;
using Earth.Contracts;
using Earth.Core.World;
using Newtonsoft.Json.Linq;

namespace Earth.Core.Wars
{
    /// <summary>Which regions touch each other. Fixed configuration, not world state.</summary>
    public sealed class WorldAdjacency
    {
        private static readonly IReadOnlyList<string> None = new string[0];
        private readonly Dictionary<string, SortedSet<string>> _map = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);

        public static WorldAdjacency FromPairs(IEnumerable<(string, string)> pairs)
        {
            var a = new WorldAdjacency();
            foreach (var (x, y) in pairs)
            {
                a.Add(x, y);
                a.Add(y, x);
            }

            return a;
        }

        /// <summary>Loads <c>{ "pairs": [["r1","r2"], ...] }</c>. Bad shapes, empty ids and self pairs are rejected.</summary>
        public static WorldAdjacency FromJson(string json, string path)
        {
            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (Newtonsoft.Json.JsonException e)
            {
                throw new ContractException(path, "adjacency json is not valid: " + e.Message);
            }

            if (!(root["pairs"] is JArray pairs))
            {
                throw new ContractException(path, "adjacency json needs a 'pairs' array");
            }

            var list = new List<(string, string)>();
            for (var i = 0; i < pairs.Count; i++)
            {
                if (!(pairs[i] is JArray pair) || pair.Count != 2
                    || pair[0].Type != JTokenType.String || pair[1].Type != JTokenType.String)
                {
                    throw new ContractException(path, "pairs[" + i + "] must be [regionId, regionId]");
                }

                var x = (string)pair[0]!;
                var y = (string)pair[1]!;
                if (x.Length == 0 || y.Length == 0)
                {
                    throw new ContractException(path, "pairs[" + i + "] has an empty region id");
                }

                if (x == y)
                {
                    throw new ContractException(path, "pairs[" + i + "] joins region '" + x + "' to itself");
                }

                list.Add((x, y));
            }

            return FromPairs(list);
        }

        /// <summary>Every region named here must exist in the world.</summary>
        public void ValidateAgainst(SimWorld world)
        {
            foreach (var id in _map.Keys)
            {
                if (world.Region(id) == null)
                {
                    throw new ContractException("WorldAdjacency", "adjacency names unknown region '" + id + "'");
                }
            }
        }

        /// <summary>Neighbouring region pairs (a region owned by civA, a region owned by civB), ordinal order.</summary>
        public IReadOnlyList<(string, string)> BorderPairs(SimWorld world, string civA, string civB)
        {
            var result = new List<(string, string)>();
            foreach (var region in world.Regions.Values)
            {
                if (region.OwnerCivId != civA)
                {
                    continue;
                }

                foreach (var n in NeighborsOf(region.Id))
                {
                    if (world.Region(n)?.OwnerCivId == civB)
                    {
                        result.Add((region.Id, n));
                    }
                }
            }

            return result;
        }

        public bool CivsTouch(SimWorld world, string civA, string civB)
        {
            return BorderPairs(world, civA, civB).Count > 0;
        }

        /// <summary>A copy that keeps only pairs that are contacts or lie inside one civilization land.</summary>
        public WorldAdjacency Contacted(SimWorld world)
        {
            var result = new WorldAdjacency();
            foreach (var pair in _map)
            {
                foreach (var other in pair.Value)
                {
                    if (string.CompareOrdinal(pair.Key, other) >= 0)
                    {
                        continue;
                    }

                    var owner = world.Region(pair.Key)?.OwnerCivId;
                    if (Earth.Core.Exploration.ExplorationEngine.InContact(world, pair.Key, other)
                        || (owner != null && owner == world.Region(other)?.OwnerCivId))
                    {
                        result.Add(pair.Key, other);
                        result.Add(other, pair.Key);
                    }
                }
            }

            return result;
        }

        public bool AreNeighbors(string regionA, string regionB)
        {
            return _map.TryGetValue(regionA, out var set) && set.Contains(regionB);
        }

        public IReadOnlyList<string> NeighborsOf(string regionId)
        {
            return _map.TryGetValue(regionId, out var set) ? new List<string>(set) : None;
        }

        private void Add(string from, string to)
        {
            if (!_map.TryGetValue(from, out var set))
            {
                set = new SortedSet<string>(StringComparer.Ordinal);
                _map[from] = set;
            }

            set.Add(to);
        }
    }
}
