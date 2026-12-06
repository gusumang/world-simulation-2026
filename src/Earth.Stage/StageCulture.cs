using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Earth.Contracts.World;
using Earth.Core.Dynasties;
using Earth.Geo;

namespace Earth.Stage
{
    /// <summary>
    /// Which asset group a cell's buildings come from: the civ's culture (civ-colors-culture-draft.csv), else the culture of
    /// the rail region the cell is in that year (region-culture-draft.csv, smallest region first), else common; then the
    /// culture's group (culture-asset-group.csv, a row for the stage beats the row with an empty stage).
    /// </summary>
    public sealed class StageCulture : ICultureMap
    {
        private readonly Dictionary<string, string> _civCulture;
        private readonly Dictionary<string, List<(string Culture, double From, double To)>> _cellCultures;
        private readonly Dictionary<(string Culture, string Stage), string> _groups;
        private readonly SortedDictionary<string, List<string>> _regionCells;

        private StageCulture(Dictionary<string, string> civCulture, Dictionary<string, List<(string, double, double)>> cellCultures,
            Dictionary<(string, string), string> groups, SortedDictionary<string, List<string>> regionCells)
        {
            _regionCells = regionCells;
            _civCulture = civCulture;
            _cellCultures = cellCultures;
            _groups = groups;
        }

        public static StageCulture Load(string civCultureCsv, string regionCultureCsv, string railRegionsCsv, string groupCsv, CellMap cells)
        {
            var civCulture = Rows(civCultureCsv).ToDictionary(f => f[0], f => f[2]);

            // Rows of each cell, the rows of smaller regions first (then region id) so the most specific region wins.
            var regionCells = RailRegions.Cells(railRegionsCsv, cells);
            var cellCultures = new Dictionary<string, List<(string, double, double)>>();
            foreach (var f in Rows(regionCultureCsv)
                         .Where(f => regionCells.ContainsKey(f[0]))
                         .OrderBy(f => regionCells[f[0]].Count).ThenBy(f => f[0], StringComparer.Ordinal))
            {
                var row = (f[2], double.Parse(f[3], CultureInfo.InvariantCulture), double.Parse(f[4], CultureInfo.InvariantCulture));
                foreach (var cell in regionCells[f[0]])
                {
                    if (!cellCultures.TryGetValue(cell, out var list))
                    {
                        cellCultures[cell] = list = new List<(string, double, double)>();
                    }

                    list.Add(row);
                }
            }

            var groups = Rows(groupCsv).ToDictionary(f => (f[0], f[1]), f => f[2]);
            return new StageCulture(civCulture, cellCultures, groups, regionCells);
        }

        public string? CultureId(string? civId, string cellId, double year)
        {
            string? culture = null;
            if (civId == null || !_civCulture.TryGetValue(civId, out culture))
            {
                if (_cellCultures.TryGetValue(cellId, out var rows))
                {
                    culture = rows.Where(r => r.From <= year && year <= r.To).Select(r => r.Culture).FirstOrDefault();
                }
            }

            return culture;
        }

        public string? CultureOf(string? civId, string regionId, double year) => CultureId(civId, regionId, year);

        public IReadOnlyList<string> RegionsOf(string railRegion) =>
            _regionCells.TryGetValue(railRegion, out var cells) ? cells : (IReadOnlyList<string>)Array.Empty<string>();

        public string Group(string? civId, string cellId, CivStage stage, double year)
        {
            var culture = CultureId(civId, cellId, year);

            if (culture == null)
            {
                return BuildingManifest.Common;
            }

            return _groups.TryGetValue((culture, stage.ToString()), out var group) || _groups.TryGetValue((culture, ""), out group)
                ? group
                : BuildingManifest.Common;
        }

        private static IEnumerable<string[]> Rows(string csv) =>
            csv.Split('\n').Skip(1).Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).Select(l => l.Split(','));
    }
}
