using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.People;
using Earth.Contracts.World;
using Earth.Core.Civilization;
using Earth.Core.Dynasties;
using Earth.Core.Ideology;
using Earth.Core.Policies;
using Earth.Core.Sim;
using Earth.Core.Wars;
using Earth.Core.World;

namespace Earth.Core.Factions
{
    /// <summary>Factions of key people, the support people give them, press freedom and faction crime (plan 4e-3a). Runs in yearly steps.</summary>
    public static partial class FactionEngine
    {
        private const double Epsilon = 1e-9;

        private static readonly double[] Neutral = Enumerable.Repeat(0.5, IdeologyAxes.Names.Length).ToArray();

        /// <summary>Factions work only with traits, dynasties (key people) and ideology (their leanings).</summary>
        public static bool On(SimOptions o) => o.Factions && o.Traits && o.Dynasties && o.Ideology;

        public static void Tick(SimWorld w, SimOptions o, double years)
        {
            if (!On(o))
            {
                return;
            }

            w.Factions.Clock += years;
            while (w.Factions.Clock >= 1 - Epsilon)
            {
                w.Factions.Clock -= 1;
                Year(w, o);
            }
        }

        private static void Year(SimWorld w, SimOptions o)
        {
            var owners = new OwnerIndex(w);
            var voters = new VoterCache(w, o);
            foreach (var id in w.Factions.Civs.Keys.ToList())
            {
                if (!w.Civs.TryGetValue(id, out var gone) || !TraitEngine.Has(gone) || owners.RegionsOf(id).Count == 0)
                {
                    w.Factions.Civs.Remove(id);
                }
            }

            foreach (var civ in w.Civs.Values)
            {
                var own = owners.RegionsOf(civ.Id);
                if (!TraitEngine.Has(civ) || own.Count == 0)
                {
                    continue;
                }

                var cf = Group(w, o, civ, voters.Of(civ));
                if (cf != null)
                {
                    ComputeSupport(w, o.FactionRules, civ, own, cf, SharpnessOf(o, civ));
                    UpdateThreat(w, o.FactionRules, cf);
                }

                DriftPress(o.FactionRules, civ);
                if (cf != null)
                {
                    Crimes(w, o, civ, own, cf);
                }
            }

            Follow(w, o.FactionRules);
            if (Diffusion.DiffusionEngine.On(o))
            {
                Diffusion.DiffusionEngine.Year(w, o, owners);
            }
        }

        /// <summary>How sharply people back the factions; literate civs judge more sharply when diffusion is on.</summary>
        public static double SharpnessOf(SimOptions o, CivState civ)
        {
            return o.FactionRules.Sharpness * (Diffusion.DiffusionEngine.On(o) ? 1 + o.DiffusionRules.LiteracySharpness * civ.Society.Literacy : 1);
        }

        public static CivFactions? Of(SimWorld w, string civId)
        {
            return w.Factions.Civs.TryGetValue(civId, out var cf) ? cf : null;
        }

        public static Faction? FactionOf(CivFactions cf, string? personId)
        {
            return personId == null ? null : cf.List.FirstOrDefault(f => f.Members.Contains(personId));
        }

        /// <summary>The faction of the leader at the last grouping.</summary>
        public static Faction? Ruling(CivFactions cf) => FactionOf(cf, cf.LeaderId);

        /// <summary>Mean absolute difference over the six leaning axes.</summary>
        public static double Distance(double[] a, double[] b)
        {
            double sum = 0;
            for (var i = 0; i < Neutral.Length; i++)
            {
                sum += Math.Abs(a[i] - b[i]);
            }

            return sum / Neutral.Length;
        }

        internal static double[] Lean(Person p) => IdeologyEngine.LeaningsOf(p) ?? Neutral;

        /// <summary>Groups the civ's key people again now (after a coup, or when the yearly step says so).</summary>
        public static void Regroup(SimWorld w, SimOptions o, CivState civ)
        {
            FormOrClear(w, o, civ, People(w, o, PolicyEngine.Voters(w, o, civ)));
        }

        /// <summary>Forms the civ's factions from the people, or drops its faction state when there is nobody (no leader).</summary>
        private static CivFactions? FormOrClear(SimWorld w, SimOptions o, CivState civ, List<Person> people)
        {
            if (people.Count == 0)
            {
                w.Factions.Civs.Remove(civ.Id);
                return null;
            }

            return Form(w, o, civ, people);
        }

        /// <summary>The leader first, then the other adult key people of the civ.</summary>
        private static List<Person> People(SimWorld w, SimOptions o, IReadOnlyList<Person> voters)
        {
            var people = new List<Person>();
            for (var i = 0; i < voters.Count; i++)
            {
                if (i == 0 || PersonFactory.Age(voters[i], w.Year) >= o.DynastyRules.MinorAge)
                {
                    people.Add(voters[i]);
                }
            }

            return people;
        }

        private static bool HiddenIn(SimOptions o, CivState civ) => civ.PoliticalSystem.Participation < o.PolicyRules.ParticipationLow;

        /// <summary>The yearly grouping: forms factions anew when due, otherwise drops people who left. Returns the civ's factions, null when it has none.</summary>
        private static CivFactions? Group(SimWorld w, SimOptions o, CivState civ, IReadOnlyList<Person> voters)
        {
            var people = People(w, o, voters);
            var cf = Of(w, civ.Id);
            if (people.Count == 0 || cf == null || cf.RegroupClock >= o.FactionRules.RegroupYears - Epsilon || cf.LeaderId != people[0].Id || cf.Hidden != HiddenIn(o, civ))
            {
                return FormOrClear(w, o, civ, people);
            }

            cf.RegroupClock += 1;
            var here = new HashSet<string>(people.Select(p => p.Id), StringComparer.Ordinal);
            foreach (var f in cf.List)
            {
                f.Members.RemoveAll(id => !here.Contains(id));
                if (f.Members.Count > 0)
                {
                    f.Leanings = Mean(f.Members.Select(id => Lean(w.People[id])));
                }
            }

            cf.List.RemoveAll(f => f.Members.Count == 0);
            return cf;
        }

