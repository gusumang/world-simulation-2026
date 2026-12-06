using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Earth.Contracts.People
{
    /// <summary>Reads real people from the CSV data/history/people-draft.csv. Columns are found by header name; rows whose id starts with "fict_" are skipped.</summary>
    public static class HistoricalFigureLoader
    {
        public static readonly string[] Offices = { "ruler", "general", "chancellor", "treasurer", "scholar", "priest", "notable" };

        private static readonly string[] TraitColumns = { "courage", "greed", "faith", "curiosity", "sociability", "diligence", "impulse", "fairness" };

        private static readonly string[] RequiredColumns = { "id", "nameKo", "birth", "civ", "region", "office", "officeFrom", "officeTo" };

        public static IReadOnlyList<HistoricalFigure> Load(string csv, string fileName)
        {
            var rows = ParseCsv(csv);
            var result = new List<HistoricalFigure>();
            if (rows.Count == 0)
            {
                throw new ContractException(fileName, "empty file");
            }

            var col = new Dictionary<string, int>();
            for (int i = 0; i < rows[0].Count; i++)
            {
                col[rows[0][i].Trim()] = i;
            }

            foreach (var name in RequiredColumns)
            {
                if (!col.ContainsKey(name))
                {
                    throw new ContractException(fileName, "missing column '" + name + "'");
                }
            }

            for (int r = 1; r < rows.Count; r++)
            {
                var row = rows[r];
                string Cell(string name) => col.TryGetValue(name, out var i) && i < row.Count ? row[i].Trim() : "";
                var id = Cell("id");
                if (id.Length == 0 || id.StartsWith("fict_", System.StringComparison.Ordinal))
                {
                    continue;
                }

                string Need(string name)
                {
                    var v = Cell(name);
                    if (v.Length == 0)
                    {
                        throw new ContractException(fileName, "row '" + id + "': '" + name + "' is empty");
                    }

                    return v;
                }

                double Num(string name, string text)
                {
                    if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                    {
                        throw new ContractException(fileName, "row '" + id + "': '" + name + "' is not a number: " + text);
                    }

                    return d;
                }

                double Score(string name)
                {
                    var v = Cell(name);
                    return v.Length == 0 ? 0.5 : Num(name, v);
                }

                var office = Need("office");
                if (System.Array.IndexOf(Offices, office) < 0)
                {
                    throw new ContractException(fileName, "row '" + id + "': unknown office '" + office + "'");
                }

                var from = Num("officeFrom", Need("officeFrom"));
                var to = Num("officeTo", Need("officeTo"));
                if (from > to)
                {
                    throw new ContractException(fileName, "row '" + id + "': officeFrom " + from.ToString(CultureInfo.InvariantCulture) + " is after officeTo " + to.ToString(CultureInfo.InvariantCulture));
                }

                var death = Cell("death");
                var estimated = Cell("birthEstimated");
                var figure = new HistoricalFigure
                {
                    Id = id,
                    NameKo = Need("nameKo"),
                    IsFemale = Cell("gender") == "F",
                    BirthYear = Num("birth", Need("birth")),
                    BirthEstimated = estimated == "1" || estimated.ToLowerInvariant() == "true",
                    DeathYear = death.Length == 0 ? (double?)null : Num("death", death),
                    CivId = Need("civ"),
                    RegionId = Need("region"),
                    FatherId = Cell("father_id").Length == 0 ? null : Cell("father_id"),
                    MotherId = Cell("mother_id").Length == 0 ? null : Cell("mother_id"),
                    Abilities = new PersonAbilities
                    {
                        Administration = Score("administration"),
                        Military = Score("military"),
                        Diplomacy = Score("diplomacy"),
                        Learning = Score("learning"),
                    },
                    Office = office,
                    OfficeFrom = from,
                    OfficeTo = to,
                };
                var traits = new double[TraitColumns.Length];
                for (int t = 0; t < traits.Length; t++)
                {
                    traits[t] = Score(TraitColumns[t]);
                }

                figure.Traits = traits;
                result.Add(figure);
            }

            return result;
        }

        // RFC 4180 style: quoted cells may hold commas, line breaks and doubled quotes.
        private static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;
            bool any = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            cell.Append('"');
                            i++;
                        }
                        else
                        {
                            quoted = false;
                        }
                    }
                    else
                    {
                        cell.Append(c);
                    }
                }
                else if (c == '"')
                {
                    quoted = true;
                    any = true;
                }
                else if (c == ',')
                {
                    row.Add(cell.ToString());
                    cell.Clear();
                    any = true;
                }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    if (any || cell.Length > 0)
                    {
                        row.Add(cell.ToString());
                        rows.Add(row);
                    }

                    row = new List<string>();
                    cell.Clear();
                    any = false;
                }
                else
                {
                    cell.Append(c);
                    any = true;
                }
            }

            if (any || cell.Length > 0)
            {
                row.Add(cell.ToString());
                rows.Add(row);
            }

            return rows;
        }
    }
}
