using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Earth.Stage;
using GLTFast;
using UnityEngine;

namespace Earth.Unity
{
    /// <summary>
    /// Reads building GLBs (StreamingAssets/buildings/&lt;id&gt;.glb, glTFast) while a region is shown and drops them all on
    /// <see cref="Clear"/>. Each id is read once into a hidden template whose bottom centre is at its origin and whose
    /// longest horizontal side is the manifest size × <see cref="VillagePlan.HouseSize"/>; buildings are copies of it.
    /// The only file that changes when loading moves to Addressables.
    /// </summary>
    public sealed class BuildingLoader : MonoBehaviour
    {
        public static string Dir = Path.Combine(Application.streamingAssetsPath, "buildings");

        private readonly Dictionary<string, Task<GameObject>> _templates = new Dictionary<string, Task<GameObject>>();
        private readonly List<GltfImport> _imports = new List<GltfImport>();
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private Transform _hidden;
        private int _generation;

        /// <summary>The building's template (null if its file is missing, after one warning).</summary>
        public Task<GameObject> Template(BuildingEntry entry) => Template(entry.Id, entry.Size);

        /// <summary>The template of any model in the buildings folder (buildings and nature props) by id and size (house = 1).</summary>
        public Task<GameObject> Template(string id, double size)
        {
            if (!_templates.TryGetValue(id, out var task))
            {
                task = Load(id, size);
                _templates[id] = task;
            }

            return task;
        }

        public GameObject Spawn(GameObject template, Transform parent)
        {
            var copy = Instantiate(template, parent, false);
            copy.SetActive(true);
            _spawned.Add(copy);
            return copy;
        }

        /// <summary>Destroys every template and copy and frees the imports; loads still running are thrown away when they end.</summary>
        public void Clear()
        {
            _generation++;
            foreach (var copy in _spawned)
            {
                Kill(copy);
            }

            if (_hidden != null)
            {
                Kill(_hidden.gameObject);
            }

            foreach (var import in _imports)
            {
                import.Dispose();
            }

            _spawned.Clear();
            _imports.Clear();
            _templates.Clear();
            _hidden = null;
        }

        private async Task<GameObject> Load(string id, double size)
        {
            var path = Path.Combine(Dir, id + ".glb");
            if (!File.Exists(path))
            {
                Debug.LogWarning("건물 파일 없음: " + path);
                return null;
            }

            var generation = _generation;
            // In play mode glTFast spreads the work over frames (its default agent); the editor has no frames to spread over.
            var import = new GltfImport(deferAgent: Application.isPlaying ? null : new UninterruptedDeferAgent());
            var loaded = await import.LoadFile(path);
            if (generation != _generation || !loaded)
            {
                import.Dispose();
                return null;
            }

            if (_hidden == null)
            {
                _hidden = new GameObject("Templates").transform;
                _hidden.SetParent(transform, false);
                _hidden.gameObject.SetActive(false);
            }

            var template = new GameObject(id);
            template.transform.SetParent(_hidden, false);
            var model = new GameObject("Model").transform;
            model.SetParent(template.transform, false);
            await import.InstantiateMainSceneAsync(model);
            if (generation != _generation)
            {
                Kill(template);
                import.Dispose();
                return null;
            }

            _imports.Add(import);
            Fit(template.transform, model, (float)(size * VillagePlan.HouseSize));
            return template;
        }

        /// <summary>Puts the model's bottom centre at the template origin and scales its longest horizontal side to `width`.</summary>
        private static void Fit(Transform template, Transform model, float width)
        {
            var bounds = new Bounds();
            var first = true;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var b = filter.sharedMesh.bounds;
                var toTemplate = template.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (var corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                    var p = toTemplate.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, sign));
                    if (first)
                    {
                        bounds = new Bounds(p, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(p);
                    }
                }
            }

            var scale = width / Mathf.Max(bounds.size.x, bounds.size.z);
            model.localPosition = -new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            model.localScale = Vector3.one * scale;
        }

        private static void Kill(GameObject thing)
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
    }
}
