using System;
using System.Collections.Generic;
using UnityEngine;

namespace AeroTrain
{
    public enum FlightSite { Training, Industrial, Urban, Natural, OpenRegion }
    public enum FlightSurface { Concrete, Metal, Asphalt, Soil, Grass, Wood, Rubber, Water }

    public sealed class FlightWorld : IDisposable
    {
        public sealed class Site
        {
            public readonly string Name, Environment, Scene, Description;
            public Site(string name, string environment, string scene, string description)
            { Name = name; Environment = environment; Scene = scene; Description = description; }
        }

        public readonly struct Start
        {
            public readonly string Id, Name;
            public readonly Vector3 Position;
            public readonly float Heading;
            public Start(string id, string name, Vector3 position, float heading)
            { Id = id; Name = name; Position = position; Heading = heading; }
        }
        public static readonly Site[] Sites =
        {
            new("Расширенный полигон", "Учебная площадка", "TrainingGround", "Кольца, створы, тоннель и точная посадка."),
            new("Логистический комплекс", "Промышленная площадка", "IndustrialLogistics", "Контейнерный коридор, открытый ангар и погрузочный двор."),
            new("Городской район · прототип", "Гражданская застройка", "TrainingGround", "Вымышленные дворы, улица и жилые здания."),
            new("Природный рельеф · прототип", "Сельская местность", "TrainingGround", "Склоны, деревья, посадочные площадки и водная зона."),
            new("AeroTrain Open Region", "1 км² · пять стартов", "TrainingGround", "Полигон, ангары, город, лес, река и ферма на одной карте.")
        };

        public readonly struct Point
        {
            public readonly string Id, Kind;
            public readonly Vector3 Position;
            public Point(string id, Vector3 position, string kind)
            { Id = id; Position = position; Kind = kind; }
        }
        readonly List<Point> points = new();
        public IReadOnlyList<Point> Points => points;
        readonly Transform root;
        readonly Dictionary<FlightSurface, PhysicsMaterial> contacts = new();
        readonly Dictionary<string, GameObject> sources = new(StringComparer.Ordinal);
        readonly List<Mesh> generated = new();
        readonly List<Material> owned = new();
        readonly Material metal, signal, rubber, paint, concrete;
        Material earth;

        public static Start[] Starts(FlightSite site) => site switch
        {
            FlightSite.Training => new[] { new Start("apron", "Центральный перрон", new(-3.45f, 0, -3.35f), 0),
                new Start("course", "Старт полосы", new(27, 0, 8), 0), new Start("precision", "Точная посадка", new(30, 0, 38), 65) },
            FlightSite.Industrial => new[] { new Start("loading", "Операторская", new(-3.45f, 0, -3.35f), 0),
                new Start("corridor", "Контейнерный двор", new(23, 0, 4), 0), new Start("interior", "Перед открытым ангаром", new(34, 0, 29), 0) },
            FlightSite.OpenRegion => OpenRegion.Starts,
            FlightSite.Urban => new[] { new Start("square", "Въезд в квартал", new(107, 0, -11), 0) },
            _ => new[] { new Start("ridge", "Долина", new(111, 0, -11), 0), new Start("field", "Лесная поляна", new(145, 0, 11), 0) }
        };

