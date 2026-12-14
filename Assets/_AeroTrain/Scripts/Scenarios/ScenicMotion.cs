using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AeroTrain
{
    internal sealed class ScenicMotion : MonoBehaviour
    {
        readonly List<(Transform plant, Quaternion rest, float phase)> plants = new();
        readonly List<(Transform root, Transform left, Transform right)> flock = new();
        Vector3 airCenter;
        Mesh wing;
        Rigidbody vehicle;
        Vector3 vehicleStart;
        float vehicleClock;
        public void SetVehicle(Rigidbody body, Vector3 start) { vehicle = body; vehicleStart = start; }

        void FixedUpdate()
        {
            if (vehicle == null) return;
            vehicleClock += Time.fixedDeltaTime;
            float cycle = vehicleClock * .26f;
            vehicle.MovePosition(vehicleStart + Vector3.forward * ((1 - Mathf.Cos(cycle)) * 11));
            Quaternion forward = Quaternion.Euler(0, Mathf.Sin(cycle) >= 0 ? 0 : 180, 0);
            vehicle.MoveRotation(Quaternion.RotateTowards(vehicle.rotation, forward, Time.fixedDeltaTime * 76));
        }
        float next;
        public void AddPlant(Transform plant, float phase) => plants.Add((plant, plant.localRotation, phase));

        public void MakeBirds(FlightSite site, int number, Material material)
        {
            if (material == null) return;
            airCenter = site switch { FlightSite.Training => new(24, 17, 37), FlightSite.Industrial => new(33, 19, 48),
                FlightSite.Urban => new(126, 20, 26), _ => new(136, 20, 37) };
            wing = new Mesh { name = "Дальний силуэт крыла" };
            wing.vertices = new[] { Vector3.zero, new Vector3(.14f, 0, .11f), new Vector3(.49f, .015f, .015f),
                new Vector3(.64f, .02f, -.24f), new Vector3(.27f, 0, -.18f), new Vector3(.06f, 0, -.17f) };
            wing.triangles = new[] { 0,1,2,0,2,4,2,3,4,0,4,5,2,1,0,4,2,0,4,3,2,5,4,0 };
            wing.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector2.right*.5f, Vector2.up*.3f };
            wing.RecalculateBounds();
            // Lit normals are explicit because the silhouette has both winding orders.
            wing.normals = new[] { Vector3.up,Vector3.up,Vector3.up,Vector3.up,Vector3.up,Vector3.up };
            for (int i = 0; i < number; i++)
            {
                var bird = new GameObject("Фоновая птица").transform;
                bird.SetParent(transform, false);
                flock.Add((bird, MakeWing(1), MakeWing(-1)));

                Transform MakeWing(float sign)
                {
                    var item = new GameObject("Крыло");
                    item.transform.SetParent(bird, false);
                    item.transform.localScale = new Vector3(sign, 1, 1);
                    item.AddComponent<MeshFilter>().sharedMesh = wing;
                    var render = item.AddComponent<MeshRenderer>();
                    render.sharedMaterial = material;
                    render.shadowCastingMode = ShadowCastingMode.Off;
                    render.receiveShadows = false;
                    return item.transform;
                }
            }
        }

        void Update()
        {
            float now = Time.time;
            if (now < next) return;
            next = now + 1f / 24;
            foreach (var (plant, rest, phase) in plants)
                plant.localRotation = rest * Quaternion.Euler(Mathf.Sin(now * 1.8f + phase) * 4, 0, Mathf.Cos(now * 1.4f + phase) * 6);
            for (int i = 0; i < flock.Count; i++)
            {
                var (root, left, right) = flock[i];
                float phase = now * .225f - i * .088f;
                float radius = 27 + (i % 3) * 1.4f;
                root.position = airCenter + new Vector3(Mathf.Cos(phase) * radius, Mathf.Sin(phase * 1.32f + i) + i * .41f,
                    Mathf.Sin(phase) * radius);
                root.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(phase), .024f, Mathf.Cos(phase)));
                float flap = 26 * Mathf.Sin(now * (i % 2 == 0 ? 12 : 15) - i * 1.64f);
                left.localRotation = Quaternion.Euler(0, 0, flap);
                right.localRotation = Quaternion.Euler(0, 0, -flap);
            }
        }

        public void Release() { if (wing != null) Destroy(wing); }
    }
}
