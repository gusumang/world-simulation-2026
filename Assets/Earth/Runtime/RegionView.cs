using System;
using System.Collections.Generic;
using System.Linq;
using Earth.Contracts.Render;
using Earth.Contracts.World;
using Earth.Geo;
using Earth.Stage;
using UnityEngine;

namespace Earth.Unity
{
    /// <summary>
    /// The region view: one slab for the shown cells and their surroundings (top painted by copies of the globe material
    /// with the climate ground pictures, other land without owner colours or borders, earth-brown walls), the settlement net
    /// of the clicked cell's civ (<see cref="StagePlanner"/>: capital, towns, hamlets, roads, border gates, ports) and nature
    /// by climate on every cell (<see cref="NatureScatter"/>: trees everywhere, bushes, grass and rocks near the focus, off
    /// towns, roads and farms; a cone where a climate has no tree model). Town yards always show; buildings, hamlet ground
    /// and small nature only on the cells nearest the focus (<see cref="StageDetail"/>). Each refresh compares the new net
    /// with what stands by id: only gone buildings go, only new ones are built, a new stage swaps models in place.
    /// It sits either on the globe (<see cref="PlaceOnGlobe"/> raises it out of the surface) or, once the globe is off, on
    /// the region stage (<see cref="PlaceOnStage"/>): the clicked cell's centre at the origin, its up = +Y, north = +Z,
    /// every country at the same scale.
    /// </summary>
    public sealed class RegionView : MonoBehaviour
    {
        /// <summary>Stage units per globe unit.</summary>
        public const float StageScale = 125f;

        private static readonly Color Earth = new Color32(0x8A, 0x5A, 0x36, 255);
        private static readonly Color Leaves = new Color32(0x2F, 0x7D, 0x32, 255);
        private static readonly Color DeepSea = new Color32(0x1B, 0x4E, 0xA0, 255);

        /// <summary>Slab offset along the centre at Lift 0: sunk below the globe surface.</summary>
        private const float Sunk = -0.03f;

        /// <summary>Ground pictures in Resources/Ground (graphics-region-ground): five for the climates, then dirt, wheat, paddy.</summary>
        public static readonly string[] GroundNames = { "grass", "drygrass", "sand", "tundra", "snow", "dirt", "wheat", "paddy" };

        /// <summary>Shader property of each climate picture (the first five ground names).</summary>
        private static readonly string[] GroundProperties = { "_GroundGrass", "_GroundDryGrass", "_GroundSand", "_GroundTundra", "_GroundSnow" };

        /// <summary>Patch height above the slab top (globe units).</summary>
        private const float PatchLift = 0.0002f;

        /// <summary>Picture and fallback colour of each ground patch kind (Yard, Wheat, Paddy).</summary>
        private static readonly (string Picture, Color Colour)[] PatchLooks =
        {
            ("dirt", new Color32(0x8A, 0x6A, 0x44, 255)), ("wheat", new Color32(0xD8, 0xB6, 0x57, 255)), ("paddy", new Color32(0x7F, 0xB0, 0x8A, 255)),
        };

        private static Material _earth;
        private static Material _deepSea;
        private static Material _leaves;
        private static Dictionary<string, Texture2D> _grounds;
        private static Material[] _patchMaterials;
        private Material _territory;
        private Material _plainLand;
        private static Mesh _cone;

        private BuildingManifest _manifest;
        private StageCulture _culture;
        private BuildingLoader _loader;
        private Dictionary<string, BuildingEntry> _entries;
        private NatureManifest _nature;
        private BiomeMap _biomes;

