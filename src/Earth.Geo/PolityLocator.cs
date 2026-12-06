using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Earth.Geo
{
    /// <summary>Turns the polity start locations (name,lat,lon,locationNote,status) into cell ids (name,lat,lon,cellId).</summary>
    public static class PolityLocator
    {
        public static string ToCellCsv(string politiesCsv, CellMap map, double maxSnapKm = 300)
        {
            var output = new StringBuilder("name,lat,lon,cellId\n");
            var lines = politiesCsv.Split('\n');
            for (var i = 1; i < lines.Length; i++)
            {
                var line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }

                var fields = Split(line);
                var cell = "";
                if (fields[1].Length > 0 && fields[2].Length > 0)
                {
                    var lat = double.Parse(fields[1], CultureInfo.InvariantCulture);
                    var lon = double.Parse(fields[2], CultureInfo.InvariantCulture);
                    cell = map.Locate(lat, lon, maxSnapKm) ?? "";
                }

                var name = fields[0].IndexOfAny(new[] { ',', '"' }) >= 0 ? "\"" + fields[0].Replace("\"", "\"\"") + "\"" : fields[0];
                output.Append(name).Append(',').Append(fields[1]).Append(',').Append(fields[2]).Append(',').Append(cell).Append('\n');
            }

            return output.ToString();
        }

        /// <summary>One CSV line into fields; double-quoted fields may hold commas and doubled quotes.</summary>
        private static List<string> Split(string line)
        {
            var fields = new List<string>();
            var field = new StringBuilder();
            var quoted = false;
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else if (c == '"')
                    {
                        quoted = false;
                    }
                    else
                    {
                        field.Append(c);
                    }
                }
                else if (c == '"')
                {
                    quoted = true;
                }
                else if (c == ',')
                {
                    fields.Add(field.ToString());
                    field.Clear();
                }
                else
                {
                    field.Append(c);
                }
            }

            fields.Add(field.ToString());
            return fields;
        }
    }
}
