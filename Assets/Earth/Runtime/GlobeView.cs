using Earth.Contracts.Render;
using Earth.Core.Wars;
using Earth.Geo;
using Earth.Stage;
using UnityEngine;

namespace Earth.Unity
{
    /// <summary>The globe: one sphere whose shader colours each pixel from the cell id map and the cell palette.</summary>
    public sealed class GlobeView : MonoBehaviour
    {
        private const int LonSegments = 96;
        private const int LatSegments = 48;

        private const float AtmosphereScale = 1.14f;
        private const float StarsScale = 60f;

        private long? _appliedSeq;
        private Material _material;
        private CivPalette _civColours;
        private string[] _owners;
        private string _selectedCiv;

        /// <summary>Palette alpha of the regions of the selected country; the shader outlines them.</summary>
        private const byte SelectedAlpha = 100;

        /// <summary>The globe material; the region slab top is drawn with it so it looks like the globe under it.</summary>
        public Material Material => _material;

        /// <summary>(cells + 1) x 1. Pixel 0 = ocean, pixel k = Cells[k - 1].</summary>
        public Texture2D Palette { get; private set; }

        /// <param name="biomes">The climate shares the shader colours the land with.</param>
        /// <param name="adjacency">Cell neighbours, so neighbouring countries get different colours; null = colours from the id hash.</param>
        public void Build(CellMap cells, BiomeMap biomes, WorldAdjacency adjacency = null)
        {
            _civColours = new CivPalette(adjacency);
            _owners = new string[cells.Cells.Count];
            var idMap = new Texture2D(cells.Width, cells.Height, TextureFormat.R16, false, true)
            {
                filterMode = FilterMode.Point,
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
            };
            idMap.SetPixelData(cells.Ids, 0);
            idMap.Apply(false, true);

            var landMask = new Texture2D(cells.Width, cells.Height, TextureFormat.RG16, false, true)
            {
                filterMode = FilterMode.Bilinear,
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
            };
            landMask.SetPixelData(CoastMask.Build(cells.Ids, cells.Width, cells.Height, EarthData.LoadKeepIslandPixels(cells.Width, cells.Height)), 0);
            landMask.Apply(false, true);

            Palette = new Texture2D(cells.Cells.Count + 1, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var colours = new Color32[cells.Cells.Count + 1];
            colours[0] = CivColors.Ocean;
            for (var k = 1; k < colours.Length; k++)
            {
                colours[k] = CivColors.Unowned;
            }

            Palette.SetPixels32(colours);
            Palette.Apply();

            var material = new Material(Shader.Find("Earth/Globe"));
            material.SetTexture("_IdMap", idMap);
            material.SetTexture("_Palette", Palette);
            material.SetTexture("_LandMask", landMask);
            material.SetColor("_Unowned", CivColors.Unowned);
            var (biomeA, biomeB) = BiomeTextures(biomes);
            material.SetTexture("_BiomeA", biomeA);
            material.SetTexture("_BiomeB", biomeB);
            _material = material;

            gameObject.AddComponent<MeshFilter>().sharedMesh = Sphere();
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;

            AddShell("Atmosphere", "Earth/Atmosphere", AtmosphereScale);
            AddShell("Stars", "Earth/Stars", StarsScale);
        }

        /// <summary>The climate shares as two linear RGBA textures: A = bytes 0..3 (Forest, Grass, Savanna, Steppe), B = bytes 4..7 (Desert, Tundra, Ice, 0).</summary>
        public static (Texture2D A, Texture2D B) BiomeTextures(BiomeMap map)
        {
            Texture2D Half(int from)
            {
                var bytes = new byte[map.Width * map.Height * 4];
                for (int i = 0, j = from; i < bytes.Length; i += 4, j += BiomeMap.Stride)
                {
                    bytes[i] = map.Pixels[j];
                    bytes[i + 1] = map.Pixels[j + 1];
                    bytes[i + 2] = map.Pixels[j + 2];
                    bytes[i + 3] = map.Pixels[j + 3];
                }

                var texture = new Texture2D(map.Width, map.Height, TextureFormat.RGBA32, false, true)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapModeU = TextureWrapMode.Repeat,
                    wrapModeV = TextureWrapMode.Clamp,
                };
                texture.SetPixelData(bytes, 0);
                texture.Apply(false);
                return texture;
            }

            return (Half(0), Half(4));
        }