        private GameObject _slab;
        private Vector3 _centre;
        private Quaternion _upright;
        private CellMap _cells;
        private Func<Vector3, bool> _onTerritory;
        private long _seed;
        private StagePlanner _planner;
        private StageNet _net;
        private IReadOnlyList<Road> _roadsShown;
        private Dictionary<string, int> _counts = new Dictionary<string, int>();
        private (IReadOnlyList<Road> Roads, string Towns, List<Settlement> Hamlets) _natureMadeFor;
        private GameObject _roads;
        private readonly Dictionary<string, Plot> _plots = new Dictionary<string, Plot>();
        private readonly Dictionary<string, (GameObject Holder, string ModelId)> _standing = new Dictionary<string, (GameObject, string)>();
        private readonly Dictionary<string, (GameObject Root, IReadOnlyList<GeoPatch> Patches)> _groundsShown =
            new Dictionary<string, (GameObject, IReadOnlyList<GeoPatch>)>();
        private ISet<string> _detailed = new HashSet<string>();
        private int _pending;
        private readonly List<double> _population = new List<double>();

        /// <summary>One shown cell: its tangent frame and its nature.</summary>
        private sealed class Plot
        {
            public string Id;
            public Vector3 Centre;
            public Vector3 East;
            public Vector3 North;
            public string ClearKey;
            public IReadOnlyList<Prop> Nature;
            public GameObject Trees;
            public GameObject Small;
        }

        /// <summary>The clicked cell the view is centred on; null = nothing shown.</summary>
        public string RegionId { get; private set; }

        /// <summary>Whether every building asked for so far is loaded and standing.</summary>
        public bool Ready => _pending == 0;

        public void Init(BuildingManifest manifest, NatureManifest nature, BiomeMap biomes, StageCulture culture, BuildingLoader loader)
        {
            _manifest = manifest;
            _nature = nature;
            _biomes = biomes;
            _culture = culture;
            _loader = loader;
            _entries = manifest.Entries.ToDictionary(e => e.Id);
        }

        /// <summary>On the globe: 0 = hidden below the surface, 1 = top <see cref="DivePath.Lift"/> above it.</summary>
        public void PlaceOnGlobe(float lift)
        {
            transform.SetPositionAndRotation(_centre * Mathf.Lerp(Sunk, DivePath.Lift, lift), Quaternion.identity);
            transform.localScale = Vector3.one;
            _slab.SetActive(lift > 0f);
        }

        /// <summary>On the region stage (the globe is off).</summary>
        public void PlaceOnStage()
        {
            var stage = StageMatrix;
            transform.SetPositionAndRotation(stage.GetPosition(), stage.rotation);
            transform.localScale = Vector3.one * StageScale;
            _slab.SetActive(true);
        }

        /// <summary>Bounds of the territory part of the slab on the stage (whether or not it is there yet).</summary>
        public Bounds StageBounds
        {
            get
            {
                var stage = StageMatrix;
                var local = _slab.GetComponent<MeshFilter>().sharedMesh.GetSubMesh(0).bounds;
                var bounds = new Bounds(stage.MultiplyPoint3x4(local.center), Vector3.zero);
                for (var corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                    bounds.Encapsulate(stage.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, sign)));
                }

