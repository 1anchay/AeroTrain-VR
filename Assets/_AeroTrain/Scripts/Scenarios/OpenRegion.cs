
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Rng = System.Random;

namespace AeroTrain
{
    internal sealed partial class OpenRegion : IDisposable
    {
        internal const string Art = "OpenRegion/";
        internal static readonly FlightWorld.Start[] Starts =
        {
            new("training", "Тренировочный перрон", new(-3.45f, 0, -3.35f), 0),
            new("industrial", "Промышленная эстакада", new(221, 0, 105), 0),
            new("town", "Заречный квартал", new(-157, 0, 154), 80),
            new("farm", "Фермерская площадка", new(-195, 0, -155), 90),
            new("river", "Лесной берег", new(121, 0, 174), 42)
        };

        sealed class Sector
        {
            public Vector2 Minimum;
            public Transform Details;
            public bool Desired;
        }

        readonly Transform root, focus;
        const int DetailSize = 50;
        readonly List<Sector> sectors = new();
        readonly List<Sector> pending = new();
        readonly Dictionary<Vector2Int, Transform> detailCells = new();
        int nextPending;
        static readonly Unity.Profiling.ProfilerMarker ToggleDetails = new("AeroTrain.Region.Decor.Activate");
        readonly List<Object> owned = new();
        readonly Dictionary<string, GameObject> prefabs = new();
        readonly int quality, weather;
        readonly int worldSize;
        Material ground, asphalt, concrete, water, paint;
        const int HabitatSize = 1024;
        byte[] canopy = new byte[HabitatSize * HabitatSize];
        readonly OpenRegionWildlife wildlife;
        float refresh;
        public int ActiveSectors { get; private set; }
        public int ChangedDetailCells { get; private set; }
        public static GameObject CreateLightingGeometry(Transform anchor) =>
            new OpenRegion(anchor, anchor, 0, 0).root.gameObject;

        public OpenRegion(Transform parent, Transform focus, int quality, int weather, int size = OpenRegionLayout.Size)
        {
            if (size is not (1000 or 2000)) throw new ArgumentOutOfRangeException(nameof(size));
            worldSize = size;
            this.focus = focus;
            this.quality = quality;
            this.weather = weather;
            root = new GameObject("AeroTrain Open Region").transform;
            root.SetParent(parent, false);

            ground = MaterialCopy(Resources.Load<Material>(Art + "Ground"));
            asphalt = MaterialCopy(Resources.Load<Material>("Visual14/asphalt_track"));
            concrete = MaterialCopy(Resources.Load<Material>("Visual14/concrete_floor_02"));
            water = MaterialCopy(Resources.Load<Material>(Art + "River"));
            var wet = weather == 4 ? .88f : weather == 2 ? .27f : .07f;
            ground.SetFloat("_Wet", wet);
            var shingle = Resources.Load<Material>(Art + "rocky_trail");
            ground.SetTexture("_Shingle", shingle.GetTexture("_BaseMap"));
            ground.SetTexture("_ShingleNormal", shingle.GetTexture("_BumpMap"));
            water.SetFloat("_ScreenReflection", quality is 2 or 3 ? 1 : 0);
            water.SetFloat("_Wet", weather == 4 ? 1 : 0);
            // Lift the dark scanned aggregate into the same exposure range as the apron.
            asphalt.SetColor("_BaseColor", new Color(1.75f, 1.83f, 1.90f));
            asphalt.SetFloat("_Smoothness", .48f);
            if (weather == 4)
            {
                asphalt.SetColor("_BaseColor", new Color(1.23f, 1.30f, 1.37f));
                asphalt.SetFloat("_Smoothness", .86f);
                concrete.SetColor("_BaseColor", new Color(.69f, .71f, .73f));
            }
            paint = MaterialCopy(concrete);
            paint.SetColor("_BaseColor", new Color(.98f, .93f, .77f));

            if (quality > 0)
            {
                wildlife = root.gameObject.AddComponent<OpenRegionWildlife>();
                wildlife.SetViewer(focus, new Vector3(69, 45, 196));
            }
            BuildLand();
            BuildRoads();
            BuildWater();
            BuildSettlements();
            DressValley();
            BakeCanopy();
            RenderOutdoorProbes();
            Physics.SyncTransforms();
            Tick(true);
        }

