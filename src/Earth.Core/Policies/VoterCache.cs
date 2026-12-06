using System;
using System.Collections.Generic;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Dynasties;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Policies
{
    /// <summary>Voters per civ for one review pass: one scan of the living instead of one per decision.</summary>
    internal sealed class VoterCache
    {
        private readonly SimWorld _world;
        private readonly SimOptions _options;
        private readonly Dictionary<string, List<Person>> _active = new Dictionary<string, List<Person>>(StringComparer.Ordinal);
        private readonly Dictionary<string, IReadOnlyList<Person>> _voters = new Dictionary<string, IReadOnlyList<Person>>(StringComparer.Ordinal);
        private bool _scanned;

        public VoterCache(SimWorld world, SimOptions options)
        {
            _world = world;
            _options = options;
        }

        /// <summary>The living leader first, then the other active key people of the civ in id order. Empty without Dynasties or a leader.</summary>
        public IReadOnlyList<Person> Of(CivState civ)
        {
            if (_voters.TryGetValue(civ.Id, out var cached))
            {
                return cached;
            }

            var voters = new List<Person>();
            var leader = _options.Dynasties ? DynastyEffects.LeaderOf(_world, civ.Id) : null;
            if (leader != null)
            {
                Scan();
                voters.Add(leader);
                if (_active.TryGetValue(civ.Id, out var people))
                {
                    foreach (var p in people)
                    {
                        if (p.Id != leader.Id)
                        {
                            voters.Add(p);
                        }
                    }
                }
            }

            _voters[civ.Id] = voters;
            return voters;
        }

        private void Scan()
        {
            if (_scanned)
            {
                return;
            }

            _scanned = true;
            foreach (var p in _world.Living.Values)
            {
                if (p.Active && p.CivId != null)
                {
                    if (!_active.TryGetValue(p.CivId, out var list))
                    {
                        list = new List<Person>();
                        _active[p.CivId] = list;
                    }

                    list.Add(p);
                }
            }
        }
    }
}