                return bounds;
            }
        }

        /// <summary>Globe space to stage space: centre to the origin, its up to +Y, its north to +Z, scaled.</summary>
        private Matrix4x4 StageMatrix
        {
            get
            {
                var rotation = Quaternion.Inverse(_upright);
                return Matrix4x4.TRS(-(rotation * _centre) * StageScale, rotation, Vector3.one * StageScale);
            }
        }

        /// <param name="regionIds">The cells to show (see <see cref="RegionSlab.Territory"/>).</param>
        /// <param name="centreId">The clicked cell: the slab touches the globe at its centre, and its owner is the stage civ.</param>
        public void Show(CellMap cells, IReadOnlyCollection<string> regionIds, string centreId, IRenderView view, Material globeMaterial)
        {
            Hide();
            RegionId = centreId;
            _cells = cells;
            _seed = view.World.Seed;
            _centre = RegionSlab.Centre(cells, centreId);
            _upright = Quaternion.LookRotation(RegionSlab.North(_centre), _centre);
            _onTerritory = RegionSlab.OnTerritory(cells, regionIds, _centre);
            if (_plainLand == null && globeMaterial != null)
            {
                // Copies, so the ground pictures stay off the globe; they share its palette and climate textures.
                _territory = GroundMaterial(globeMaterial);
                _plainLand = GroundMaterial(globeMaterial);
                _plainLand.SetFloat("_Plain", 1f);
            }

            if (_territory != null)
            {
                var north = RegionSlab.North(_centre);
                foreach (var material in new[] { _territory, _plainLand })
                {
                    material.SetVector("_GroundCentre", _centre);
                    material.SetVector("_GroundEast", Vector3.Cross(north, _centre).normalized);
                    material.SetVector("_GroundNorth", north);
                }
            }

            _slab = Part("Slab " + centreId, transform, RegionSlab.Build(cells, regionIds, _centre), _territory, _earth ??= Flat(Earth), globeMaterial, _deepSea ??= Flat(DeepSea), _plainLand);

            foreach (var id in regionIds)
            {
                var centre = RegionSlab.Centre(cells, id);
                var north = RegionSlab.North(centre);
                _plots[id] = new Plot { Id = id, Centre = centre, North = north, East = Vector3.Cross(north, centre).normalized };
            }

            var civ = view.World.Regions.FirstOrDefault(r => r.Id == centreId)?.OwnerCivId;
            _planner = new StagePlanner(cells, regionIds, civ, _seed, _manifest, _culture);
            Refresh(view);
            Focus(Vector3.zero);
            PlaceOnGlobe(0f);
        }

        /// <summary>Plans the net for this snapshot and changes on the slab only what differs from what stands.</summary>
        public void Refresh(IRenderView view)
        {
            _population.Clear();
            _population.AddRange(view.World.Regions.Where(r => _plots.ContainsKey(r.Id)).Select(r => r.Population));
            _net = _planner.Update(view.World);
            _counts = _net.Settlements.SelectMany(s => s.Buildings).GroupBy(b => b.CellId).ToDictionary(g => g.Key, g => g.Count());
            Sync();
        }

        /// <summary>Gives the cells nearest the stage focus their buildings, hamlet ground and small nature, changing only what moved.</summary>
        public void Focus(Vector3 stageFocus)
        {
            var stage = StageMatrix;
            var cells = _plots.Values.Select(p =>
            {
                var at = stage.MultiplyPoint3x4(p.Centre / Vector3.Dot(p.Centre, _centre));
                return (p.Id, (double)at.x, (double)at.z, _counts.TryGetValue(p.Id, out var n) ? n : 0);
            }).ToList();
            var detailed = StageDetail.Near(cells, stageFocus.x, stageFocus.z);
            if (!detailed.SetEquals(_detailed))
            {
                _detailed = detailed;
                Sync();
            }
        }

        /// <summary>Stage position (y = 0) of a shown cell's centre; false when the cell is not on the stage.</summary>
        public bool TryStagePoint(string regionId, out Vector3 at)
        {
            if (!_plots.TryGetValue(regionId, out var plot))
            {
                at = default;
                return false;
            }

            var point = StageMatrix.MultiplyPoint3x4(plot.Centre / Vector3.Dot(plot.Centre, _centre));
            at = new Vector3(point.x, 0f, point.z);
            return true;
        }

        /// <summary>One line for the log: cells, detailed cells, standing buildings, towns, houses, people per cell.</summary>
        public string Describe()
        {
            var standing = _standing.Values.Sum(s => s.Holder.transform.childCount);
            var length = _net.Roads.Sum(r => r.Points.Zip(r.Points.Skip(1), Tangent.Distance).Sum());
            return $"칸 {_plots.Count}개, 상세 {_detailed.Count}개, 건물 {standing}채, 도시 {_net.Settlements.Count(s => s.Tier == Tier.City)}곳, "
                + $"소도시 {_net.Settlements.Count(s => s.Tier == Tier.Town)}곳, 집 {_net.Settlements.Sum(s => s.Houses)}채, "
                + $"길 {_net.Roads.Count}개(길이 {length:F2}), 칸당 인구 {_population.Min():F0}~{_population.Max():F0}";
        }

        public void Hide()
        {
            if (_slab == null)
            {
                return;
            }

            // The slab and patch meshes are built per visit; the materials and prop meshes are shared and kept.
            var mesh = _slab.GetComponent<MeshFilter>().sharedMesh;
            Kill(mesh);
            foreach (var ground in _groundsShown.Values)
            {
                KillGround(ground.Root);
            }

            KillGround(_roads);

            Kill(_slab);
            _loader.Clear();
            _plots.Clear();
            _standing.Clear();
            _groundsShown.Clear();
            _detailed = new HashSet<string>();
            _planner = null;
            _net = null;
            _roads = null;
            _roadsShown = null;
            _natureMadeFor = default;
            _slab = null;
            RegionId = null;
        }

        /// <summary>Whether every ground picture is there (otherwise the slab keeps the plain climate colours).</summary>
        public static bool GroundTexturesComplete(IReadOnlyDictionary<string, Texture2D> loaded)
        {
            return GroundNames.All(name => loaded.TryGetValue(name, out var texture) && texture != null);
        }

        /// <summary>The ground pictures from Resources/Ground, read once (a missing one is null).</summary>
        private static Dictionary<string, Texture2D> Grounds =>
            _grounds ??= GroundNames.ToDictionary(name => name, name => Resources.Load<Texture2D>("Ground/" + name));

        /// <summary>A copy of the globe material with the climate ground pictures on (if all of them are there).</summary>
        private static Material GroundMaterial(Material globeMaterial)
        {
            var material = new Material(globeMaterial);
            for (var i = 0; i < GroundProperties.Length; i++)
            {
                material.SetTexture(GroundProperties[i], Grounds[GroundNames[i]]);
            }

            material.SetFloat("_Detail", GroundTexturesComplete(Grounds) ? 1f : 0f);
            // On the stage the land keeps its natural colour; the owner colour shows mostly along the border.
            material.SetFloat("_OwnerTint", 0.1f);
            return material;
        }

        /// <summary>Brings the slab in line with the net: buildings by id, ground by settlement, nature by cell.</summary>
        private void Sync()
        {
            SyncBuildings();
            SyncGround();
            if (!ReferenceEquals(_net.Roads, _roadsShown))
            {
                KillGround(_roads);
                _roadsShown = _net.Roads;
                _roads = Part("Roads", _slab.transform, RoadMesh(_net.Roads), PatchMaterials[(int)GroundKind.Yard]);
            }

            // Nature only needs another look when its obstacles may have moved: the roads, the town circles, the hamlets.
            var obstacles = (_net.Roads, string.Join(",", _net.Settlements.Where(s => s.Tier != Tier.Hamlet).Select(s => $"{s.Id}:{s.Tier}")),
                _net.Settlements.Where(s => s.Tier == Tier.Hamlet).ToList());
            var moved = !ReferenceEquals(obstacles.Roads, _natureMadeFor.Roads) || obstacles.Item2 != _natureMadeFor.Towns
                        || !obstacles.Item3.SequenceEqual(_natureMadeFor.Hamlets ?? new List<Settlement>());
            _natureMadeFor = obstacles;
            foreach (var plot in _plots.Values)
            {
                SyncNature(plot, moved);
            }
        }

        /// <summary>
        /// The buildings, gate and port models of the detailed cells, not on the coast squares drawn as sea (a port may be):
        /// gone ids go, new ids get a holder, a changed model is swapped inside its holder.
        /// </summary>
        private void SyncBuildings()
        {
            var wanted = new Dictionary<string, (string ModelId, Vector3 At, float Turn)>();
            void Want(string id, string modelId, GeoPoint point, string cellId, double turn, bool anywhere = false)
            {
                if (modelId == null || !_detailed.Contains(cellId))
                {
                    return;
                }

                var at = OnSlab(point);
                if (anywhere || _onTerritory(at))
                {
                    wanted[id] = (modelId, at, (float)turn);
                }
            }

            foreach (var b in _net.Settlements.SelectMany(s => s.Buildings))
            {
                Want(b.Id, b.ModelId, b.At, b.CellId, b.TurnDeg);
            }

            foreach (var g in _net.Gates)
            {
                Want(g.Id, g.ModelId, g.At, g.CellId, 0);
            }

            foreach (var p in _net.Ports)
            {
                Want(p.Id, p.ModelId, p.At, p.SettlementId, 0, anywhere: true);
            }

            foreach (var id in _standing.Keys.Where(id => !wanted.ContainsKey(id)).ToList())
            {
                Kill(_standing[id].Holder);
                _standing.Remove(id);
            }

            foreach (var pair in wanted)
            {
                var (modelId, at, turn) = pair.Value;
                if (_standing.TryGetValue(pair.Key, out var standing))
                {
                    if (standing.ModelId == modelId)
                    {
                        continue;
                    }

                    foreach (Transform model in standing.Holder.transform)
                    {
                        Kill(model.gameObject);
                    }
                }
                else
                {
                    standing.Holder = Holder("B " + pair.Key);
                    standing.Holder.transform.localPosition = at;
                    standing.Holder.transform.localRotation = _upright * Quaternion.Euler(0f, turn, 0f);
                }

                _standing[pair.Key] = (standing.Holder, modelId);
                Stand(pair.Key, standing.Holder, modelId);
            }
        }

        /// <summary>Town yards always, hamlet ground near the focus; a settlement's ground is rebuilt only when its patches change.</summary>
        private void SyncGround()
        {
            var wanted = _net.Settlements.Where(s => s.Ground.Count > 0 && (s.Tier != Tier.Hamlet || _detailed.Contains(s.Id)))
                .ToDictionary(s => s.Id, s => s.Ground);
            foreach (var id in _groundsShown.Keys.Where(id => !wanted.TryGetValue(id, out var patches) || !patches.SequenceEqual(_groundsShown[id].Patches)).ToList())
            {
                KillGround(_groundsShown[id].Root);
                _groundsShown.Remove(id);
            }

            foreach (var pair in wanted.Where(g => !_groundsShown.ContainsKey(g.Key)))
            {
                _groundsShown[pair.Key] = (Ground(pair.Key, pair.Value), pair.Value);
            }
        }

        /// <summary>A cell's nature, scattered again only when the obstacles around it change; small props near the focus only.</summary>
        private void SyncNature(Plot plot, bool moved)
        {
            var reach = RegionSlab.HalfAngle(_cells, plot.Id);
            var (clear, key) = moved ? StageClear.Around(_net, GeoOf(plot.Centre), reach) : (null, plot.ClearKey);
            if (key != plot.ClearKey)
            {
                plot.ClearKey = key;
                plot.Nature = NatureScatter.Scatter(_seed, plot.Id, Mathf.Tan(reach), (e, n) => clear(GeoOf(Direction(plot, e, n))),
                    (e, n) => Inside(plot, e, n), (e, n) => BiomeAt(plot, e, n), _nature);
                Kill(plot.Trees);
                plot.Trees = Props("Trees " + plot.Id, plot, plot.Nature.Where(p => p.Kind == NatureManifest.Tree));
                Kill(plot.Small);
                plot.Small = null;
            }

            var detailed = _detailed.Contains(plot.Id);
            if (detailed != (plot.Small != null))
            {
                Kill(plot.Small);
                plot.Small = detailed ? Props("Small " + plot.Id, plot, plot.Nature.Where(p => p.Kind != NatureManifest.Tree)) : null;
            }
        }

        private static GeoPoint GeoOf(Vector3 direction)
        {
            var (lat, lon) = GeoMath.FromDirection(direction.x, direction.y, direction.z);
            return new GeoPoint(lat, lon);
        }

        /// <summary>Slab-space position of a point on the globe.</summary>
        private Vector3 OnSlab(GeoPoint p)
        {
            var d = GlobePicker.LocalDirection(p.Lat, p.Lon);
            return d / Vector3.Dot(d, _centre);
        }

        /// <summary>Whether a point east/north of the cell's centre is in the cell and on the land the slab draws (not a coast square).</summary>
        private bool Inside(Plot plot, double east, double north)
        {
            var d = Direction(plot, east, north);
            var (lat, lon) = GeoMath.FromDirection(d.x, d.y, d.z);
            return _cells.RegionAt(lat, lon) == plot.Id && _onTerritory(d / Vector3.Dot(d, _centre));
        }

        /// <summary>Slab-space position of a point east/north of the cell's centre.</summary>
        private Vector3 OnSlab(Plot plot, double east, double north)
        {
            var d = Direction(plot, east, north);
            return d / Vector3.Dot(d, _centre);
        }

        private static Vector3 Direction(Plot plot, double east, double north)
        {
            return (plot.Centre + plot.East * (float)east + plot.North * (float)north).normalized;
        }

        /// <summary>The climate shares at a point east/north of the cell's centre.</summary>
        private double[] BiomeAt(Plot plot, double east, double north)
        {
            var d = Direction(plot, east, north);
            var (lat, lon) = GeoMath.FromDirection(d.x, d.y, d.z);
            return _biomes.Weights(lat, lon);
        }

        /// <summary>Nature props under one holder: cones for climates without a tree model, models standing once loaded.</summary>
        private GameObject Props(string name, Plot plot, IEnumerable<Prop> props)
        {
            var root = Holder(name);
            foreach (var prop in props)
            {
                var position = OnSlab(plot, prop.East, prop.North);
                var rotation = _upright * Quaternion.Euler(0f, (float)prop.TurnDeg, 0f);
                if (prop.Entry == null)
                {
                    var tree = Part("Tree", root.transform, _cone ??= Cone(0.004f, 0.012f, 8), _leaves ??= Flat(Leaves));
                    tree.transform.localPosition = position;
                    tree.transform.localRotation = rotation;
                    tree.transform.localScale = Vector3.one * (float)prop.Scale;
                }
                else
                {
                    Stand(root, prop.Entry.Id, prop.Entry.Size, position, rotation, (float)prop.Scale);
                }
            }

            return root;
        }

        /// <summary>The fields of a settlement, each a flat mesh just above the slab (the dirt yard is not drawn: it read as a stain).</summary>
        private GameObject Ground(string id, IReadOnlyList<GeoPatch> patches)
        {
            var root = Holder("Ground " + id);
            foreach (var patch in patches.Where(p => p.Kind != GroundKind.Yard))
            {
                Part("Field", root.transform, PatchMesh(patch), PatchMaterials[(int)patch.Kind]);
            }

            return root;
        }

        private static Material[] PatchMaterials => _patchMaterials ??= PatchLooks.Select(look =>
        {
            var material = new Material(Shader.Find("Earth/GroundPatch"));
            var picture = Grounds[look.Picture];
            material.SetTexture("_MainTex", picture);
            material.SetColor("_Color", picture != null ? Color.white : look.Colour);
            return material;
        }).ToArray();

        /// <summary>
        /// A field as a rectangle; the yard as a disc of rings whose outer quarter fades out (vertex alpha), without the
        /// triangles that reach off the land the slab draws (a big town's yard must not hang over the sea). Pictures repeat
        /// once per house size. Slab space, lifted along the slab's up.
        /// </summary>
        private Mesh PatchMesh(GeoPatch patch)
        {
            const int rings = 8, sides = 32;
            var plane = new Tangent(patch.At);
            var local = new List<Vector2>();
            var alpha = new List<float>();
            var triangles = new List<int>();
            if (patch.Kind == GroundKind.Yard)
            {
                local.Add(Vector2.zero);
                alpha.Add(1f);
                for (var ring = 1; ring <= rings; ring++)
                {
                    var r = (float)ring / rings;
                    for (var i = 0; i < sides; i++)
                    {
                        var angle = 2f * Mathf.PI * i / sides;
                        local.Add(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (float)patch.HalfWidth * r);
                        alpha.Add(Mathf.Clamp01((1f - r) / 0.25f));
                    }
                }

                for (var i = 0; i < sides; i++)
                {
                    var next = (i + 1) % sides;
                    triangles.AddRange(new[] { 0, 1 + i, 1 + next });
                    for (var ring = 1; ring < rings; ring++)
                    {
                        var (inner, outer) = (1 + (ring - 1) * sides, 1 + ring * sides);
                        triangles.AddRange(new[] { inner + i, outer + i, outer + next, inner + i, outer + next, inner + next });
                    }
                }
            }
            else
            {
                foreach (var corner in VillageGround.Corners(patch))
                {
                    var (e, n) = plane.ToPlane(corner);
                    local.Add(new Vector2((float)e, (float)n));
                    alpha.Add(1f);
                }

                triangles.AddRange(new[] { 0, 1, 2, 0, 2, 3 });
            }

            var flat = local.Select(p => OnSlab(plane.ToGeo(p.x, p.y))).ToArray();
            var kept = new List<int>();
            for (var i = 0; i < triangles.Count; i += 3)
            {
                if (_onTerritory(flat[triangles[i]]) && _onTerritory(flat[triangles[i + 1]]) && _onTerritory(flat[triangles[i + 2]]))
                {
                    kept.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
                }
            }

            var lift = _centre * PatchLift;
            var mesh = new Mesh
            {
                name = "GroundPatch",
                vertices = flat.Select(v => v + lift).ToArray(),
                normals = local.Select(_ => _centre).ToArray(),
                uv = local.Select(p => p / (float)VillagePlan.HouseSize).ToArray(),
                colors = alpha.Select(a => new Color(1f, 1f, 1f, a)).ToArray(),
                triangles = kept.ToArray(),
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// All roads as dirt strips: along each line four points across, ±half width (opaque) and ±1.4 half width (faded),
        /// a cross section at least every house; pieces reaching off the land the slab draws are left out. Slab space,
        /// just above the yards.
        /// </summary>
        private Mesh RoadMesh(IReadOnlyList<Road> roads)
        {
            var east = Vector3.Cross(RegionSlab.North(_centre), _centre).normalized;
            var north = RegionSlab.North(_centre);
            var vertices = new List<Vector3>();
            var alpha = new List<float>();
            var triangles = new List<int>();
            var lift = _centre * (2 * PatchLift);
            foreach (var road in roads)
            {
                var half = (float)RoadNet.HalfWidth(road.Kind);
                var line = new List<Vector3> { OnSlab(road.Points[0]) };
                foreach (var point in road.Points.Skip(1))
                {
                    var (from, to) = (line[line.Count - 1], OnSlab(point));
                    var pieces = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / (float)VillagePlan.HouseSize));
                    for (var k = 1; k <= pieces; k++)
                    {
                        line.Add(Vector3.Lerp(from, to, (float)k / pieces));
                    }
                }

                var first = vertices.Count;
                for (var i = 0; i < line.Count; i++)
                {
                    var along = Vector3.ProjectOnPlane(line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)], _centre).normalized;
                    var side = Vector3.Cross(_centre, along).normalized;
                    foreach (var (offset, a) in new[] { (-1.4f, 0f), (-1f, 1f), (1f, 1f), (1.4f, 0f) })
                    {
                        vertices.Add(line[i] + side * (half * offset));
                        alpha.Add(a);
                    }
                }

                for (var i = 0; i + 1 < line.Count; i++)
                {
                    for (var s = 0; s < 3; s++)
                    {
                        var (a, b, c, d) = (first + 4 * i + s, first + 4 * i + s + 1, first + 4 * (i + 1) + s, first + 4 * (i + 1) + s + 1);
                        if (_onTerritory(vertices[a]) && _onTerritory(vertices[b]) && _onTerritory(vertices[c]) && _onTerritory(vertices[d]))
                        {
                            triangles.AddRange(new[] { a, c, d, a, d, b });
                        }
                    }
                }
            }

            var mesh = new Mesh
            {
                name = "Roads",
                indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16,
                vertices = vertices.Select(v => v + lift).ToArray(),
                normals = vertices.Select(_ => _centre).ToArray(),
                uv = vertices.Select(v => new Vector2(Vector3.Dot(v, east), Vector3.Dot(v, north)) / (float)VillagePlan.HouseSize).ToArray(),
                colors = alpha.Select(a => new Color(1f, 1f, 1f, a)).ToArray(),
                triangles = triangles.ToArray(),
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Destroys a ground holder and its patch meshes (built per settlement, not shared).</summary>
        private static void KillGround(GameObject ground)
        {
            if (ground == null)
            {
                return;
            }

            foreach (var filter in ground.GetComponentsInChildren<MeshFilter>(true))
            {
                Kill(filter.sharedMesh);
            }

            Kill(ground);
        }

        /// <summary>A building model in its holder once loaded, unless the holder has gone or moved on to another model by then.</summary>
        private async void Stand(string id, GameObject holder, string modelId)
        {
            _pending++;
            var template = await _loader.Template(modelId, _entries[modelId].Size);
            _pending--;
            if (template == null || holder == null || !_standing.TryGetValue(id, out var now) || now.Holder != holder || now.ModelId != modelId)
            {
                return;
            }

            _loader.Spawn(template, holder.transform);
        }

        private async void Stand(GameObject root, string id, double size, Vector3 position, Quaternion rotation, float scale)
        {
            _pending++;
            var template = await _loader.Template(id, size);
            _pending--;
            if (template == null || root == null)
            {
                return;
            }

            var building = _loader.Spawn(template, root.transform);
            building.transform.localPosition = position;
            building.transform.localRotation = rotation;
            building.transform.localScale = Vector3.one * scale;
        }

        private GameObject Holder(string name)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(_slab.transform, false);
            return holder;
        }

        private static void Kill(UnityEngine.Object thing)
        {
            if (thing == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(thing);
            }
            else
            {
                DestroyImmediate(thing);
            }
        }

        private static GameObject Part(string name, Transform parent, Mesh mesh, params Material[] materials)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return part;
        }

        private static Material Flat(Color colour)
        {
            var material = new Material(Shader.Find("Earth/Flat"));
            material.SetColor("_Color", colour);
            return material;
        }

        /// <summary>A cone standing on its base centre, pointing up +Y.</summary>
        private static Mesh Cone(float radius, float height, int sides)
        {
            var vertices = new Vector3[sides * 3];
            var triangles = new int[sides * 3];
            for (var i = 0; i < sides; i++)
            {
                var a = 2f * Mathf.PI * i / sides;
                var b = 2f * Mathf.PI * (i + 1) / sides;
                vertices[i * 3] = new Vector3(Mathf.Cos(b) * radius, 0f, Mathf.Sin(b) * radius);
                vertices[i * 3 + 1] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                vertices[i * 3 + 2] = new Vector3(0f, height, 0f);
                triangles[i * 3] = i * 3;
                triangles[i * 3 + 1] = i * 3 + 1;
                triangles[i * 3 + 2] = i * 3 + 2;
            }

            var mesh = new Mesh { name = "Cone", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
