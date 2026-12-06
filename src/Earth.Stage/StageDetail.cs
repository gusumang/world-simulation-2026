using System;
using System.Collections.Generic;
using System.Linq;

namespace Earth.Stage
{
    /// <summary>
    /// Which cells get their full village: the cells nearest the camera focus (stage coordinates; ties by CellId) while
    /// their buildings add up to at most maxBuildings. The nearest cell is always in.
    /// </summary>
    public static class StageDetail
    {
        public const int MaxBuildings = 400;

        public static ISet<string> Near(IReadOnlyList<(string CellId, double X, double Z, int Buildings)> cells, double focusX, double focusZ,
            int maxBuildings = MaxBuildings)
        {
            var near = new HashSet<string>();
            var total = 0;
            foreach (var c in cells.OrderBy(c => (c.X - focusX) * (c.X - focusX) + (c.Z - focusZ) * (c.Z - focusZ)).ThenBy(c => c.CellId, StringComparer.Ordinal))
            {
                if (near.Count > 0 && total + c.Buildings > maxBuildings)
                {
                    break;
                }

                near.Add(c.CellId);
                total += c.Buildings;
            }

            return near;
        }
    }
}