        Material MaterialCopy(Material source)
        {
            if (source == null) throw new InvalidOperationException("Missing Open Region material");
            var copy = new Material(source);
            owned.Add(copy);
            return copy;
        }

        public bool ContainsFlightSpace(Vector3 point)
        {
            float limit = OpenRegionLayout.SectorSize;
            float min = OpenRegionLayout.Minimum - limit;
            float max = OpenRegionLayout.Minimum + worldSize + limit;
            return point.x >= min && point.x <= max && point.z >= min && point.z <= max;
        }

        public void Tick(bool force = false, Vector3? view = null)
        {
            ChangedDetailCells = 0;
            if (force || Time.unscaledTime >= refresh)
            {
                refresh = Time.unscaledTime + .22f;
                Vector3 position = view ?? focus.position;
                var at = new Vector2(position.x, position.z);
                float near = quality switch { 0 => 72, 3 => 152, 4 => 86, _ => 106 };
                pending.Clear();
                nextPending = 0;
                foreach (var sector in sectors)
                {
                    Vector2 closest = Vector2.Max(sector.Minimum, Vector2.Min(at, sector.Minimum + Vector2.one * DetailSize));
                    bool active = sector.Details.gameObject.activeSelf;
                    float reach = active ? near + 31 : near;
                    sector.Desired = (at - closest).sqrMagnitude <= reach * reach;
                    if (sector.Desired != active) pending.Add(sector);
                }
            }

            // Batch work over frames so crossing a tile edge cannot enable a whole sector at once.
            int budget = force ? pending.Count : 2;
            if (nextPending >= pending.Count) return;
            using (ToggleDetails.Auto())
                while (nextPending < pending.Count && budget-- > 0)
                {
                    var sector = pending[nextPending++];
                    sector.Details.gameObject.SetActive(sector.Desired);
                    ActiveSectors += sector.Desired ? 1 : -1;
                    ChangedDetailCells++;
                }
        }

        void BuildLand()
        {
            int tileSize = OpenRegionLayout.SectorSize, min = OpenRegionLayout.Minimum;
            int edge = min + worldSize;
            // Sample shared heights once per tile, including a one-sample halo for seam normals.
            int stride = OpenRegionLayout.Samples + 3;
            var heights = new float[stride * stride];
            for (int z = min - tileSize; z < edge + tileSize; z += tileSize)
            for (int x = min - tileSize; x < edge + tileSize; x += tileSize)
            {
                bool playable = x >= min && x < edge && z >= min && z < edge;
                int resolution = playable ? OpenRegionLayout.Samples : 32;
                float step = tileSize / (float)resolution;
                for (int row = -1; row <= resolution + 1; row++)
                for (int column = -1; column <= resolution + 1; column++)
                    heights[(row + 1) * stride + column + 1] = OpenRegionLayout.Elevation(x + column * step, z + row * step);
                var vertices = new Vector3[(resolution + 1) * (resolution + 1)];
                var normals = new Vector3[vertices.Length];
                var colors = new Color[vertices.Length];
                var triangles = new int[resolution * resolution * 6];
                for (int j = 0; j <= resolution; j++)
                for (int i = 0; i <= resolution; i++)
                {
                    float wx = x + i * (tileSize / (float)resolution), wz = z + j * (tileSize / (float)resolution);
                    int v = j * (resolution + 1) + i;
                    int sample = (j + 1) * stride + i + 1;
                    float y = heights[sample];
                    vertices[v] = new Vector3(wx, y, wz);
                    normals[v] = new Vector3(heights[sample - 1] - heights[sample + 1], 2 * step,
                        heights[sample - stride] - heights[sample + stride]).normalized;
                    float bank = 1 - Mathf.SmoothStep(0, 1, (Mathf.Abs(wx - OpenRegionLayout.River(wz)) - OpenRegionLayout.HalfRiver(wz)) / 6.5f);
                    float crop = 1 - OpenRegionLayout.Weight(new Vector2(wx, wz), new Vector2(-255, -152), 42, 69);
                    colors[v] = new Color(bank, crop, 0);
                    if (i < resolution && j < resolution)
                        Quad(triangles, (j * resolution + i) * 6, v, v + 1, v + resolution + 1, v + resolution + 2);
                }

                Geometry(playable ? $"Рельеф {x}, {z}" : "Дальний холм", vertices, triangles, ground, true, normals: normals, colors: colors);
                BuildVegetation(x, z, playable);
            }
        }