        /// <summary>The colour a country is painted with (it must already own a region).</summary>
        public Color32 ColourOf(string civId)
        {
            return _civColours.Known(civId);
        }

        /// <summary>Outlines this country in gold; null = nothing selected.</summary>
        public void Highlight(string civId)
        {
            _selectedCiv = civId;
            for (var i = 0; i < _owners.Length; i++)
            {
                Paint(i);
            }

            Palette.Apply();
        }

        private void Paint(int region)
        {
            var owner = _owners[region];
            Color32 colour = owner == null ? CivColors.Unowned : _civColours.Known(owner);
            if (owner != null && owner == _selectedCiv)
            {
                colour.a = SelectedAlpha;
            }

            Palette.SetPixel(region + 1, 0, colour);
        }

        /// <summary>A bigger sphere around the globe (atmosphere glow, star sky), drawn from the inside.</summary>
        private void AddShell(string shellName, string shaderName, float scale)
        {
            var shell = new GameObject(shellName);
            shell.transform.SetParent(transform, false);
            shell.transform.localScale = Vector3.one * scale;
            shell.AddComponent<MeshFilter>().sharedMesh = GetComponent<MeshFilter>().sharedMesh;
            shell.AddComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find(shaderName));
        }

        /// <summary>
        /// Paints the owner colours. Region i of the snapshot is palette pixel i + 1. Only regions changed since the
        /// last applied snapshot are painted; the first snapshot, or one whose Seq went back (load, time machine),
        /// paints everything.
        /// </summary>
        public void Apply(IRenderView view)
        {
            var all = _appliedSeq == null || view.Seq < _appliedSeq;
            var regions = view.World.Regions;
            var painted = false;
            for (var i = 0; i < regions.Count; i++)
            {
                var region = regions[i];
                if (!all && region.ChangedSeq <= _appliedSeq)
                {
                    continue;
                }

                if (region.OwnerCivId != null)
                {
                    _civColours.For(region.OwnerCivId, view);
                }

                _owners[i] = region.OwnerCivId;
                Paint(i);
                painted = true;
            }

            if (painted)
            {
                Palette.Apply();
            }

            _appliedSeq = view.Seq;
        }

        /// <summary>Radius 1, vertices on the GeoMath directions.</summary>
        private static Mesh Sphere()
        {
            var vertices = new Vector3[(LonSegments + 1) * (LatSegments + 1)];
            for (var j = 0; j <= LatSegments; j++)
            {
                for (var i = 0; i <= LonSegments; i++)
                {
                    vertices[j * (LonSegments + 1) + i] = GlobePicker.LocalDirection(90.0 - 180.0 * j / LatSegments, -180.0 + 360.0 * i / LonSegments);
                }
            }

            var triangles = new int[LonSegments * LatSegments * 6];
            var t = 0;
            for (var j = 0; j < LatSegments; j++)
            {
                for (var i = 0; i < LonSegments; i++)
                {
                    var topLeft = j * (LonSegments + 1) + i;
                    var bottomLeft = topLeft + LonSegments + 1;
                    triangles[t++] = topLeft;
                    triangles[t++] = topLeft + 1;
                    triangles[t++] = bottomLeft;
                    triangles[t++] = topLeft + 1;
                    triangles[t++] = bottomLeft + 1;
                    triangles[t++] = bottomLeft;
                }
            }

            var mesh = new Mesh { name = "Globe", vertices = vertices, triangles = triangles, normals = vertices };
            mesh.SetUVs(0, vertices);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
