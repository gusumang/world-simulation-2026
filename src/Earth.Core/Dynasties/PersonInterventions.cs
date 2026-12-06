using System;
using System.Linq;
using Earth.Contracts;
using Earth.Contracts.Causality;
using Earth.Contracts.Interventions;
using Earth.Contracts.People;
using Earth.Core.Civilization;
using Earth.Core.Decisions;
using Earth.Core.Sim;
using Earth.Core.World;

namespace Earth.Core.Dynasties
{
    /// <summary>The three person interventions that have an effect: death/revival/birth, illness, and setting a stat.</summary>
    public static class PersonInterventions
    {
        private const string Path = "PersonInterventions";

        public static bool Handles(string defId)
        {
            return defId == "person_birth_death" || defId == "illness_injury" || defId == "ability_grant_removal" || Bonds.BondInterventions.Handles(defId) || Ideology.IdeologyInterventions.Handles(defId);
        }

        /// <summary>Throws <see cref="ContractException"/> for a bad request before anything has been changed.</summary>
        public static void Validate(SimWorld w, SimOptions o, Intervention i, string defId)
        {
            if (Bonds.BondInterventions.Handles(defId))
            {
                Bonds.BondInterventions.Validate(w, o, i, defId);
                return;
            }

            if (Ideology.IdeologyInterventions.Handles(defId))
            {
                Ideology.IdeologyInterventions.Validate(w, o, i, defId);
                return;
            }

            var p = Target(w, i);
            var cfg = o.DynastyRules;
            switch (defId)
            {
                case "person_birth_death":
                    if (i.ExtraTargetIds.Count > 0)
                    {
                        Couple(w, cfg, p, i);
                    }
                    else if (p.DeathYear != null && w.Year - p.DeathYear.Value > cfg.ReviveYears)
                    {
                        throw new ContractException(Path, "'" + p.Id + "' died more than " + cfg.ReviveYears + " years ago and cannot be brought back");
                    }

                    break;
                case "illness_injury":
                    if (p.DeathYear != null)
                    {
                        throw new ContractException(Path, "'" + p.Id + "' is dead");
                    }

                    break;
                default:
                    StatSetter(i);
                    break;
            }
        }

        public static void Apply(SimWorld w, SimOptions o, Intervention i, string defId, string causeId)
        {
            if (Bonds.BondInterventions.Handles(defId))
            {
                Bonds.BondInterventions.Apply(w, o, i, defId, causeId);
                return;
            }

            if (Ideology.IdeologyInterventions.Handles(defId))
            {
                Ideology.IdeologyInterventions.Apply(w, o, i, defId, causeId);
                return;
            }

            var p = Target(w, i);
            var cfg = o.DynastyRules;
            var now = w.Year;
            switch (defId)
            {
                case "person_birth_death":
                    if (i.ExtraTargetIds.Count > 0)
                    {
                        var (mother, father) = Couple(w, cfg, p, i);
                        Born(w, cfg, mother, father, now, causeId);
                    }
                    else if (p.DeathYear == null)
                    {
                        Slay(w, o, p, now, causeId);
                    }
                    else
                    {
                        Revive(w, p, now, causeId);
                    }

                    break;
                case "illness_injury":
                    p.Health = Math.Max(0, p.Health - cfg.IllnessDamage * i.Strength);
                    if (p.Health <= 0)
                    {
                        Slay(w, o, p, now, causeId);
                    }

                    break;
                default:
                    StatSetter(i)(p, PersonFactory.Clamp01(i.Strength));
                    break;
            }
        }

        private static Person Target(SimWorld w, Intervention i)
        {
            if (i.TargetId == null || !w.People.TryGetValue(i.TargetId, out var p))
            {
                throw new ContractException(Path, "no person '" + i.TargetId + "'");
            }

            return p;
        }