        /// <summary>Picks anchors (leader, inspired people, then the farthest people) and puts everyone with the closest anchor; ids pass on by overlap.</summary>
        private static CivFactions Form(SimWorld w, SimOptions o, CivState civ, List<Person> people)
        {
            var cfg = o.FactionRules;
            var hidden = HiddenIn(o, civ);
            var anchors = new List<Person> { people[0] };
            if (!hidden)
            {
                double Nearest(Person p) => anchors.Min(a => Distance(Lean(a), Lean(p)));
                var seeded = new HashSet<string>(w.IdeaSeeds.Where(s => s.UntilYear > w.Year).Select(s => s.PersonId), StringComparer.Ordinal);
                foreach (var p in people.Where(p => seeded.Contains(p.Id)).OrderBy(p => p.Id, StringComparer.Ordinal))
                {
                    if (anchors.Count < cfg.MaxFactions && !anchors.Contains(p) && Nearest(p) >= cfg.SplitDistance)
                    {
                        anchors.Add(p);
                    }
                }

                while (anchors.Count < cfg.MaxFactions)
                {
                    var far = people.Where(p => !anchors.Contains(p)).OrderByDescending(Nearest).ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();
                    if (far == null || Nearest(far) < cfg.SplitDistance)
                    {
                        break;
                    }

                    anchors.Add(far);
                }
            }

            var groups = anchors.Select(_ => new List<Person>()).ToList();
            foreach (var p in people)
            {
                var best = 0;
                for (var i = 1; i < anchors.Count; i++)
                {
                    if (Distance(Lean(anchors[i]), Lean(p)) < Distance(Lean(anchors[best]), Lean(p)))
                    {
                        best = i;
                    }
                }

                groups[best].Add(p);
            }

            var old = Of(w, civ.Id);
            var cf = new CivFactions
            {
                Hidden = hidden, LeaderId = people[0].Id, NextNumber = old?.NextNumber ?? 0,
                MarkYear = old?.MarkYear, MarkSupport = old?.MarkSupport ?? 0, Threat = old?.Threat ?? 0,
            };
            var unused = old?.List.ToList() ?? new List<Faction>();
            var oldRuling = old == null ? null : Ruling(old);
            for (var i = 0; i < anchors.Count; i++)
            {
                var members = groups[i].Select(p => p.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();

                // The leader's faction keeps the ruling id when the leader stays in it; the others pass on by overlap.
                var heir = i == 0 && oldRuling != null && oldRuling.Members.Contains(people[0].Id) ? oldRuling
                    : unused.Select(f => (f, n: f.Members.Count(members.Contains))).Where(x => x.n > 0)
                        .OrderByDescending(x => x.n).ThenBy(x => x.f.Id, StringComparer.Ordinal).Select(x => x.f).FirstOrDefault();
                unused.Remove(heir!);
                cf.List.Add(new Faction
                {
                    Id = heir?.Id ?? "faction:" + civ.Id + ":" + cf.NextNumber++, AnchorId = anchors[i].Id, Members = members,
                    Leanings = Mean(groups[i].Select(Lean)), Support = 1.0 / anchors.Count,
                    ScandalUntil = heir?.ScandalUntil ?? double.MinValue, ExposedYear = heir?.ExposedYear,
                });
            }

            cf.List.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            // A falling support is measured for one ruling faction in one regime: start over when either changed.
            if (old == null || old.Hidden != hidden || Ruling(cf)?.Id != oldRuling?.Id)
            {
                cf.MarkYear = null;
                cf.MarkSupport = 0;
                cf.Threat = 0;
            }

            w.Factions.Civs[civ.Id] = cf;
            return cf;
        }

        private static double[] Mean(IEnumerable<double[]> leanings)
        {
            var sum = new double[Neutral.Length];
            var n = 0;
            foreach (var l in leanings)
            {
                for (var i = 0; i < sum.Length; i++)
                {
                    sum[i] += l[i];
                }

                n++;
            }

            return sum.Select(s => s / n).ToArray();
        }

        /// <summary>Inspiration gathers a following: members of the inspired person's faction move towards them on the seeded axis.</summary>
        private static void Follow(SimWorld w, FactionConfig cfg)
        {
            foreach (var seed in w.IdeaSeeds)
            {
                var axis = Array.IndexOf(IdeologyAxes.Names, seed.Axis);
                if (seed.UntilYear <= w.Year || axis < 0 || !w.Living.TryGetValue(seed.PersonId, out var p) || p.Leanings.Length == 0 || p.CivId == null)
                {
                    continue;
                }

                var cf = Of(w, p.CivId);
                var faction = cf == null ? null : FactionOf(cf, p.Id);
                if (faction == null)
                {
                    continue;
                }

                foreach (var id in faction.Members)
                {
                    if (id != p.Id && w.Living.TryGetValue(id, out var m) && m.Leanings.Length > 0)
                    {
                        m.Leanings[axis] += cfg.FollowRate * (p.Leanings[axis] - m.Leanings[axis]);
                    }
                }
            }
        }
    }
}
