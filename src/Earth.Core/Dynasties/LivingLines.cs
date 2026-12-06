using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Earth.Contracts.People;
using Earth.Core.World;

namespace Earth.Core.Dynasties
{
    /// <summary>
    /// The people who are alive or have a living descendant, for skipping dead branches when walking a family tree (speed only, same result).
    /// Kept per world and topped up with the living each year; built afresh every <see cref="RebuildYears"/> so the long dead fall out.
    /// The dead may stay in a while, which only walks a little more. Family links never change after a person is made, so the set stays closed under parents.
    /// </summary>
    internal sealed class LivingLines
    {
        private const double RebuildYears = 10;
        private static readonly ConditionalWeakTable<SimWorld, LivingLines> Kept = new ConditionalWeakTable<SimWorld, LivingLines>();

        private readonly Dictionary<string, Person> _ids = new Dictionary<string, Person>(StringComparer.Ordinal);
        private readonly Dictionary<string, (int Count, List<Person> Kids)> _kids = new Dictionary<string, (int, List<Person>)>(StringComparer.Ordinal);
        private readonly Dictionary<string, Person> _through = new Dictionary<string, Person>(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _quiet = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly double _built;
        private long _counter;

        private LivingLines(double now)
        {
            _built = now;
        }

        /// <summary>The world's set with everyone now alive in it.</summary>
        public static LivingLines For(SimWorld w, double now)
        {
            if (!Kept.TryGetValue(w, out var lines) || Math.Abs(now - lines._built) >= RebuildYears)
            {
                Kept.Remove(w);
                lines = new LivingLines(now);
                Kept.Add(w, lines);
            }

            var added = false;
            foreach (var p in w.Living.Values)
            {
                added |= lines.Mark(w, p);
            }

            // Someone alive was not in yet (made or brought back between steps): an old person may have a new child in the set.
            if (added)
            {
                lines._kids.Clear();
            }

            lines._quiet.Clear();
            lines._through.Clear();
            lines._counter = w.PersonCounter;
            return lines;
        }

        /// <summary>Adds the people made since the last call (new ids follow <see cref="SimWorld.PersonCounter"/>).</summary>
        /// <summary>
        /// True if the person is dead, exactly one of their children is in the set, and the same holds for all their ancestors.
        /// Remembered until the next <see cref="For"/>: within a year people only die (a remembered false stays safe) and new children have living parents.
        /// </summary>
        public bool Quiet(SimWorld w, Person p)
        {
            if (_quiet.TryGetValue(p.Id, out var quiet))
            {
                return quiet;
            }

            var kids = 0;
            foreach (var id in p.ChildIds)
            {
                if (_ids.ContainsKey(id))
                {
                    kids++;
                }
            }

            quiet = p.DeathYear != null && kids == 1 && QuietParent(w, p.FatherId) && QuietParent(w, p.MotherId);
            _quiet[p.Id] = quiet;
            return quiet;
        }

        private bool QuietParent(SimWorld w, string? id)
        {
            return id == null || !(_ids.TryGetValue(id, out var parent) || w.People.TryGetValue(id, out parent)) || Quiet(w, parent);
        }

        /// <summary>
        /// The person's children in the set, in the order <paramref name="order"/> gives, remembered while the person has no new child
        /// (people join the set only as newborns of living parents, except between steps, which <see cref="For"/> handles). Do not change the list.
        /// </summary>
        public List<Person> Kids(Person p, Comparison<Person> order)
        {
            if (_kids.TryGetValue(p.Id, out var known) && known.Count == p.ChildIds.Count)
            {
                return known.Kids;
            }

            var kids = new List<Person>(p.ChildIds.Count);
            foreach (var id in p.ChildIds)
            {
                if (_ids.TryGetValue(id, out var c))
                {
                    kids.Add(c);
                }
            }

            if (kids.Count > 1)
            {
                kids.Sort(order);
            }

            _kids[p.Id] = (p.ChildIds.Count, kids);
            return kids;
        }

        /// <summary>
        /// Goes down from the person while they are dead with exactly one child in the set, and returns where that stops (the person if it does not start).
        /// A walk that passes such people finds nobody in them and nothing beside their one child, so it may jump to the end.
        /// Remembered until the next <see cref="For"/> (within a year a remembered end can only become such a person too, which is still safe).
        /// </summary>
        public Person Through(Person p, Comparison<Person> order)
        {
            if (_through.TryGetValue(p.Id, out var known))
            {
                return known;
            }

            var passed = new List<Person>();
            var end = p;
            while (end.DeathYear != null)
            {
                if (_through.TryGetValue(end.Id, out known))
                {
                    end = known;
                    break;
                }

                var kids = Kids(end, order);
                if (kids.Count != 1)
                {
                    break;
                }

                passed.Add(end);
                end = kids[0];
            }

            foreach (var q in passed)
            {
                _through[q.Id] = end;
            }

            return end;
        }

        public LivingLines Refresh(SimWorld w)
        {
            while (_counter < w.PersonCounter)
            {
                if (w.People.TryGetValue("person#" + (++_counter).ToString("D6"), out var p))
                {
                    Mark(w, p);
                }
            }

            return this;
        }

        /// <summary>The person of that id if they are in the set (a faster lookup than the world's sorted map).</summary>
        public bool TryGet(string id, out Person p) => _ids.TryGetValue(id, out p);

        /// <summary>The person and every ancestor not yet in.</summary>
        private bool Mark(SimWorld w, Person p)
        {
            if (!_ids.TryAdd(p.Id, p))
            {
                return false;
            }

            MarkParent(w, p.FatherId);
            MarkParent(w, p.MotherId);
            return true;
        }

        private void MarkParent(SimWorld w, string? id)
        {
            if (id != null && w.People.TryGetValue(id, out var parent))
            {
                Mark(w, parent);
            }
        }
    }
}