        /// <summary>The mother and father of a birth wished for: the target and the one extra target must be a living couple able to have a child.</summary>
        private static (Person Mother, Person Father) Couple(SimWorld w, DynastyConfig cfg, Person p, Intervention i)
        {
            if (i.ExtraTargetIds.Count != 1 || !w.People.TryGetValue(i.ExtraTargetIds[0], out var other))
            {
                throw new ContractException(Path, "a birth takes exactly one extra target, the spouse");
            }

            if (!p.SpouseIds.Contains(other.Id) || p.DeathYear != null || other.DeathYear != null || p.IsFemale == other.IsFemale)
            {
                throw new ContractException(Path, "'" + p.Id + "' and '" + other.Id + "' are not a living couple of a man and a woman");
            }

            var mother = p.IsFemale ? p : other;
            var father = p.IsFemale ? other : p;
            var motherAge = w.Year - mother.BirthYear;
            if (motherAge < cfg.WomanAgeMin || motherAge > cfg.WomanAgeMax || w.Year - father.BirthYear > 70)
            {
                throw new ContractException(Path, "'" + mother.Id + "' and '" + father.Id + "' cannot have a child now");
            }

            return (mother, father);
        }

        private static void Born(SimWorld w, DynastyConfig cfg, Person mother, Person father, double now, string causeId)
        {
            var child = PersonFactory.Child(w, cfg, mother, father, now, w.Rng.Get("person-birth:" + mother.Id));
            var ev = new CausalEvent { Kind = "person.born", Time = now, RegionId = child.RegionId, SummaryKey = "person.born" };
            ev.PersonIds.Add(child.Id);
            ev.CauseIds.Add(causeId);
            w.Causality.AppendNew("person", ev);
        }

        /// <summary>Kills the person; if they led their civ, the next leader takes over at once.</summary>
        private static void Slay(SimWorld w, SimOptions o, Person p, double now, string causeId)
        {
            var death = DynastyEngine.Kill(w, p, now, "intervention", new[] { causeId });
            if (p.CivId != null && w.Leaders.TryGetValue(p.CivId, out var rec) && rec.PersonId == p.Id && TraitEngine.Has(w.Civ(p.CivId)))
            {
                Succession.Choose(w, o, w.Civ(p.CivId)!, p, "death", new[] { death.Id }, now);
            }
        }

        /// <summary>Brings back someone who died not long ago. A throne already passed on stays where it is.</summary>
        private static void Revive(SimWorld w, Person p, double now, string causeId)
        {
            p.DeathYear = null;
            p.Health = 1;
            p.Active = true;
            w.Living[p.Id] = p;
            var ev = new CausalEvent { Kind = "person.revived", Time = now, RegionId = p.RegionId, SummaryKey = "person.revived" };
            ev.PersonIds.Add(p.Id);
            ev.CauseIds.Add(causeId);
            w.Causality.AppendNew("person", ev);
        }

        /// <summary>The setter for the stat named by the first extra target: an ability, ambition, fame or one of the eight traits.</summary>
        private static Action<Person, double> StatSetter(Intervention i)
        {
            if (i.ExtraTargetIds.Count == 2 && i.ExtraTargetIds[0] == "special")
            {
                var special = i.ExtraTargetIds[1];
                if (special != Bonds.Specials.None && Array.IndexOf(Bonds.Specials.Ids, special) < 0)
                {
                    throw new ContractException(Path, "unknown special personality '" + special + "'");
                }

                return (p, _) => p.Special = special;
            }

            if (i.ExtraTargetIds.Count != 1)
            {
                throw new ContractException(Path, "ability_grant_removal takes exactly one extra target, the stat name (or 'special' and a personality)");
            }

            var name = i.ExtraTargetIds[0];
            switch (name)
            {
                case "administration": return (p, v) => p.Abilities.Administration = v;
                case "military": return (p, v) => p.Abilities.Military = v;
                case "diplomacy": return (p, v) => p.Abilities.Diplomacy = v;
                case "learning": return (p, v) => p.Abilities.Learning = v;
                case "ambition": return (p, v) => p.Ambition = v;
                case "fame": return (p, v) => p.Fame = v;
            }

            var index = Array.IndexOf(DecisionSpec.TraitNames, name);
            if (index < 0)
            {
                throw new ContractException(Path, "unknown stat '" + name + "'");
            }

            return (p, v) =>
            {
                if (p.Traits.Length < DecisionSpec.TraitCount)
                {
                    p.Traits = Enumerable.Range(0, DecisionSpec.TraitCount).Select(k => k < p.Traits.Length ? p.Traits[k] : 0.5).ToArray();
                }

                p.Traits[index] = v;
            };
        }
    }
}
