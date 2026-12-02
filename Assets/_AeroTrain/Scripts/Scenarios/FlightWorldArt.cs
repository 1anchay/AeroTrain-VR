using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AeroTrain
{
    internal sealed class FlightWorldArt : IDisposable
    {
        readonly Transform parent;
        readonly int quality;
        readonly float wet;
        readonly Dictionary<string, GameObject> props = new(StringComparer.Ordinal);
        readonly List<Object> localAssets = new();
        readonly ScenicMotion motion;

        public FlightWorldArt(Transform owner, FlightSite site, int quality, int weather)
        {
            this.quality = quality;
            wet = weather == 4 ? .86f : weather == 1 ? .18f : 0;
            parent = new GameObject("Оформление и фоновая активность").transform;
            parent.SetParent(owner, false);
            motion = parent.gameObject.AddComponent<ScenicMotion>();
            var oldGround = GameObject.Find(site == FlightSite.Industrial ? "Основание комплекса" : "Луг");
            var ground = MaterialCopy("Relief");
            if (ground != null && oldGround != null && quality > 0)
            {
                ground.SetFloat("_Wet", wet);
                oldGround.GetComponent<MeshRenderer>().sharedMaterial = ground;
            }
            DressPavement();
            switch (site)
            {
                case FlightSite.Training: DressTraining(); break;
                case FlightSite.Industrial: DressIndustrial(); break;
                case FlightSite.Urban: DressUrban(); break;
                default: DressNatural(); break;
            }
            if (quality >= 1 && quality != 4) motion.MakeBirds(site, quality >= 2 ? 7 : 4, ResourceMaterial("old_tyre"));
            if (quality >= 1 && site == FlightSite.Urban) AddStreetVehicle();
            AddSound(site);
            if (quality >= 2 && weather is not (2 or 4))
            {
                var probe = new GameObject("Отражения двора").AddComponent<ReflectionProbe>();
                probe.transform.SetParent(parent, false);
                probe.transform.position = site == FlightSite.Industrial ? new Vector3(30, 4, 34) : new Vector3(22, 4, 14);
                probe.size = new Vector3(72, 19, 64);
                probe.resolution = quality == 3 ? 128 : 64;
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                probe.shadowDistance = quality == 3 ? 48 : 20;
            }
            if (weather == 7) NightLights(site);
        }

        void DressTraining()
        {
            Prop("utility_box_02", 23, 10.1f, -.02f, 24, 1.35f);
            Prop("old_tyre", 23.9f, 10.7f, 0, 11, 1.23f);
            Prop("old_tyre", 34.0f, 20.7f, 0, 87, 1.05f);
            Rock(18.2f, 5.2f, .95f); Rock(20.3f, 16.5f, .68f);
            Rock(22.1f, 14.4f, .42f); Rock(32.4f, 12.0f, .43f);
            Rock(33.5f, 32f, .92f); Rock(23.2f, 35.2f, .70f);
            Plants(new Vector2(23.5f, 9.6f), 18, 3.1f, 43);
            Plants(new Vector2(27.6f, 11.9f), 16, 2.0f, 139);
            Plants(new Vector2(33.8f, 14.7f), 18, 2.8f, 71);
            Plants(new Vector2(23.3f, 30.2f), 22, 3.8f, 94);
            Plants(new Vector2(16.1f, 3.9f), 12, 2.2f, 108);
            Wear(26.9f, 8, 2.9f, 5.2f, .13f);
            Wear(24.4f, 9.35f, 1.1f, 7.5f, .04f);
            Wear(12.4f, 7.4f, 2.8f, 6f, .063f);
        }

        void DressIndustrial()
        {
            Prop("utility_box_02", 26.8f, 8.4f, 0, -24, 1.2f);
            Prop("utility_box_02", 43.1f, 37.1f, 0, -90, 1.17f);
            Prop("old_tyre", 23.5f, 13.1f, 0, 177, .88f);
            Prop("old_tyre", 29.6f, 28.5f, 0, 28, 1.33f);
            Plants(new Vector2(20.3f, 4), 14, 1.8f, 32);
            Plants(new Vector2(41.4f, 29), 14, 1.7f, 54);
            Wear(23.1f, 11.0f, 2.1f, 7.4f, .051f);
            Wear(34.9f, 29.6f, 2.5f, 5.0f, .106f);
            if (GameObject.Find("Бетонный пол ремонтного ангара") is { } floor)
            {
                var concrete = MaterialCopy("concrete_floor_02");
                if (concrete != null)
                {
                    concrete.SetTextureScale("_BaseMap", new Vector2(1.25f, 1.25f));
                    floor.GetComponent<MeshRenderer>().sharedMaterial = concrete;
                    Wear(34.3f, 43.4f, 2.5f, 7.5f, floor.transform.position.y + .032f);
                    Prop("utility_box_02", 31.8f, 46.2f, 0, 26, 1.45f, floor.transform.position.y);
                    Prop("old_tyre", 33.4f, 48.7f, 0, 8, 1.26f, floor.transform.position.y);
                    if (quality >= 2) LightAt("Свет у ремонтного поста", new Vector3(34, floor.transform.position.y + 4.6f, 49), 2.2f, 12);
                }
            }
        }

        void DressUrban()
        {
            Prop("utility_box_02", 107, 3.8f, 0, -10, 1.0f);
            Prop("old_tyre", 127, 10, 0, -55, 1.3f);
            Plants(new Vector2(106, 0), 15, 2.1f, 32);
            Plants(new Vector2(117, 16), 20, 3.3f, 170);
            Wear(110, 5, 3, 6, -1.627f);
        }

        void DressNatural()
        {
            var water = GameObject.Find("Ручей")?.GetComponent<MeshRenderer>();
            var river = MaterialCopy("River");
            if (water != null && river != null)
            {
                river.SetFloat("_Wet", wet);
                river.SetFloat("_Detail", quality >= 2 ? 1 : .25f);
                water.sharedMaterial = river;
            }
            var terrain = Object.FindAnyObjectByType<Terrain>();
            var dirt = ResourceMaterial("forest_ground_04");
            if (terrain != null && dirt != null)
                LayerTerrain(terrain.terrainData, dirt);
            Rock(114, -6, .83f); Rock(119, 4.4f, 1.3f); Rock(127, 14, 1.4f);
            Rock(146, 30, 1.5f); Rock(150, 25.1f, .95f); Rock(142, 11, .65f);
            Plants(new Vector2(114, -3), 20, 3.2f, 140);
            Plants(new Vector2(124, 11), 21, 4.2f, 171);
            Plants(new Vector2(143, 20), 26, 4.4f, 88);
        }

        void LayerTerrain(TerrainData data, Material dirt)
        {
            var original = data.terrainLayers[0];
            var layer = new TerrainLayer
            {
                diffuseTexture = dirt.mainTexture as Texture2D,
                normalMapTexture = dirt.GetTexture("_BumpMap") as Texture2D,
                tileSize = new Vector2(3.2f, 3.2f)
            };
            localAssets.Add(layer);
            const int side = 128;
            data.alphamapResolution = side;
            data.terrainLayers = new[] { original, layer };
            var mix = new float[side, side, 2];
            for (int z = 0; z < side; z++)
            for (int x = 0; x < side; x++)
            {
                float u = x / (side - 1f), v = z / (side - 1f);
                float rock = Mathf.InverseLerp(9, 35, data.GetSteepness(u, v));
                float patch = Mathf.PerlinNoise(u * 13, v * 13);
                float riverEdge = 1 - Mathf.Clamp01(Mathf.Abs(x - 100 - Mathf.Sin(z * .04f) * 7) / 15);
                float exposed = Mathf.Clamp01(rock * .56f + Mathf.InverseLerp(.44f, .73f, patch) * .55f + riverEdge * .8f);
                mix[z, x, 0] = 1 - exposed;
                mix[z, x, 1] = exposed;
            }
            data.SetAlphamaps(0, 0, mix);
        }

        void DressPavement()
        {
            foreach (var renderer in parent.gameObject.scene.GetRootGameObjects())
            foreach (var surface in renderer.GetComponentsInChildren<MeshRenderer>())
            {
                if (surface.name is not ("Подъездная дорога" or "Учебный перрон" or "Подъезд и двор погрузки")) continue;
                var replacement = MaterialCopy("asphalt_track");
                if (replacement == null) continue;
                replacement.SetTextureScale("_BaseMap", new Vector2(.22f, .22f));
                replacement.SetFloat("_Smoothness", wet > .6f ? 1 : .67f);
                replacement.color = wet > .6f ? new Color(.66f, .69f, .71f) : Color.white;
                surface.sharedMaterial = replacement;
            }
        }

        void Plants(Vector2 center, int number, float radius, int seed)
        {
            int count = number * (quality switch { 0 => 2, 1 => 5, 2 => 8, _ => quality == 3 ? 10 : 4 }) / 10;
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2;
                float spread = Mathf.Sqrt((float)rng.NextDouble()) * radius;
                var model = Prop("dandelion_01", center.x + Mathf.Cos(angle) * spread, center.y + Mathf.Sin(angle) * spread,
                    .013f, angle * Mathf.Rad2Deg, .58f + (float)rng.NextDouble() * .85f);
                if (model != null && quality > 0) motion.AddPlant(model.transform, angle);
            }
        }

        void Rock(float x, float z, float scale) => Prop("namaqualand_boulder_05", x, z, -.055f, x * 23 % 360, scale);

        GameObject Prop(string id, float x, float z, float height, float heading, float scale, float? y = null)
        {
            if (!props.TryGetValue(id, out var model)) props.Add(id, model = Resources.Load<GameObject>("Visual14/" + id));
            if (model == null) return null;
            var pos = new Vector3(x, 0, z);
            pos.y = (y ?? FlightWorld.Grade(pos)) + height;
            var instance = Object.Instantiate(model, pos, Quaternion.Euler(0, heading, 0), parent);
            instance.name = "Деталь · " + id;
            instance.transform.localScale = Vector3.one * scale;
            if (id == "utility_box_02" || id == "namaqualand_boulder_05" && scale >= .85f)
            {
                var mesh = instance.GetComponentInChildren<MeshRenderer>();
                if (mesh != null)
                {
                    Quaternion originalRotation = instance.transform.rotation;
                    instance.transform.rotation = Quaternion.identity;
                    Bounds extent = mesh.bounds;
                    var collider = instance.AddComponent<BoxCollider>();
                    collider.center = instance.transform.InverseTransformPoint(extent.center);
                    collider.size = extent.size / scale * (id == "utility_box_02" ? .94f : .76f);
                    instance.transform.rotation = originalRotation;
                }
            }
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = quality == 0 || (id == "dandelion_01" && quality != 3)
                    ? ShadowCastingMode.Off : ShadowCastingMode.On;
            return instance;
        }

        void Wear(float x, float z, float width, float length, float elevation)
        {
            if (quality < 2 || quality == 4) return;
            var material = ResourceMaterial("Wear");
            if (material == null) return;
            var patch = new GameObject("Пятна протектора и грунта");
            patch.transform.SetParent(parent, false);
            patch.transform.position = new Vector3(x, elevation, z);
            var mesh = new Mesh { name = "Износ покрытия" };
            mesh.vertices = new[] { new Vector3(-width/2,0,-length/2), new Vector3(-width/2,0,length/2),
                new Vector3(width/2,0,length/2), new Vector3(width/2,0,-length/2) };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            mesh.triangles = new[] { 0,1,2,0,2,3 };
            mesh.RecalculateBounds();
            localAssets.Add(mesh);
            patch.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = patch.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        void AddStreetVehicle()
        {
            var prefab = Resources.Load<GameObject>("WorldKit/suv");
            if (prefab == null) return;
            var start = new Vector3(110, -1.62f, 22);
            var car = Object.Instantiate(prefab, start, Quaternion.identity, parent);
            car.name = "Служебный автомобиль · фоновый маршрут";
            foreach (var node in car.GetComponentsInChildren<Transform>()) node.gameObject.isStatic = false;
            var body = car.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            motion.SetVehicle(body, start);
        }

        void AddSound(FlightSite site)
        {
            var point = new GameObject("Локальный звук");
            point.transform.SetParent(parent, false);
            point.transform.position = site switch { FlightSite.Industrial => new Vector3(36, 2, 44),
                FlightSite.Natural => new Vector3(119, 2, 1), FlightSite.Urban => new Vector3(111, 2, 16), _ => new Vector3(22, 3, 17) };
            var source = point.AddComponent<AudioSource>();
            source.spatialBlend = 1;
            source.minDistance = 7; source.maxDistance = 42;
            source.dopplerLevel = 0;
            source.volume = OperatorPreferences.AmbienceVolume * .35f;
            source.loop = true;
            source.clip = Resources.Load<AudioClip>(site == FlightSite.Industrial ? "WorldAudio/Equipment" : "WorldAudio/Birds");
            if (source.clip != null) source.Play();
        }

        void NightLights(FlightSite site)
        {
            if (RenderSettings.sun != null) RenderSettings.sun.intensity *= .12f;
            RenderSettings.ambientIntensity = .62f;
            if (RenderSettings.skybox != null) RenderSettings.skybox.SetFloat("_Exposure", .23f);
            if (quality < 1) return;
            LightAt("Площадка ночью", site == FlightSite.Industrial ? new Vector3(34, 5, 31) : new Vector3(27, 5, 8), 4, 23);
            LightAt("Подъезд ночью", site == FlightSite.Industrial ? new Vector3(23, 5, 4) : new Vector3(-2, 5, -4), 3.1f, 24);
        }

        void LightAt(string name, Vector3 pos, float intensity, float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.position = pos;
            light.type = LightType.Point;
            light.color = new Color(1, .87f, .63f);
            light.range = range;
            light.intensity = intensity;
        }

        Material ResourceMaterial(string id) => Resources.Load<Material>("Visual14/" + id);
        Material MaterialCopy(string id)
        {
            var original = ResourceMaterial(id);
            if (original == null) return null;
            var material = new Material(original);
            localAssets.Add(material);
            return material;
        }
        public void Dispose()
        {
            motion.Release();
            foreach (var asset in localAssets) Object.Destroy(asset);
        }
    }
}
