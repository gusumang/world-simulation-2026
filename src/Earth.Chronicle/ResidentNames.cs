using System;
using System.Collections.Generic;
using System.Globalization;

namespace Earth.Chronicle
{
    /// <summary>Resident names by culture area, era bucket and gender. Rows: cultureId,fromYear,toYear,gender,names(';'-separated).</summary>
    public sealed class ResidentNames
    {
        private readonly Dictionary<string, List<Bucket>> _byCulture = new Dictionary<string, List<Bucket>>();

        private sealed class Bucket
        {
            public double From, To;
            public bool Female;
            public string[] Names = Array.Empty<string>();
        }

        public static ResidentNames Parse(string csv)
        {
            var r = new ResidentNames();
            var lines = csv.Split('\n');
            for (var i = 1; i < lines.Length; i++)
            {
                var line = lines[i].TrimEnd('\r');
                if (line.Length == 0) continue;
                var f = line.Split(',');
                if (f.Length < 5) continue;
                if (!r._byCulture.TryGetValue(f[0], out var list)) r._byCulture[f[0]] = list = new List<Bucket>();
                list.Add(new Bucket
                {
                    From = double.Parse(f[1], CultureInfo.InvariantCulture),
                    To = double.Parse(f[2], CultureInfo.InvariantCulture),
                    Female = f[3] == "f",
                    Names = f[4].Split(';'),
                });
            }

            return r;
        }

        public string? Pick(string? cultureId, double year, bool female, ulong hash)
        {
            if (cultureId == null || !_byCulture.TryGetValue(cultureId, out var list)) return null;
            foreach (var b in list)
            {
                if (b.Female == female && b.From <= year && year <= b.To) return b.Names[(int)(hash % (ulong)b.Names.Length)];
            }

            return null;
        }
    }
}
