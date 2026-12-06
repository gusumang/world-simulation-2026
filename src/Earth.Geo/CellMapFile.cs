using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Earth.Geo
{
    /// <summary>
    /// Files of a cell map: cells.json (grid size and cell list), cells.idmap.gz (the ids as little-endian ushorts, top row
    /// first, gzipped) and adjacency.json (land borders in the format WorldAdjacency.FromJson reads).
    /// </summary>
    public static class CellMapFile
    {
        public static void Save(CellMap map, string directory)
        {
            Directory.CreateDirectory(directory);

            var cells = new JArray();
            foreach (var cell in map.Cells)
            {
                cells.Add(new JObject
                {
                    ["id"] = cell.Id,
                    ["lat"] = Math.Round(cell.Lat, 4),
                    ["lon"] = Math.Round(cell.Lon, 4),
                    ["areaKm2"] = Math.Round(cell.AreaKm2, 4),
                });
            }

            WriteJson(Path.Combine(directory, "cells.json"), new JObject { ["width"] = map.Width, ["height"] = map.Height, ["cells"] = cells });

            var pairs = new JArray();
            foreach (var (a, b) in map.LandBorders())
            {
                pairs.Add(new JArray(a, b));
            }

            WriteJson(Path.Combine(directory, "adjacency.json"), new JObject { ["pairs"] = pairs });

            var raw = new byte[map.Ids.Length * 2];
            for (var i = 0; i < map.Ids.Length; i++)
            {
                raw[2 * i] = (byte)(map.Ids[i] & 0xFF);
                raw[2 * i + 1] = (byte)(map.Ids[i] >> 8);
            }

            using (var file = File.Create(Path.Combine(directory, "cells.idmap.gz")))
            using (var gzip = new GZipStream(file, CompressionLevel.Optimal))
            {
                gzip.Write(raw, 0, raw.Length);
            }
        }

        /// <summary>Takes file contents, not paths (Unity reads them from StreamingAssets).</summary>
        public static CellMap Load(string cellsJson, byte[] idmapGz)
        {
            var json = JObject.Parse(cellsJson);
            var width = (int)json["width"]!;
            var height = (int)json["height"]!;
            var cells = new List<Cell>();
            foreach (var c in (JArray)json["cells"]!)
            {
                cells.Add(new Cell { Id = (string)c["id"]!, Lat = (double)c["lat"]!, Lon = (double)c["lon"]!, AreaKm2 = (double)c["areaKm2"]! });
            }

            var raw = new MemoryStream();
            using (var gzip = new GZipStream(new MemoryStream(idmapGz), CompressionMode.Decompress))
            {
                gzip.CopyTo(raw);
            }

            var bytes = raw.GetBuffer();
            var ids = new ushort[width * height];
            for (var i = 0; i < ids.Length; i++)
            {
                ids[i] = (ushort)(bytes[2 * i] | (bytes[2 * i + 1] << 8));
            }

            return new CellMap(width, height, ids, cells);
        }

        public static CellMap LoadDirectory(string directory)
        {
            return Load(File.ReadAllText(Path.Combine(directory, "cells.json")), File.ReadAllBytes(Path.Combine(directory, "cells.idmap.gz")));
        }

        private static void WriteJson(string path, JObject json)
        {
            using (var text = new StreamWriter(path) { NewLine = "\n" })
            using (var writer = new JsonTextWriter(text) { Formatting = Formatting.Indented })
            {
                json.WriteTo(writer);
            }
        }
    }
}