        public FlightWorld(Transform parent, FlightSite site)
        {
            root = new GameObject("Phase 13 · " + Sites[(int)site].Name).transform;
            root.SetParent(parent, false);
            var railSource = Source("rail");
            metal = railSource != null ? railSource.GetComponentInChildren<MeshRenderer>().sharedMaterial : Tone("Сталь", new Color(.32f, .40f, .43f), .68f);
            signal = Tone("Янтарная маркировка", new Color(.86f, .43f, .07f), .25f);
            rubber = Tone("Резиновая кромка", new Color(.13f, .18f, .19f), .13f);
            paint = Tone("Посадочная разметка", new Color(.87f, .79f, .58f), .42f);
            var slab = GameObject.Find(site == FlightSite.Industrial ? "Погрузочный перрон" : "Бетонная площадка у ангара");
            concrete = slab != null ? slab.GetComponent<MeshRenderer>().sharedMaterial : Tone("Бетон", new Color(.37f, .37f, .35f), .34f);
            foreach (var groundName in new[] { "Луг", "Подъездная дорога", "Учебный перрон", "Бетонная площадка у ангара",
                "Основание комплекса", "Подъезд и двор погрузки", "Погрузочный перрон" })
            {
                var surface = GameObject.Find(groundName);
                if (surface == null) continue;
                var collider = surface.GetComponent<Collider>();
                if (collider == null && surface.TryGetComponent(out MeshFilter floor))
                {
                    var meshCollider = surface.AddComponent<MeshCollider>();
                    meshCollider.sharedMesh = floor.sharedMesh;
                    collider = meshCollider;
                }
                if (collider == null) continue;
                collider.sharedMaterial = Contact(groundName is "Луг" or "Основание комплекса" ? FlightSurface.Grass :
                    groundName.Contains("перрон", StringComparison.OrdinalIgnoreCase) ? FlightSurface.Concrete : FlightSurface.Asphalt);
            }
            if (site == FlightSite.Training) BuildTraining();
            else if (site == FlightSite.Industrial) BuildIndustrial();
            else BuildPrototype(site == FlightSite.Urban);
            Physics.SyncTransforms();
        }

        void BuildTraining()
        {
            foreach (LODGroup plant in UnityEngine.Object.FindObjectsByType<LODGroup>())
            {
                Vector3 at = plant.transform.position;
                if (at.x > 24 && at.x < 33 && at.z > 12 && at.z < 39 &&
                    (plant.name.StartsWith("Дуб", StringComparison.Ordinal) || plant.name.StartsWith("Куст", StringComparison.Ordinal)))
                    plant.gameObject.SetActive(false);
            }
            Physics.SyncTransforms();
            Pad("course", new Vector3(27, 0, 8), 2.5f);
            Ring("north-ring", new Vector3(27, 2.5f, 15), 1.9f, .38f, false);
            Ring("raised-ring", new Vector3(29, 4, 22), 1.55f, .52f, false);
            Ring("vertical-transition", new Vector3(33.5f, 5, 26), 1.95f, .4f, true);
            RollTunnel("service-tunnel", new Vector3(28, 2, 31), 2.35f, 5.8f);
            ContainerRow("training-corridor", 39, 15, 3);
            Pad("precision", new Vector3(30, 0, 38), 2.2f);
            Pad("precision-high", new Vector3(39, 1.25f, 36), 1.2f, true);
            Place("training-house", "house", 39, 45, 0);
            for (int i = 0; i < 4; i++) Place("edge-tree-" + i, "tree", 44 + i * 3, 38 + i * 4, i * 45);
            DynamicRail("practice-shuttle", new Vector3(23, 0, 26), new Vector3(3.6f, 0, 0));
            Place("course-entry-lamp", "lamp", 21, 13, 25);
            Place("precision-lamp", "lamp", 34, 41, 135);
        }

        void BuildIndustrial()
        {
            Pad("corridor", new Vector3(23, 0, 4), 2.7f);
            ContainerRow("container-yard", 23, 11, 3);
            Pad("hall-entry", new Vector3(34, 0, 29), 2.4f);
            var hall = Place("open-maintenance", "open-hangar", 34, 45, 180);
            if (hall != null)
            {
                Deck(new Vector3(34, hall.transform.position.y + .045f, 44.5f), 17.8f, 17.5f);
                Place("maintenance-forklift", "forklift", 36.2f, 43, 145);
                Place("maintenance-storage", "container", 28, 46, 90);
                Place("maintenance-rail", "rail", 38, 49, 18);
            }
            Place("yard-warehouse", "warehouse", 52, 20, -90);
            Place("yard-light", "lamp", 19, 28, -90);
            Place("hall-light", "lamp", 44, 33, 180);
            DynamicRail("service-rail", new Vector3(19, 0, 29), new Vector3(4, 0, 0));
        }