        static void Quad(int[] indices, int at, int a, int b, int c, int d)
        {
            indices[at] = a; indices[at + 1] = c; indices[at + 2] = b;
            indices[at + 3] = b; indices[at + 4] = c; indices[at + 5] = d;
        }

        GameObject Geometry(string name, Vector3[] vertices, int[] triangles, Material material, bool solid,
            Vector2[] uv = null, Vector3[] normals = null, Color[] colors = null)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            if (uv != null) mesh.uv = uv;
            if (normals != null) mesh.normals = normals;
            else mesh.RecalculateNormals();
            if (colors != null) mesh.colors = colors;
            if (uv != null) mesh.RecalculateTangents();
            owned.Add(mesh);
            var item = new GameObject(name);
            item.transform.SetParent(root, false);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (solid) item.AddComponent<MeshCollider>().sharedMesh = mesh;
            return item;
        }

        GameObject Place(string id, Vector2 point, float yaw = 0, float scale = 1, Transform container = null, float? y = null)
        {
            if (!prefabs.TryGetValue(id, out var prefab))
            {
                string key = id.StartsWith("Polish/", StringComparison.Ordinal) || !id.Contains("/") ? Art + id : id;
                prefabs.Add(id, prefab = Resources.Load<GameObject>(key));
            }
            if (prefab == null) return null;
            var position = new Vector3(point.x, y ?? OpenRegionLayout.Elevation(point.x, point.y), point.y);
            var item = Object.Instantiate(prefab, position, Quaternion.Euler(0, yaw, 0), container != null ? container : root);
            item.name = prefab.name;
            item.transform.localScale *= scale;
            if (canopy != null)
            {
                float radius = id switch
                {
                    "WorldKit/tree" => 5.8f, "tree_small_02" => 2.2f,
                    "Polish/fir_sapling" or "Polish/fir_sapling_medium" => 3.4f,
                    "Visual14/namaqualand_boulder_05" or "Polish/shrub_02" => 1.65f,
                    _ => 0
                };
                if (radius > 0) StampCanopy(point, radius * scale);
            }
            return item;
        }

