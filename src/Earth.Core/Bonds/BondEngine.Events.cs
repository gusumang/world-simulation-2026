using System;
using System.Collections.Generic;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Decisions;
using Earth.Core.Dynasties;
using Earth.Core.Rng;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Bonds
{
    public static partial class BondEngine
    {
        /// <summary>
        /// One year of chance meetings in a civ: active adults now and then meet another active adult of the civ and become friends or quarrel.
        /// People who are not active adults of the civ are ignored.
        /// </summary>
        public static void Meetings(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<Person> people, double now, RngStream rng)
        {
            var cfg = o.BondRules;
            var adults = new List<Person>();
            foreach (var p in people)
            {
                if (p.Active && PersonFactory.Alive(p) && p.CivId == civ.Id && PersonFactory.Age(p, now) >= o.DynastyRules.MinorAge)
                {
                    adults.Add(p);
                }
            }

            if (adults.Count < 2)
            {
                return;
            }

            for (var i = 0; i < adults.Count; i++)
            {
                var a = adults[i];
                var meets = rng.NextDouble();
                var pick = rng.NextDouble();
                var good = rng.NextDouble();
                var size = rng.NextDouble();
                if (meets >= 1 - Math.Exp(-cfg.MeetRatePerYear * (0.5 + DynastyEffects.Trait(a, DynastyEffects.Sociability))))
                {
                    continue;
                }

                var j = Math.Min((int)(pick * (adults.Count - 1)), adults.Count - 2);
                var b = adults[j >= i ? j + 1 : j];
                var kind = good < GoodMeeting(cfg, a, b) ? BondKind.Friendship : BondKind.Quarrel;
                Record(w, a.Id, b.Id, kind, cfg.MeetMagnitudeMin + (cfg.MeetMagnitudeMax - cfg.MeetMagnitudeMin) * size);
            }
        }

        private static double GoodMeeting(BondConfig cfg, Person a, Person b)
        {
            var difference = 0.0;
            for (var i = 0; i < DecisionSpec.TraitCount; i++)
            {
                difference += Math.Abs(DynastyEffects.Trait(a, i) - DynastyEffects.Trait(b, i));
            }

            var similarity = 1 - difference / DecisionSpec.TraitCount;
            var sociable = (DynastyEffects.Trait(a, DynastyEffects.Sociability) + DynastyEffects.Trait(b, DynastyEffects.Sociability)) / 2;
            var chance = cfg.MeetGoodBase + cfg.MeetGoodSimilarity * similarity + cfg.MeetGoodSociability * (sociable - 0.5);
            foreach (var p in new[] { a, b })
            {
                chance += (Specials.Is(p, Specials.Psychopath) ? cfg.PsychopathMeetBonus : 0) + (Specials.Is(p, Specials.Charismatic) ? cfg.CharismaticMeetBonus : 0);
            }

            return PersonFactory.Clamp01(chance);
        }

        /// <summary>The family of someone who was killed blames the killer: every living relative gets a KinKilled record against them.</summary>
        public static void OnKilled(SimWorld w, SimOptions o, Person? killer, Person victim, string causalId)
        {
            if (!o.Bonds || killer == null || !PersonFactory.Alive(killer))
            {
                return;
            }

            var relatives = new SortedSet<string>(StringComparer.Ordinal);
            relatives.UnionWith(victim.SpouseIds);
            relatives.UnionWith(victim.ChildIds);
            foreach (var parentId in new[] { victim.FatherId, victim.MotherId })
            {
                if (parentId == null)
                {
                    continue;
                }

                relatives.Add(parentId);
                if (w.People.TryGetValue(parentId, out var parent))
                {
                    relatives.UnionWith(parent.ChildIds);
                }
            }

            relatives.Remove(victim.Id);
            foreach (var id in relatives)
            {
                if (id != killer.Id && w.People.TryGetValue(id, out var relative) && PersonFactory.Alive(relative))
                {
                    Record(w, killer.Id, id, BondKind.KinKilled, 1, causalId);
                }
            }
        }
    }
}
