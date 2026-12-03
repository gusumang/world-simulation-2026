using System.Collections.Generic;
using Earth.Contracts.Render;
using Earth.Geo;
using UnityEngine;

namespace Earth.Unity
{
    /// <summary>
    /// The region view's ground: a thick square slab of the land and sea around a set of cells (the territory). The top
    /// lies on the plane that touches the globe at the clicked cell's centre (each globe direction d is put at
    /// d / dot(d, centre)); every vertex carries its globe direction in uv0, so the globe shader paints the top exactly like
    /// the globe under it. Land (the territory and other land, level with it) stands above the sea. Squares the coast or a
    /// border crosses are split along it (marching triangles), so coasts and borders are not stair-stepped.
    /// Sub-meshes: 0 = territory top, 1 = land walls, 2 = sea top, 3 = sea walls, 4 = other land top.
    /// </summary>
    public static class RegionSlab
    {
        /// <summary>How far the surroundings reach beyond the territory (km).</summary>
        public const float SurroundKm = 1000f;

        /// <summary>How far the sea lies below the land top (globe units).</summary>
        public const float SeaDrop = 0.003f;

        /// <summary>At most this many grid squares along a side; bigger slabs get a wider spacing.</summary>
        private const int MaxGrid = 600;

        private const int Own = 0;
        private const int Water = 1;
        private const int Foreign = 2;

        /// <summary>Unit direction of the cell centre (globe local space).</summary>
        public static Vector3 Centre(CellMap cells, string regionId)
        {
            var cell = Find(cells, regionId);
            return GlobePicker.LocalDirection(cell.Lat, cell.Lon);
        }

        /// <summary>The unit tangent pointing north at that direction (towards +Z at the poles, where north is undefined).</summary>
        public static Vector3 North(Vector3 centre)
        {
            var north = Vector3.ProjectOnPlane(Vector3.up, centre);
            if (north.sqrMagnitude < 1e-6f)
            {
                north = Vector3.ProjectOnPlane(Vector3.forward, centre);
            }

            return north.normalized;
        }

        /// <summary>
        /// A cell's angular reach (radians) from its centre: 2.5 x the radius of a disc of its area, enough to hold an
        /// irregular cell. Also the size unit for the globe camera's end distance and the prop scatter.
        /// </summary>
        public static float HalfAngle(CellMap cells, string regionId)
        {
            return (float)(2.5 * System.Math.Sqrt(Find(cells, regionId).AreaKm2 / System.Math.PI) / GeoMath.EarthRadiusKm);
        }

        private static Cell Find(CellMap cells, string regionId)
        {
            foreach (var cell in cells.Cells)
            {
                if (cell.Id == regionId)
                {
                    return cell;
                }
            }

            throw new KeyNotFoundException(regionId);
        }

        /// <summary>
        /// The cells the region view shows for a click: every cell of the clicked cell's owner whose centre is within
        /// <paramref name="maxDegrees"/> of the clicked one (farther land would be too stretched on the flat slab).
        /// An unowned cell stands alone.
        /// </summary>
        public static IReadOnlyList<string> Territory(WorldFrame world, CellMap cells, string regionId, float maxDegrees = 35f)
        {
            string owner = null;
            foreach (var region in world.Regions)
            {
                if (region.Id == regionId)
                {
                    owner = region.OwnerCivId;
                }
            }

            if (owner == null)
            {
                return new[] { regionId };
            }

            var centres = new Dictionary<string, Vector3>();
            foreach (var cell in cells.Cells)
            {
                centres[cell.Id] = GlobePicker.LocalDirection(cell.Lat, cell.Lon);
            }

            var territory = new List<string>();
            foreach (var region in world.Regions)
            {
                if (region.OwnerCivId == owner && Vector3.Angle(centres[regionId], centres[region.Id]) <= maxDegrees)
                {
                    territory.Add(region.Id);
                }
            }

            return territory;
        }