        void BuildPrototype(bool urban)
        {
            var land = GameObject.Find("Луг")?.GetComponent<MeshRenderer>();
            earth = land != null ? land.sharedMaterial : Tone("Луг", new Color(.22f, .31f, .17f), .08f);
            var terrain = new TerrainData { heightmapResolution = 129, size = new Vector3(105, 15, 110) };
            var heights = new float[129, 129];
            for (int z = 0; z < 129; z++)
            for (int x = 0; x < 129; x++)
            {
                float shift = Mathf.Sin(z * .040f) * 7;
                float river = Mathf.SmoothStep(0, 1, (Mathf.Abs(x - 100 - shift) - 4) / 11);
                heights[z, x] = urban ? .02f : Mathf.Lerp(.021f, .14f + Mathf.PerlinNoise(x / 23f + 10, z / 19f + 9) * .29f, river);
            }
            terrain.SetHeights(0, 0, heights);
            var layer = new TerrainLayer { diffuseTexture = earth.mainTexture as Texture2D, tileSize = new Vector2(8, 8) };
            terrain.terrainLayers = new[] { layer };
            var piece = Terrain.CreateTerrainGameObject(terrain);
            piece.name = urban ? "Городской рельеф" : "Холмистый рельеф";
            piece.transform.SetParent(root, false);
            piece.transform.position = new Vector3(76, -2, -35);
            piece.GetComponent<Terrain>().materialTemplate = Resources.Load<Material>("WorldKit/TerrainSurface");
            piece.GetComponent<TerrainCollider>().sharedMaterial = Contact(FlightSurface.Grass);
            terrainArtifacts.Add(terrain);
            terrainArtifacts.Add(layer);
            Physics.SyncTransforms();

            if (urban)
            {
                var asphalt = GameObject.Find("Подъездная дорога").GetComponent<MeshRenderer>().sharedMaterial;
                Deck(new Vector3(110, -1.66f, 23), 7.5f, 69, asphalt);
                Deck(new Vector3(114, -1.65f, 11), 41, 5, asphalt);
                for (int i = 0; i < 3; i++)
                {
                    float z = i * 20;
                    Place("east-house-" + i, "house", 122, z, 170);
                    Place("west-house-" + i, "house", 95, z + 6, 0, 1.17f);
                    Place("street-light-" + i, "lamp", 113, z + 2, 90);
                }
                Place("public-hall", "warehouse", 147, 33, 0, .66f);
                Place("parking-van", "suv", 111, 16, 90);
                Place("site-container", "container", 132, 6, 5);
                Pad("urban-square", new Vector3(107, 0, -11), 2.8f);
            }
            else
            {
                for (int i = 0; i < 17; i++)
                    Place("woodland-" + i, "tree", 123 + i % 5 * 7, 9 + i / 5 * 9, (i * 137) % 360, .75f + .11f * (i % 4));
                Place("farm-hall", "hangar", 107, 32, 15, .62f);
                Place("farm-house", "house", 97, 20, 40, .7f);
                Pad("valley", new Vector3(111, 0, -11), 2.4f);
                Pad("field", new Vector3(145, 0, 11), 2.4f);
                BuildRiver();
            }
        }

        void BuildRiver()
        {
            var water = Tone("Вода тренировочного ручья", new Color(.16f, .31f, .37f), .72f);
            var mesh = new Mesh { name = "Поверхность ручья" };
            var vertices = new Vector3[66];
            var indices = new int[192];
            for (int i = 0; i <= 32; i++)
            {
                float x = 76 + (100 + 7 * Mathf.Sin(i * .16f)) * 105 / 128;
                float z = -35 + i * 110f / 32;
                vertices[2 * i] = new Vector3(x - 4.8f, -.82f, z);
                vertices[2 * i + 1] = new Vector3(x + 4.8f, -.82f, z);
                if (i == 32) continue;
                int t = i * 6, v = i * 2;
                indices[t] = v; indices[t + 1] = v + 2; indices[t + 2] = v + 1;
                indices[t + 3] = v + 1; indices[t + 4] = v + 2; indices[t + 5] = v + 3;
                var volume = new GameObject("Зона контакта воды");
                volume.transform.SetParent(root, false);
                volume.transform.position = new Vector3(x, -1.04f, z + 1.7f);
                var box = volume.AddComponent<BoxCollider>();
                box.isTrigger = true; box.size = new Vector3(8.8f, .4f, 3.7f);
                volume.AddComponent<FlightWaterContact>();
            }
            mesh.vertices = vertices;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(i % 2, i / 2 / 32f);
            mesh.uv = uv;
            mesh.triangles = indices;
            mesh.RecalculateNormals();
            generated.Add(mesh);
            var stream = new GameObject("Ручей");
            stream.transform.SetParent(root, false);
            stream.AddComponent<MeshFilter>().sharedMesh = mesh;
            stream.AddComponent<MeshRenderer>().sharedMaterial = water;
        }