        // The compact footprint map drives contact darkening and leaf litter even
        // outside the real-time shadow cascades. It never changes the collision mesh.
        void StampCanopy(Vector2 position, float radius)
        {
            float toPixels = HabitatSize / (float)worldSize;
            Vector2 center = (position - Vector2.one * OpenRegionLayout.Minimum) * toPixels - Vector2.one * .5f;
            float r = radius * toPixels;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(center.x - r)), x1 = Mathf.Min(HabitatSize - 1, Mathf.CeilToInt(center.x + r));
            int z0 = Mathf.Max(0, Mathf.FloorToInt(center.y - r)), z1 = Mathf.Min(HabitatSize - 1, Mathf.CeilToInt(center.y + r));
            float scale = 1 / (r * r);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x - center.x, dz = z - center.y;
                float weight = Mathf.Max(0, 1 - (dx * dx + dz * dz) * scale);
                int index = z * HabitatSize + x;
                canopy[index] = (byte)Mathf.Max(canopy[index], Mathf.RoundToInt(255 * weight * weight));
            }
        }

        void BakeCanopy()
        {
            var texture = new Texture2D(HabitatSize, HabitatSize, TextureFormat.R8, true, true)
            {
                name = "Покров леса", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
            };
            texture.SetPixelData(canopy, 0);
            texture.Apply(true, true);
            owned.Add(texture);
            ground.SetTexture("_Canopy", texture);
            ground.SetFloat("_HabitatSpan", worldSize);
            canopy = null;
        }

        void BuildVegetation(int x, int z, bool playable)
        {
            var rng = new Rng(unchecked(x * 33013 + z * 13007 + 1401));
            const int size = OpenRegionLayout.SectorSize;
            int treeAttempts = playable ? 172 : 46;
            for (int i = 0; i < treeAttempts; i++)
            {
                var point = new Vector2(x + Range(rng, 1, size-1), z + Range(rng, 1, size-1));
                if (!AllowsPlants(point, 11) || Mathf.PerlinNoise(point.x / 47 + 20, point.y / 63 + 13) < .41f) continue;
                string species = i % 4 == 0 ? "Polish/fir_sapling_medium" : "WorldKit/tree";
                Place(species, point, Range(rng, 0, 360), Range(rng, .87f, 1.65f));
            }
            if (!playable) return;
            BuildForestGrove(x, z, rng);
            var grove = new Vector2(32, 235);
            if (Vector2.Distance(new Vector2(x, z) + Vector2.one * (size * .5f), grove) < 225)
            {
                for (int i = 0; i < (quality == 0 ? 52 : 108); i++)
                {
                    var p = new Vector2(x + Range(rng, 3, size - 3), z + Range(rng, 3, size - 3));
                    if (Vector2.Distance(p, grove) > 125 || !AllowsPlants(p, 9.5f)) continue;
                    Place("tree_small_02", p, Range(rng, 0, 360), Range(rng, .76f, 1.3f));
                }
            }
            string[] shrubs = { "Polish/shrub_02", "Polish/grass_medium_01", "Polish/nettle_plant", "fern_02", "dead_tree_trunk", "tree_stump_01", "Visual14/dandelion_01", "Visual14/namaqualand_boulder_05" };
            for (int i = 0; i < (quality == 0 ? 55 : 118); i++)
            {
                var patch = new Vector2(x + Range(rng, 6, size - 6), z + Range(rng, 6, size - 6));
                for (int p = 0; p < (quality == 3 ? 5 : 3); p++)
                {
                    var point = patch + new Vector2(Range(rng, -5, 5), Range(rng, -5, 5));
                    if (!AllowsPlants(point, 4.8f)) continue;
                    float height = OpenRegionLayout.Elevation(point.x, point.y);
                    if (Mathf.Abs(height - OpenRegionLayout.Elevation(point.x + 1, point.y + 1)) > .83f) continue;
                    int type = p == 0 ? rng.Next(shrubs.Length) : rng.NextDouble() > .38 ? 3 : 1;
                    var plant = Place(shrubs[type], point, Range(rng, 0, 360), Range(rng, .45f, 1.3f), DetailCell(point), height);
                    if (p == 0 && type is 1 or 3 && plant != null) wildlife?.AddPlant(plant.transform, i * .79f);
                }
            }
        }

        static bool OutsideRiverLaunch(Vector2 p)
        {
            Vector3 launch = Starts[4].Position;
            return (p - new Vector2(launch.x, launch.z)).sqrMagnitude > 7 * 7;
        }

        static bool AllowsPlants(Vector2 p, float roadClearance) =>
            OutsideRiverLaunch(p) &&
            OpenRegionLayout.Weight(p, new Vector2(0, 20), 73, 100) > .87f &&
            OpenRegionLayout.Weight(p, OpenRegionLayout.Yard, 65, 75) > .87f &&
            OpenRegionLayout.Weight(p, OpenRegionLayout.Town, 68, 80) > .87f &&
            OpenRegionLayout.Weight(p, OpenRegionLayout.Farm, 67, 82) > .87f &&
            Mathf.Abs(p.x - OpenRegionLayout.River(p.y)) > OpenRegionLayout.HalfRiver(p.y) + 2.5f &&
            OpenRegionLayout.RoadDistance(p) > roadClearance;

        static float Range(Rng rng, float from, float to) => Mathf.Lerp(from, to, (float)rng.NextDouble());

        public void Dispose()
        {
            if (root != null) Object.Destroy(root.gameObject);
            foreach (var asset in owned) Object.Destroy(asset);
        }
    }
}
