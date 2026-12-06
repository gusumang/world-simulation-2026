using System.Collections.Generic;

namespace Earth.Contracts.People
{
    /// <summary>
    /// Enforces genealogy continuity: only founders may be rootless, parents must exist and be
    /// plausibly aged, and parent/child links agree in both directions.
    /// </summary>
    public static class FamilyTreeValidator
    {
        public const double MinParentAge = 12;
        public const double MaxParentAge = 70;

        private const string Path = "FamilyTree";

        public static void Validate(IReadOnlyCollection<Person> people)
        {
            Validate(people, double.PositiveInfinity);
        }

        /// <summary>
        /// Same as Validate(people), and founders must also be born no later than founderLatestBirthYear
        /// (the simulation start plus one generation), so IsFounder cannot be abused for later people.
        /// </summary>
        public static void Validate(IReadOnlyCollection<Person> people, double founderLatestBirthYear)
        {
            var byId = new Dictionary<string, Person>();
            foreach (var p in people)
            {
                if (byId.ContainsKey(p.Id))
                {
                    throw Fail(p, "duplicate person id");
                }

                byId[p.Id] = p;
            }

            // Parent problems are reported before child-list mismatches: a missing parent is the root
            // cause of the mismatch that would otherwise be reported first.
            foreach (var p in people)
            {
                ValidateParents(p, byId, founderLatestBirthYear);
            }

            foreach (var p in people)
            {
                ValidateChildren(p, byId);
            }
        }

        private static void ValidateParents(Person p, Dictionary<string, Person> byId, double founderLatestBirthYear)
        {
            if (p.FatherId == p.Id || p.MotherId == p.Id)
            {
                throw Fail(p, "cannot be its own parent");
            }

            if (p.IsFounder && p.RootedInLineage)
            {
                throw Fail(p, "cannot be both a founder and rooted in a lineage");
            }

            if (p.IsFounder)
            {
                if (p.FatherId != null || p.MotherId != null)
                {
                    throw Fail(p, "a founder must not have parents");
                }

                if (p.BirthYear > founderLatestBirthYear)
                {
                    throw Fail(p, "a founder born in " + p.BirthYear + " is after the founder cutoff " + founderLatestBirthYear + "; only the first generation of the simulation may be founders");
                }

                return;
            }

            if (p.RootedInLineage)
            {
                if (p.FatherId != null || p.MotherId != null)
                {
                    throw Fail(p, "a person rooted in a lineage must not have parents");
                }

                p.Lineage.Validate(Path + " person '" + p.Id + "'");
                return;
            }

            if (p.FatherId == null || p.MotherId == null)
            {
                throw Fail(p, "a non-founder must have both a father and a mother (lineage must be continuous)");
            }

            var father = Lookup(p, p.FatherId, "father", byId);
            var mother = Lookup(p, p.MotherId, "mother", byId);

            CheckAge(p, father, "father");
            CheckAge(p, mother, "mother");

            if (mother.DeathYear.HasValue && p.BirthYear > mother.DeathYear.Value)
            {
                throw Fail(p, "born after the mother '" + mother.Id + "' died");
            }

            if (father.DeathYear.HasValue && p.BirthYear > father.DeathYear.Value + 1)
            {
                throw Fail(p, "born more than a year after the father '" + father.Id + "' died");
            }

            if (!father.ChildIds.Contains(p.Id))
            {
                throw Fail(p, "father '" + father.Id + "' does not list this person in ChildIds");
            }

            if (!mother.ChildIds.Contains(p.Id))
            {
                throw Fail(p, "mother '" + mother.Id + "' does not list this person in ChildIds");
            }
        }

        private static void ValidateChildren(Person p, Dictionary<string, Person> byId)
        {
            foreach (var childId in p.ChildIds)
            {
                if (!byId.TryGetValue(childId, out var child))
                {
                    throw Fail(p, "lists unknown child '" + childId + "'");
                }

                if (child.FatherId != p.Id && child.MotherId != p.Id)
                {
                    throw Fail(p, "lists '" + childId + "' as a child, but that person's parents are not this person");
                }
            }
        }

        private static Person Lookup(Person child, string parentId, string role, Dictionary<string, Person> byId)
        {
            if (!byId.TryGetValue(parentId, out var parent))
            {
                throw Fail(child, role + " '" + parentId + "' does not exist");
            }

            return parent;
        }

        private static void CheckAge(Person child, Person parent, string role)
        {
            var age = child.BirthYear - parent.BirthYear;
            if (age < MinParentAge || age > MaxParentAge)
            {
                throw Fail(child, role + " '" + parent.Id + "' was " + age + " at the birth (allowed " + MinParentAge + " to " + MaxParentAge + ")");
            }
        }

        private static ContractException Fail(Person p, string message)
        {
            return new ContractException(Path, "person '" + p.Id + "': " + message);
        }
    }
}