        readonly List<UnityEngine.Object> terrainArtifacts = new();
        void ContainerRow(string key, float x, float z, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Place(key + "-l-" + i, "container", x - 3.35f, z + 7 * i, 90);
                Place(key + "-r-" + i, "container", x + 3.35f, z + 7 * i, -90);
            }
            points.Add(new Point(key, new Vector3(x, 1.5f, z), "passage"));
        }

        void DynamicRail(string id, Vector3 at, Vector3 stroke)
        {
            var barrier = Place(id, "rail", at.x, at.z, 0);
            if (barrier == null) return;
            foreach (var child in barrier.GetComponentsInChildren<Transform>(true)) child.gameObject.isStatic = false;
            var body = barrier.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            barrier.AddComponent<FlightWorldShuttle>().Begin(body, stroke, 7);
        }

        void Deck(Vector3 center, float width, float length, Material surface = null)
        {
            var floor = new GameObject("Бетонный пол ремонтного ангара");
            floor.transform.SetParent(root, false);
            floor.transform.position = center;
            var mesh = new Mesh { name = "Бетонная плита ангара" };
            mesh.vertices = new[] { new Vector3(-width / 2, 0, -length / 2), new Vector3(-width / 2, 0, length / 2),
                new Vector3(width / 2, 0, length / 2), new Vector3(width / 2, 0, -length / 2) };
            mesh.uv = new[] { Vector2.zero, new Vector2(0, length / 3), new Vector2(width / 3, length / 3), new Vector2(width / 3, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            generated.Add(mesh);
            floor.AddComponent<MeshFilter>().sharedMesh = mesh;
            floor.AddComponent<MeshRenderer>().sharedMaterial = surface != null ? surface : concrete;
            var collider = floor.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.sharedMaterial = Contact(FlightSurface.Concrete);
        }

        void Pad(string id, Vector3 center, float radius, bool raised = false)
        {
            center.y += Grade(center) + .065f;
            points.Add(new Point(id, center, "landing"));
            var surface = Section(id, center, Quaternion.Euler(90, 0, 0), 0, radius, raised ? .34f : .07f, concrete, FlightSurface.Concrete, true);
            if (raised) surface.name = "Приподнятая посадочная платформа";
            Section(id + "-paint", center + Vector3.up * (raised ? .19f : .044f), Quaternion.Euler(90, 0, 0),
                radius * .81f, radius * .91f, .006f, paint, FlightSurface.Concrete, false);
        }

        void Ring(string id, Vector3 center, float radius, float depth, bool horizontal)
        {
            center.y += Grade(center);
            var rotation = horizontal ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
            Section(id, center, rotation, radius, radius + .21f, depth, rubber, FlightSurface.Rubber, true);
            Section(id + "-stripe", center - rotation * Vector3.forward * (depth / 2 + .017f),
                rotation, radius + .13f, radius + .218f, .035f, signal, FlightSurface.Rubber, false);
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 support = center + Vector3.right * side * (radius + .19f);
                float floor = Grade(support);
                float height = Mathf.Max(.35f, support.y - floor);
                support.y = floor + height / 2;
                Section(id + "-support-" + side, support, Quaternion.Euler(90, 0, 0), .02f, .082f,
                    height, metal, FlightSurface.Metal, true);
            }
            points.Add(new Point(id, center, "gate"));
        }

        void RollTunnel(string id, Vector3 center, float radius, float length)
        {
            center.y += Grade(center) + .47f;
            Section(id, center, Quaternion.identity, radius, radius + .16f, length, metal, FlightSurface.Metal, true);
            for (int i = -2; i <= 2; i++)
                Section(id + "-rib", center + Vector3.forward * i * (length / 4), Quaternion.identity,
                    radius - .045f, radius + .23f, .20f, i == 0 ? rubber : signal, FlightSurface.Metal, false);
            points.Add(new Point(id, center, "tunnel"));
        }

        GameObject Section(string id, Vector3 center, Quaternion rotation, float inner, float outer, float depth,
            Material visual, FlightSurface contact, bool solid)
        {
            var go = new GameObject(id);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(center, rotation);
            var mesh = FlightWorldGeometry.Annulus(inner, outer, depth);
            generated.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = visual;
            if (solid)
            {
                var collider = go.AddComponent<MeshCollider>();
                collider.sharedMaterial = Contact(contact);
                collider.sharedMesh = mesh;
            }
            return go;
        }

        public static float Grade(Vector3 world)
        {
            return Physics.Raycast(new Vector3(world.x, 18, world.z), Vector3.down, out var hit, 30,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : 0;
        }

        static float GroundGrade(Vector3 point)
        {
            var hits = Physics.RaycastAll(new Vector3(point.x, 25, point.z), Vector3.down, 36,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float ground = float.NegativeInfinity;
            foreach (var hit in hits)
            {
                string name = hit.collider.name;
                if (hit.collider is TerrainCollider || name is "Луг" or "Погрузочный перрон" or "Основание комплекса" or
                    "Учебный перрон" or "Бетонная площадка у ангара" or "Бетонный пол ремонтного ангара" or
                    "Дорожная обочина" or "Подъездная дорога" or "Подъезд и двор погрузки")
                    ground = Mathf.Max(ground, hit.point.y);
            }
            return float.IsNegativeInfinity(ground) ? 0 : ground;
        }

        GameObject Source(string key)
        {
            if (!sources.TryGetValue(key, out var source)) sources.Add(key, source = Resources.Load<GameObject>("WorldKit/" + key));
            return source;
        }

        GameObject Place(string id, string asset, float x, float z, float yaw, float scale = 1)
        {
            var prefab = Source(asset);
            if (prefab == null) return null;
            Vector3 place = new(x, 0, z);
            place.y = GroundGrade(place);
            var go = UnityEngine.Object.Instantiate(prefab, place, Quaternion.Euler(0, yaw, 0), root);
            go.transform.localScale *= scale;
            go.name = id;
            if (asset == "lamp" && go.GetComponentInChildren<Collider>() == null)
            {
                var renderer = go.GetComponentInChildren<MeshRenderer>();
                if (renderer != null)
                {
                    float height = Mathf.Clamp(renderer.bounds.size.y / scale, 2, 12);
                    var pole = go.AddComponent<CapsuleCollider>();
                    pole.radius = .13f;
                    pole.height = height;
                    pole.center = Vector3.up * (height * .5f);
                }
            }
            foreach (var collider in go.GetComponentsInChildren<Collider>())
                collider.sharedMaterial = Contact(asset is "house" or "tree" ? FlightSurface.Wood : FlightSurface.Metal);
            points.Add(new Point(id, place, asset));
            return go;
        }

        PhysicsMaterial Contact(FlightSurface type)
        {
            if (contacts.TryGetValue(type, out var material)) return material;
            float friction = type switch { FlightSurface.Metal => .25f, FlightSurface.Rubber => .87f,
                FlightSurface.Wood => .52f, FlightSurface.Grass => .71f, _ => .63f };
            material = new PhysicsMaterial("Training " + type) { dynamicFriction = friction * .78f,
                staticFriction = friction, bounciness = type == FlightSurface.Rubber ? .28f : .055f };
            contacts.Add(type, material);
            return material;
        }

        Material Tone(string name, Color color, float gloss)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.color = color;
            material.SetFloat("_Smoothness", gloss);
            owned.Add(material);
            return material;
        }

        public void Dispose()
        {
            foreach (var mesh in generated) UnityEngine.Object.Destroy(mesh);
            foreach (var material in owned) UnityEngine.Object.Destroy(material);
            foreach (var material in contacts.Values) UnityEngine.Object.Destroy(material);
            foreach (var asset in terrainArtifacts) UnityEngine.Object.Destroy(asset);
        }
    }
}
