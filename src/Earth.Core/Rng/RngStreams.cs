using System;
using System.Collections.Generic;

namespace Earth.Core.Rng
{
    /// <summary>
    /// Independent random streams keyed by name ("rail:incheon_landing", "person:p1"...). Using one stream
    /// never changes another, so an intervention only changes what it actually touches (design §5-2).
    /// </summary>
    public sealed class RngStreams
    {
        private readonly long _seed;
        private readonly SortedDictionary<string, RngStream> _streams = new SortedDictionary<string, RngStream>(StringComparer.Ordinal);

        public RngStreams(long seed)
        {
            _seed = seed;
        }

        public RngStream Get(string key)
        {
            if (!_streams.TryGetValue(key, out var stream))
            {
                stream = RngStream.FromState(RngStream.Mix64(unchecked((ulong)_seed) ^ StableHash.Fnv1a64(key)));
                _streams[key] = stream;
            }

            return stream;
        }

        public SortedDictionary<string, ulong> Snapshot()
        {
            var result = new SortedDictionary<string, ulong>(StringComparer.Ordinal);
            foreach (var pair in _streams)
            {
                result[pair.Key] = pair.Value.State;
            }

            return result;
        }

        /// <summary>Makes the streams exactly match the snapshot: listed streams get their state, unlisted ones are removed.</summary>
        public void Restore(IDictionary<string, ulong> states)
        {
            foreach (var key in new List<string>(_streams.Keys))
            {
                if (!states.ContainsKey(key))
                {
                    _streams.Remove(key);
                }
            }

            foreach (var pair in states)
            {
                if (_streams.TryGetValue(pair.Key, out var existing))
                {
                    existing.State = pair.Value;
                }
                else
                {
                    _streams[pair.Key] = RngStream.FromState(pair.Value);
                }
            }
        }
    }
}
