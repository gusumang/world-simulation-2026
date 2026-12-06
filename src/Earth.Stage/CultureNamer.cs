using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Earth.Chronicle;
using Earth.Core.Dynasties;

namespace Earth.Stage
{
    /// <summary>
    /// Names that fit a culture and an era: the resident table, else the prehistoric nickname table, else its common row (cultureId "*").
    /// Surnames come from the family table (cultureId,fromYear,toYear,order,names).
    /// </summary>
    public sealed class CultureNamer : IPersonNamer
    {
        /// <summary>Cultures that write surname and given name together with no space (Japanese and the rest use a space).</summary>
        private static readonly HashSet<string> SurnameFirstNoSpace = new HashSet<string> { "korea", "china" };

        /// <summary>Wives keep the surname they were born with.</summary>
        private static readonly HashSet<string> WifeKeepsBirthSurname = new HashSet<string> { "korea", "china", "iberia", "latin_america", "rome_italy" };

        private const int AvoidTries = 64;

        private readonly ResidentNames _residents;
        private readonly ResidentNames _prehistoric;
        private readonly Dictionary<string, List<FamilyRow>> _families;
        private readonly HashSet<string> _avoid;

        private sealed class FamilyRow
        {
            public double From, To;
            public bool SurnameFirst;
            public string[] Names = Array.Empty<string>();
        }

        private CultureNamer(ResidentNames residents, ResidentNames prehistoric, Dictionary<string, List<FamilyRow>> families, HashSet<string> avoid)
        {
            _residents = residents;
            _prehistoric = prehistoric;
            _families = families;
            _avoid = avoid;
        }

        public static CultureNamer Load(string residentCsv, string prehistoricCsv, string familyCsv, IEnumerable<string> avoidNames)
        {
            var families = new Dictionary<string, List<FamilyRow>>();
            foreach (var line in familyCsv.TrimStart('\uFEFF').Split('\n').Skip(1).Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0))
            {
                var f = line.Split(',');
                if (!families.TryGetValue(f[0], out var list))
                {
                    families[f[0]] = list = new List<FamilyRow>();
                }

                list.Add(new FamilyRow
                {
                    From = double.Parse(f[1], CultureInfo.InvariantCulture),
                    To = double.Parse(f[2], CultureInfo.InvariantCulture),
                    SurnameFirst = f[3] == "first",
                    Names = f[4].Split(';'),
                });
            }

            return new CultureNamer(ResidentNames.Parse(residentCsv), ResidentNames.Parse(prehistoricCsv), families, new HashSet<string>(avoidNames));
        }

        public string? Surname(string? cultureId, double year, ulong hash)
        {
            var row = RowOf(cultureId, year);
            return row == null ? null : row.Names[(int)(hash % (ulong)row.Names.Length)];
        }

        public bool WifeKeepsOwnSurname(string? cultureId, double year) => cultureId != null && WifeKeepsBirthSurname.Contains(cultureId);

        public string Name(string? cultureId, double year, bool female, string? surname, ulong hash)
        {
            var row = RowOf(cultureId, year) ?? (cultureId != null && _families.TryGetValue(cultureId, out var any) ? any[0] : null);
            var surnameFirst = row?.SurnameFirst ?? false;

            // A Roman woman bore only her own family's feminine nomen, which her given name already is.
            if (female && cultureId == "rome_italy" && year <= 300)
            {
                surname = null;
            }

            var separator = cultureId != null && SurnameFirstNoSpace.Contains(cultureId) ? "" : " ";
            var full = "";
            for (var i = 0; i < AvoidTries; i++)
            {
                var given = Given(cultureId, year, female, unchecked(hash + (ulong)i));
                if (surname != null && !AlreadySurnamed(cultureId, year, given))
                {
                    full = surnameFirst ? surname + separator + given : given + separator + surname;
                }
                else
                {
                    full = given;
                }

                if (!_avoid.Contains(full))
                {
                    break;
                }
            }

            return full;
        }

        private string Given(string? cultureId, double year, bool female, ulong hash) =>
            _residents.Pick(cultureId, year, female, hash) ?? _prehistoric.Pick(cultureId, year, female, hash) ?? _prehistoric.Pick("*", year, female, hash) ?? "무명";

        private FamilyRow? RowOf(string? cultureId, double year) =>
            cultureId != null && _families.TryGetValue(cultureId, out var list) ? list.FirstOrDefault(r => r.From <= year && year <= r.To) : null;

        /// <summary>
        /// Some older resident names of Korean and Chinese cultures are full names of real people (유방, 윤지당): they keep their own
        /// surname and take no house surname. Names are never cut.
        /// </summary>
        private bool AlreadySurnamed(string? cultureId, double year, string given)
        {
            if (cultureId == null || !SurnameFirstNoSpace.Contains(cultureId) || !_families.TryGetValue(cultureId, out var rows))
            {
                return false;
            }

            var minLength = cultureId == "china" ? (year < 1912 ? 2 : int.MaxValue) : 3;
            if (given.Length < minLength)
            {
                return false;
            }

            for (var len = 1; len <= 3 && len < given.Length; len++)
            {
                var head = given.Substring(0, len);
                if (rows.Any(r => Array.IndexOf(r.Names, head) >= 0))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
