using Earth.Geo;

namespace Earth.Unity.Tests
{
    /// <summary>Small fake cell maps for the region view tests.</summary>
    public static class TestMaps
    {
        /// <summary>
        /// 360x180 grid, one pixel per degree. r000 = latitude 10..30, longitude 20..50.
        /// r001 = latitude 0..20, longitude 170..180 and -180..-170 (across the date line).
        /// r002 = latitude 10..30, longitude 50..60 (east of r000). The rest is ocean.
        /// </summary>
        public static CellMap Boxes()
        {
            var ids = new ushort[360 * 180];
            var areas = new double[3];
            for (var y = 0; y < 180; y++)
            {
                var lat = 89.5 - y;
                for (var x = 0; x < 360; x++)
                {
                    var lon = x - 179.5;
                    ushort id = 0;
                    if (lat > 10 && lat < 30 && lon > 20 && lon < 50)
                    {
                        id = 1;
                    }
                    else if (lat > 0 && lat < 20 && (lon > 170 || lon < -170))
                    {
                        id = 2;
                    }
                    else if (lat > 10 && lat < 30 && lon > 50 && lon < 60)
                    {
                        id = 3;
                    }

                    ids[y * 360 + x] = id;
                    if (id != 0)
                    {
                        areas[id - 1] += GeoMath.PixelAreaKm2(y, 360, 180);
                    }
                }
            }

            return new CellMap(360, 180, ids, new[]
            {
                new Cell { Id = "r000", Lat = 20, Lon = 35, AreaKm2 = areas[0] },
                new Cell { Id = "r001", Lat = 10, Lon = 180, AreaKm2 = areas[1] },
                new Cell { Id = "r002", Lat = 20, Lon = 55, AreaKm2 = areas[2] },
            });
        }

        /// <summary>360x180 grid, one pixel per degree. r000 = a small island, latitude 10..13, longitude 20..23. The rest is ocean.</summary>
        public static CellMap Island()
        {
            var ids = new ushort[360 * 180];
            var area = 0.0;
            for (var y = 0; y < 180; y++)
            {
                var lat = 89.5 - y;
                for (var x = 0; x < 360; x++)
                {
                    var lon = x - 179.5;
                    if (lat > 10 && lat < 13 && lon > 20 && lon < 23)
                    {
                        ids[y * 360 + x] = 1;
                        area += GeoMath.PixelAreaKm2(y, 360, 180);
                    }
                }
            }

            return new CellMap(360, 180, ids, new[] { new Cell { Id = "r000", Lat = 11.5, Lon = 21.5, AreaKm2 = area } });
        }
    }
}
