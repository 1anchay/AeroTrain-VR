
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AeroTrain
{
    internal sealed partial class OpenRegion
    {
        void BuildRoads()
        {
            foreach (var road in OpenRegionLayout.Roads)
            {
                Ribbon("Щебёночная обочина", road, 5.3f, -.024f, concrete, true);
                Ribbon("Асфальтовая дорога", road, 4.1f, 0, asphalt, true);
                Ribbon("Осевая разметка", road, .055f, .013f, paint, false);
            }
            float crossing = OpenRegionLayout.Crossing, center = OpenRegionLayout.River(crossing);
            for (float x = center - 15; x <= center + 15; x += 3)
            {
                Place("WorldKit/rail", new Vector2(x, crossing - 4.2f), 0, .75f, y: 0);
                Place("WorldKit/rail", new Vector2(x, crossing + 4.2f), 180, .75f, y: 0);
            }
            // The continuous paved deck stays collidable above the river trigger.
            var deck = new GameObject("Коллайдер пролёта моста");
            deck.transform.SetParent(root, false);
            deck.transform.position = new Vector3(center, -.20f, crossing);
            deck.AddComponent<BoxCollider>().size = new Vector3(32, .36f, 8.2f);
            Ribbon("Нижняя поверхность моста", new[] { new Vector2(center - 16, crossing), new Vector2(center + 16, crossing) },
                4.5f, -.38f, concrete, false);
        }

        void Ribbon(string name, Vector2[] path, float halfWidth, float y, Material material, bool solid)
        {
            var vertices = new Vector3[path.Length * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[(path.Length - 1) * 6];
            float distance = 0;
            for (int i = 0; i < path.Length; i++)
            {
                Vector2 before = (path[i] - path[Mathf.Max(0, i - 1)]).normalized;
                Vector2 after = (path[Mathf.Min(path.Length - 1, i + 1)] - path[i]).normalized;
                Vector2 vector = (before + after).normalized;
                Vector2 offset = new Vector2(vector.y, -vector.x) * halfWidth / Mathf.Max(.72f, Vector2.Dot(vector, i == 0 ? after : before));
                for (int j = 0; j < 2; j++)
                {
                    Vector2 edge = path[i] + offset * (j == 0 ? -1 : 1);
                    vertices[2 * i + j] = new Vector3(edge.x, y, edge.y);
                    uv[2 * i + j] = new Vector2(j * halfWidth * .66f, distance * .33f);
                }
                if (i == path.Length - 1) continue;
                distance += Vector2.Distance(path[i], path[i + 1]);
                Quad(triangles, i * 6, i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 3);
            }
            Geometry(name, vertices, triangles, material, solid, uv);
        }

        void BuildWater()
        {
            const int step = 5;
            int samples = (worldSize + 2 * OpenRegionLayout.SectorSize) / step;
            var vertices = new Vector3[(samples + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[samples * 6];
            for (int i = 0; i <= samples; i++)
            {
                float z = OpenRegionLayout.Minimum - OpenRegionLayout.SectorSize + i * step;
                float center = OpenRegionLayout.River(z);
                float width = OpenRegionLayout.HalfRiver(z);
                vertices[i * 2] = new Vector3(center - width - 2, OpenRegionLayout.WaterHeight, z);
                vertices[i * 2 + 1] = new Vector3(center + width + 2, OpenRegionLayout.WaterHeight, z);
                uv[i * 2] = new Vector2(0, z * .08f);
                uv[i * 2 + 1] = new Vector2(1, z * .08f);
                if (i == samples) continue;
                Quad(triangles, i * 6, i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 3);
                if (z < OpenRegionLayout.Minimum || z >= OpenRegionLayout.Minimum + worldSize) continue;
                var band = new GameObject("Вода · объём контакта");
                band.transform.SetParent(root, false);
                float middle = OpenRegionLayout.River(z + step * .5f);
                band.transform.position = new Vector3(middle, OpenRegionLayout.WaterHeight - .72f, z + step * .5f);
                band.transform.rotation = Quaternion.LookRotation(new Vector3(OpenRegionLayout.River(z + step) - center, 0, step));
                var trigger = band.AddComponent<BoxCollider>();
                trigger.size = new Vector3((width - 1.15f) * 2, 1.44f, step * 1.28f);
                trigger.isTrigger = true;
                band.AddComponent<FlightWaterContact>();
            }
            Geometry("Река Заречная", vertices, triangles, water, false).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        void BuildSettlements()
        {
            var yard = OpenRegionLayout.Yard;
            var town = OpenRegionLayout.Town;
            var farm = OpenRegionLayout.Farm;
            Apron("Промышленный двор", yard + new Vector2(12, 0), 102, 54, asphalt);
            BuildHall(yard + new Vector2(0, 10), 180);
            BuildHall(yard + new Vector2(30, 16), 180);
            Place("WorldKit/warehouse", yard + new Vector2(63, 26), 180, 1.23f);
            Place("WorldKit/hangar", yard + new Vector2(-40, 20), 157);
            for (int row = 0; row < 2; row++)
            for (int i = 0; i < 5; i++)
                Place("WorldKit/container", yard + new Vector2(-47 + i * 8.3f, -10 + row * 4.9f), 90);
            Place("WorldKit/forklift", yard + new Vector2(-12, -6), 91);
            Place("concrete_road_barrier", yard + new Vector2(13, -17), 90);
            Place("concrete_road_barrier", yard + new Vector2(16, -17), 90);
            Place("Visual14/utility_box_02", yard + new Vector2(-9, 2), 90);
            for (int i = 0; i < 5; i++)
                StreetLamp(yard + new Vector2(-37 + i * 22, -19), 180);

            Apron("Западный тротуар", town + new Vector2(-5.15f, -15), 2.05f, 81, concrete);
            Apron("Восточный тротуар", town + new Vector2(5.15f, -15), 2.05f, 81, concrete);
            for (int i = 0; i < 4; i++)
            {
                Vector2 street = town + new Vector2(-12, -47 + i * 18);
                string west = i switch { 0 => "Polish/cottage-house", 1 => "Polish/ranch-house", 2 => "WorldKit/house", _ => "Polish/cottage-house" };
                string east = i switch { 0 => "WorldKit/house", 1 => "Polish/cottage-house", 2 => "Polish/ranch-house", _ => "WorldKit/house" };
                Place(west, street + new Vector2(-1.5f, 0), 90, i == 1 ? .75f : .94f);
                Place(east, street + new Vector2(24, 4), 270, i == 2 ? .72f : .92f);
                StreetLamp(street + new Vector2(7, 8), 90);
                Place("painted_wooden_bench", street + new Vector2(7, 3), 90);
                Place("Visual14/utility_box_02", street + new Vector2(8, -4), 90);
                if (i % 2 == 0) Place("WorldKit/suv", street + new Vector2(14.7f, 7), 177);
            }
            Place("WorldKit/warehouse", town + new Vector2(-34, 3), 75, .7f);
            Place("WorldKit/house", town + new Vector2(30, 6), 204, 1.18f);
            Place("WorldKit/tree", town + new Vector2(14, 11), 230, .83f);

            Place("Polish/barn", farm + new Vector2(-20, 7), 139, .96f);
            Place("Polish/farm-stand", farm + new Vector2(8, 8), 195, .85f);
            Place("WorldKit/house", farm + new Vector2(12, 3), -12, .91f);
            Place("WorldKit/container", farm + new Vector2(-11, -7), 40);
            for (int i = 0; i < 5; i++)
            {
                Place("WorldKit/rail", farm + new Vector2(-22 + 3 * i, -14), 0, .75f);
                Place("WorldKit/tree", farm + new Vector2(-35 + 8 * i, 20 + i % 2 * 3), 137 * i, .95f);
            }

            if (weather == 7)
            {
                AddLight(new Vector2(26, 12), 5.8f, 16, 22);
                AddLight(new Vector2(31, 35), 6, 18, 24);
                AddLight(new Vector2(9, 17), 5.5f, 13, 20);
            }
            DressApron();
            DressRegionDetails(yard, town, farm);
            DressPolish(yard, town, farm);
            if (quality != 0)
            {
                AddTraffic(yard + new Vector2(-15, -20), yard + new Vector2(48, -20), "WorldKit/suv");
                AddTraffic(town + new Vector2(-2, -46), town + new Vector2(-2, 14), "WorldKit/suv");
                AddAmbience(new Vector3(66, 3, 170), "Birds", 80);
                AddAmbience(new Vector3(OpenRegionLayout.River(105), 1, 105), "RiverBank", 42);
                AddAmbience(new Vector3(OpenRegionLayout.River(204), 1, 204), "RiverBank", 42);
                AddTraffic(yard + new Vector2(-26, -5), yard + new Vector2(-9, -5), "WorldKit/forklift");
                AddAmbience(new Vector3(yard.x, 3, yard.y + 9), "Equipment", 50);
                AddAmbience(new Vector3(-2, 2, 26), "Wind", 68);
            }
        }

        void BuildHall(Vector2 point, float yaw)
        {
            var hall = new GameObject("Освещение ангара").transform;
            hall.SetPositionAndRotation(new Vector3(point.x, 0, point.y), Quaternion.identity);
            hall.SetParent(root, true);
            int first = root.childCount;
            Place("WorldKit/open-hangar", point, yaw, y: 0);
            Place("street_lamp_02", point + new Vector2(-4.3f, -8.8f), 180, .62f, y: 4.4f);
            Place("street_lamp_02", point + new Vector2(4.3f, -8.8f), 180, .62f, y: 4.4f);
            Apron("Пол ангара", point, 17.1f, 17.1f, concrete, .049f);
            for (int i = -1; i <= 1; i++)
            {
                float z = point.y + i * 4.7f;
                Place("industrial_storage_cart", new Vector2(point.x - 6, z), 90, y: .045f);
                Place("metal_tool_chest", new Vector2(point.x + 6.4f, z + 1.4f), -90, y: .045f);
                Place(i == 0 ? "portable_welding_cart" : "wooden_crate_01", new Vector2(point.x + 5.3f, z), 30, y: .045f);
            }
            Place("WorldKit/forklift", point + new Vector2(-5.4f, 3), 148, y: .045f);
            for (int i = 0; i < 4; i++)
            {
                Place("pipe03", point + new Vector2(-6.48f, -5.3f + i * 3.1f), 90, .86f, y: 3.75f);
                Place("pipe04", point + new Vector2(6.38f, -5.3f + i * 3.1f), -90, .82f, y: 3.06f);
            }
            Place("pipe06", point + new Vector2(-6.4f, 6.3f), 180, .94f, y: 2.1f);
            DressWorkshop(point);
            DressWorkshopPolish(point);
            while (root.childCount > first) root.GetChild(first).SetParent(hall, true);
            ApplyHallProbes(hall);
            if (quality > 0)
            {
                var acoustic = new GameObject("Акустика ангара").AddComponent<AudioReverbZone>();
                acoustic.transform.SetParent(hall, false);
                acoustic.transform.localPosition = new Vector3(0, 1.5f, 1.3f);
                acoustic.minDistance = 5.1f;
                acoustic.maxDistance = 10.1f;
                acoustic.reverbPreset = AudioReverbPreset.Hangar;
            }
            AddLight(point + new Vector2(0, -4), 4.5f, weather == 7 ? 11f : 6.8f, 14);
            AddLight(point + new Vector2(0, 4), 4.5f, weather == 7 ? 11f : 6.8f, 12);
            if (quality is 2 or 3)
            {
                var probe = new GameObject("Локальная проба отражений").AddComponent<ReflectionProbe>();
                probe.transform.SetParent(root, false);
                probe.transform.position = new Vector3(point.x, 2, point.y);
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                probe.resolution = quality == 3 ? 128 : 64;
                probe.size = new Vector3(17, 8, 24);
                probe.boxProjection = true;
                probe.farClipPlane = 64;
                probe.RenderProbe();
            }
        }

        void DressApron()
        {
            for (int i = 0; i < 4; i++)
            {
                Place("wooden_crate_01", new Vector2(23 + i * 1.15f, 11), i * 19, .82f, y: .045f);
                Place("Visual14/old_tyre", new Vector2(35.9f, 17 + 3.5f * i), i * 49, .85f);
            }
            Place("metal_tool_chest", new Vector2(22.7f, 13.2f), 95);
            Place("painted_wooden_bench", new Vector2(37, 34), -90);
            Place("portable_welding_cart", new Vector2(35, 38), 30);
            Place("concrete_road_barrier", new Vector2(32.8f, 12.5f), 90);
            var crate = Place("plastic_crate_02", new Vector2(25.15f, 12.1f), 35, .9f, y: .16f);
            if (crate != null)
            {
                var body = crate.AddComponent<Rigidbody>();
                body.mass = .42f;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.sleepThreshold = .01f;
            }
        }

        void Apron(string name, Vector2 center, float width, float length, Material material, float height = .036f)
        {
            float x = width * .5f, z = length * .5f;
            var vertices = new[] { new Vector3(center.x - x, height, center.y - z), new Vector3(center.x + x, height, center.y - z),
                new Vector3(center.x - x, height, center.y + z), new Vector3(center.x + x, height, center.y + z) };
            Geometry(name, vertices, new[] { 0, 2, 1, 1, 2, 3 }, material, true,
                new[] { Vector2.zero, Vector2.right * width / 2.8f, Vector2.up * length / 2.8f, new Vector2(width, length) / 2.8f });
        }

        void StreetLamp(Vector2 point, float angle)
        {
            Place("WorldKit/lamp", point, angle);
            if (weather == 7) AddLight(point, 5.1f, 15, 17);
        }

        void AddLight(Vector2 point, float y, float intensity, float range)
        {
            var light = new GameObject("Светильник").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.position = new Vector3(point.x, y, point.y);
            light.color = new Color(1, .83f, .63f);
            light.type = LightType.Point;
            light.intensity = intensity;
            light.range = range;
        }

        void AddTraffic(Vector2 start, Vector2 end, string asset)
        {
            var item = Place(asset, start, 0, y: .04f);
            if (item == null) return;
            if (!item.TryGetComponent(out Rigidbody body)) body = item.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var motion = item.AddComponent<OpenRegionTraffic>();
            motion.Begin(body, body.position, new Vector3(end.x, body.position.y, end.y));
            if (asset.EndsWith("forklift", System.StringComparison.Ordinal)) AddVehicleSound(item);
        }

        void AddAmbience(Vector3 at, string clip, float range)
        {
            var sound = new GameObject("Акустическая зона · " + clip).AddComponent<AudioSource>();
            sound.transform.SetParent(root, false);
            sound.transform.position = at;
            sound.spatialBlend = 1;
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.minDistance = 3;
            sound.maxDistance = range;
            sound.clip = Resources.Load<AudioClip>("WorldAudio/" + clip);
            sound.loop = true;
            sound.volume = OperatorPreferences.AmbienceVolume * .52f;
            if (sound.clip != null) sound.Play();
        }
    }

    internal sealed class OpenRegionTraffic : MonoBehaviour
    {
        Rigidbody vehicle;
        Vector3 start, end;
        float clock;

        public void Begin(Rigidbody body, Vector3 a, Vector3 b)
        {
            vehicle = body;
            start = a;
            end = b;
        }

        void FixedUpdate()
        {
            if (vehicle == null) return;
            clock += Time.fixedDeltaTime;
            const float turn = .116f;
            Vector3 direction = (end - start).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, direction) * 1.6f;
            float phase = clock * turn;
            float progress = (1 - Mathf.Cos(phase)) * .5f;
            Vector3 position = Vector3.Lerp(start, end, progress) + side * Mathf.Sin(phase);
            Vector3 tangent = (end - start) * (.5f * Mathf.Sin(phase)) + side * Mathf.Cos(phase);
            vehicle.MovePosition(position);
            vehicle.MoveRotation(Quaternion.LookRotation(tangent));
        }
    }
}