        /// <param name="regionIds">The territory: the shown country's cells (the rest is surroundings).</param>
        /// <param name="centre">Unit direction where the slab's plane touches the globe (the clicked cell's centre).</param>
        /// <param name="step">Smallest grid spacing on the plane.</param>
        public static Mesh Build(CellMap cells, IReadOnlyCollection<string> regionIds, Vector3 centre, float step = 0.004f, float thickness = 0.02f)
        {
            var ids = new HashSet<string>(regionIds);
            var (north, east, half, grid) = Layout(cells, ids, centre, step);

            // Grid points on the tangent plane and what lies under each.
            var n = grid + 1;
            var points = new Vector3[n * n];
            var under = new int[n * n];
            for (var j = 0; j < n; j++)
            {
                for (var i = 0; i < n; i++)
                {
                    var p = Point(centre, north, east, half, grid, i, j);
                    points[j * n + i] = p;
                    under[j * n + i] = Under(cells, ids, p);
                }
            }

            var drops = new[] { 0f, SeaDrop, 0f };
            var tops = new[] { new List<int>(), new List<int>(), new List<int>() };
            var landWalls = new List<int>();
            var seaWalls = new List<int>();
            var vertices = new List<Vector3>();
            var directions = new List<Vector3>();
            var normals = new List<Vector3>();

            // Plane points beyond the grid ones: square centres, border crossings and their kinds.
            var plane = new List<Vector3>(points);
            var kindOf = new List<int>(under);
            var crossings = new Dictionary<long, int>();
            var topIndex = new Dictionary<long, int>();

            int AddPoint(Vector3 p, int kind)
            {
                plane.Add(p);
                kindOf.Add(kind);
                return plane.Count - 1;
            }

            // A top vertex of plane point k at a kind's height, shared by the polygons of that kind.
            int Top(int k, int kind)
            {
                var key = (long)k * 3 + kind;
                if (!topIndex.TryGetValue(key, out var index))
                {
                    index = vertices.Count;
                    topIndex[key] = index;
                    vertices.Add(plane[k] - centre * drops[kind]);
                    directions.Add(plane[k].normalized);
                    normals.Add(centre);
                }

                return index;
            }

            // Where the kind changes between plane points a and b (binary search), kept on the territory's side, else on
            // the land's side, so territory polygons never reach outside the territory. Shared by both squares of an edge.
            int Cross(int a, int b)
            {
                var key = (long)Mathf.Min(a, b) * int.MaxValue + Mathf.Max(a, b);
                if (crossings.TryGetValue(key, out var found))
                {
                    return found;
                }

                if (Rank(kindOf[b]) > Rank(kindOf[a]))
                {
                    (a, b) = (b, a);
                }

                Vector3 keep = plane[a], away = plane[b];
                for (var halving = 0; halving < 6; halving++)
                {
                    var mid = (keep + away) * 0.5f;
                    if (Under(cells, ids, mid) == kindOf[a])
                    {
                        keep = mid;
                    }
                    else
                    {
                        away = mid;
                    }
                }

                return crossings[key] = AddPoint(keep, kindOf[a]);
            }

            // A polygon (convex or fanning from its first point) of one kind.
            void Polygon(int kind, params int[] ks)
            {
                for (var t = 1; t + 1 < ks.Length; t++)
                {
                    AddTriangle(tops[kind], vertices, Top(ks[0], kind), Top(ks[t], kind), Top(ks[t + 1], kind), centre);
                }
            }

            // A wall under the plane segment a-b, from `from` to `to` below the plane, facing `outward`.
            void Wall(List<int> into, Vector3 a, Vector3 b, float from, float to, Vector3 outward)
            {
                var start = vertices.Count;
                vertices.Add(a - centre * from);
                vertices.Add(b - centre * from);
                vertices.Add(b - centre * to);
                vertices.Add(a - centre * to);
                for (var v = start; v < start + 4; v++)
                {
                    directions.Add(vertices[v].normalized);
                    normals.Add(outward);
                }

                AddQuad(into, vertices, start, start + 1, start + 2, start + 3, outward);
            }

            // The boundary a-b between two kinds: a coast wall when one side is sea, facing the sea point `seaSide`.
            void Boundary(int kindA, int kindB, int a, int b, Vector3 seaSide)
            {
                if ((kindA == Water) == (kindB == Water))
                {
                    return;
                }

                var mid = (plane[a] + plane[b]) * 0.5f;
                var outward = Vector3.Cross(centre, plane[b] - plane[a]).normalized;
                if (Vector3.Dot(outward, seaSide - mid) < 0f)
                {
                    outward = -outward;
                }

                Wall(landWalls, plane[a], plane[b], 0f, SeaDrop, outward);
            }

            // Marching triangles: one triangle of plane points split by kind along the crossings of its edges.
            void Triangle(int p0, int p1, int p2)
            {
                int k0 = kindOf[p0], k1 = kindOf[p1], k2 = kindOf[p2];
                if (k0 == k1 && k1 == k2)
                {
                    Polygon(k0, p0, p1, p2);
                    return;
                }

                if (k0 != k1 && k1 != k2 && k0 != k2)
                {
                    int x01 = Cross(p0, p1), x12 = Cross(p1, p2), x20 = Cross(p2, p0);
                    var own = k0 == Own ? p0 : k1 == Own ? p1 : p2;
                    var middle = (plane[p0] + plane[p1] + plane[p2]) / 3f;
                    for (var halving = 0; halving < 6 && Under(cells, ids, middle) != Own; halving++)
                    {
                        middle = (middle + plane[own]) * 0.5f;
                    }

                    var m = AddPoint(middle, Own);
                    Polygon(k0, p0, x01, m, x20);
                    Polygon(k1, p1, x12, m, x01);
                    Polygon(k2, p2, x20, m, x12);
                    var sea = k0 == Water ? p0 : k1 == Water ? p1 : p2;
                    Boundary(k0, k1, m, x01, plane[sea]);
                    Boundary(k1, k2, m, x12, plane[sea]);
                    Boundary(k2, k0, m, x20, plane[sea]);
                    return;
                }

                // Two kinds: the odd one out (v) against the pair (u, w).
                int v, u, w;
                if (k1 == k2) (v, u, w) = (p0, p1, p2);
                else if (k0 == k2) (v, u, w) = (p1, p2, p0);
                else (v, u, w) = (p2, p0, p1);
                int xu = Cross(v, u), xw = Cross(v, w);
                Polygon(kindOf[v], v, xu, xw);
                Polygon(kindOf[u], xu, u, w, xw);
                Boundary(kindOf[v], kindOf[u], xu, xw, plane[kindOf[v] == Water ? v : u]);
            }

            for (var j = 0; j < grid; j++)
            {
                for (var i = 0; i < grid; i++)
                {
                    var k = j * n + i;
                    int a = k, b = k + 1, c = k + n + 1, d = k + n;
                    if (under[a] == under[b] && under[b] == under[c] && under[c] == under[d])
                    {
                        Polygon(under[a], a, b, c, d);
                    }
                    else
                    {
                        var middle = (points[a] + points[c]) * 0.5f;
                        var m = AddPoint(middle, Under(cells, ids, middle));
                        Triangle(m, a, b);
                        Triangle(m, b, c);
                        Triangle(m, c, d);
                        Triangle(m, d, a);
                    }
                }
            }

            // The slab's sides: walls from each kind's top down to the bottom, split where the kind changes along the edge.
            void Side(int a, int b, Vector3 outward)
            {
                var split = kindOf[a] == kindOf[b] ? new[] { a, b } : new[] { a, Cross(a, b), b };
                for (var s = 0; s + 1 < split.Length; s++)
                {
                    var kind = kindOf[split[s == 0 ? 0 : split.Length - 1]];
                    Wall(kind == Water ? seaWalls : landWalls, plane[split[s]], plane[split[s + 1]], drops[kind], thickness, outward);
                }
            }

            for (var t = 0; t < grid; t++)
            {
                Side(t, t + 1, -north);
                Side(grid * n + t, grid * n + t + 1, north);
                Side(t * n, (t + 1) * n, -east);
                Side(t * n + grid, (t + 1) * n + grid, east);
            }

            var mesh = new Mesh { name = "RegionSlab", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, subMeshCount = 5 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, directions);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tops[Own], 0);
            mesh.SetTriangles(landWalls, 1);
            mesh.SetTriangles(tops[Water], 2);
            mesh.SetTriangles(seaWalls, 3);
            mesh.SetTriangles(tops[Foreign], 4);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Whether a point on the slab plane lies on a whole territory square of <see cref="Build"/>'s grid (all four corners
        /// in the territory), so props keep off the coast and border squares that Build splits between kinds.
        /// </summary>
        public static System.Func<Vector3, bool> OnTerritory(CellMap cells, IReadOnlyCollection<string> regionIds, Vector3 centre, float step = 0.004f)
        {
            var ids = new HashSet<string>(regionIds);
            var (north, east, half, grid) = Layout(cells, ids, centre, step);
            var size = 2f * half / grid;
            return p =>
            {
                var i = Mathf.FloorToInt((Vector3.Dot(p, east) + half) / size);
                var j = Mathf.FloorToInt((Vector3.Dot(p, north) + half) / size);
                return i >= 0 && j >= 0 && i < grid && j < grid
                    && Under(cells, ids, Point(centre, north, east, half, grid, i, j)) == Own
                    && Under(cells, ids, Point(centre, north, east, half, grid, i + 1, j)) == Own
                    && Under(cells, ids, Point(centre, north, east, half, grid, i, j + 1)) == Own
                    && Under(cells, ids, Point(centre, north, east, half, grid, i + 1, j + 1)) == Own;
            };
        }

