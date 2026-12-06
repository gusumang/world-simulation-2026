using System.Collections.Generic;
using Earth.Contracts.People;
using Earth.Core.Dynasties;
using Earth.Core.Rng;
using Earth.Core.World;

namespace Earth.Core.Bonds
{
    /// <summary>
    /// Special personalities (plan 4f-3d). Only key people (Active) get one, decided once when they first become active:
    /// Person.Special is null until then, "none" afterwards if they have none.
    /// </summary>
    public static class Specials
    {
        public const string None = "none";

        public const string Psychopath = "psychopath";
        public const string Paranoid = "paranoid";
        public const string Charismatic = "charismatic";
        public const string Loyal = "loyal";
        public const string Vengeful = "vengeful";

        public static readonly string[] Ids = { Psychopath, Paranoid, Charismatic, Loyal, Vengeful };

        public static bool Is(Person? p, string id) => p != null && p.Special == id;

        /// <summary>
        /// Decides the special personality of a person: a parent's with chance <see cref="BondConfig.SpecialInherit"/>, otherwise by the base chances.
        /// A pure function of the seed, the person's id and the parents' specials (it uses a throwaway random stream, so nothing is saved).
        /// </summary>
        public static string Roll(long seed, BondConfig cfg, Person p, Person? father, Person? mother)
        {
            var rng = RngStream.FromState(RngStream.Mix64(unchecked((ulong)seed) ^ StableHash.Fnv1a64("special:" + p.Id)));
            var inherit = rng.NextDouble();
            var which = rng.NextDouble();
            var chance = rng.NextDouble();

            var passed = new List<string>(2);
            foreach (var parent in new[] { father, mother })
            {
                if (parent?.Special != null && parent.Special != None)
                {
                    passed.Add(parent.Special);
                }
            }

            if (passed.Count > 0 && inherit < cfg.SpecialInherit)
            {
                return passed.Count == 1 || which < 0.5 ? passed[0] : passed[1];
            }

            var chances = new[] { cfg.PsychopathChance, cfg.ParanoidChance, cfg.CharismaticChance, cfg.LoyalChance, cfg.VengefulChance };
            var edge = 0.0;
            for (var i = 0; i < Ids.Length; i++)
            {
                edge += chances[i];
                if (chance < edge)
                {
                    return Ids[i];
                }
            }

            return None;
        }

        /// <summary>Decides the special personality of every living active person who has none decided yet.</summary>
        public static void AssignAll(SimWorld w, BondConfig cfg, IEnumerable<Person> people)
        {
            foreach (var p in people)
            {
                if (!p.Active || !PersonFactory.Alive(p) || p.Special != null)
                {
                    continue;
                }

                w.People.TryGetValue(p.FatherId ?? "", out var father);
                w.People.TryGetValue(p.MotherId ?? "", out var mother);
                p.Special = Roll(w.Seed, cfg, p, father, mother);
            }
        }
    }
}