        /// <summary>The slab's axes, half width on the plane and squares along a side.</summary>
        private static (Vector3 North, Vector3 East, float Half, int Grid) Layout(CellMap cells, HashSet<string> ids, Vector3 centre, float step)
        {
            var north = North(centre);
            var east = Vector3.Cross(north, centre).normalized;

            // Half width: every territory cell (its centre angle plus its own half width) plus the surroundings, at most 60 degrees.
            var reach = 0f;
            foreach (var id in ids)
            {
                reach = Mathf.Max(reach, Vector3.Angle(centre, Centre(cells, id)) * Mathf.Deg2Rad + HalfAngle(cells, id));
            }

            reach += (float)(SurroundKm / GeoMath.EarthRadiusKm);
            var half = Mathf.Tan(Mathf.Min(reach, 60f * Mathf.Deg2Rad));
            return (north, east, half, Mathf.Min(MaxGrid, Mathf.CeilToInt(2f * half / step)));
        }

        private static Vector3 Point(Vector3 centre, Vector3 north, Vector3 east, float half, int grid, int i, int j)
        {
            return centre + east * Mathf.Lerp(-half, half, (float)i / grid) + north * Mathf.Lerp(-half, half, (float)j / grid);
        }

        private static int Under(CellMap cells, HashSet<string> ids, Vector3 p)
        {
            var d = p.normalized;
            var (lat, lon) = GeoMath.FromDirection(d.x, d.y, d.z);
            var at = cells.RegionAt(lat, lon);
            return at == null ? Water : ids.Contains(at) ? Own : Foreign;
        }

        /// <summary>A triangle wound to face <paramref name="facing"/>.</summary>
        private static void AddTriangle(List<int> triangles, List<Vector3> vertices, int a, int b, int c, Vector3 facing)
        {
            if (Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), facing) < 0f)
            {
                (b, c) = (c, b);
            }

            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        /// <summary>Territory, then other land, then sea: which side a crossing is kept on.</summary>
        private static int Rank(int kind) => kind == Own ? 2 : kind == Foreign ? 1 : 0;

        /// <summary>Two triangles over a, b, c, d (in order around the quad), wound to face <paramref name="facing"/>.</summary>
        private static void AddQuad(List<int> triangles, List<Vector3> vertices, int a, int b, int c, int d, Vector3 facing)
        {
            if (Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), facing) < 0f)
            {
                (b, d) = (d, b);
            }

            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(d);
        }
    }
}
